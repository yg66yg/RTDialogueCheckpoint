using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Controllers.Dialog;
using Kingmaker.DialogSystem.Blueprints;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameModes;
using Kingmaker.Networking;
using Newtonsoft.Json;
using UMM=UnityModManagerNet.UnityModManager;

public static class DialogCheckpoint {
 const string Key="DialogCheckpoint_v1";
 static UMM.ModEntry mod;
 static bool enabled=true;
 static Type DC=typeof(DialogController);
 static MethodInfo start=AccessTools.Method(DC,"StartScheduledDialogImmediately");
 static ConditionalWeakTable<SaveInfo,string> writes=new ConditionalWeakTable<SaveInfo,string>();
 static ConditionalWeakTable<object,string> active=new ConditionalWeakTable<object,string>();
 static SaveInfo loading;
 static Snapshot pending, restoring;
 static BlueprintCue target;
 static int wait=-1;
 static bool starting,playing;
 static string[] groups={"LocalShownCues","LocalSelectedAnswers","LocalShownAnswerLists","LocalPassedChecks","LocalFailedChecks"};
 class Snapshot {
  public string dialog,cue,speaker,initiator,next,area;
  public string[] answers;
  public string[][] local;
 }
 static void Log(string text){mod.Logger.Log(text);}
 static object Field(object d,string name){return AccessTools.Field(DC,name).GetValue(d);}
 static string Id(SimpleBlueprint b){return b==null?null:b.AssetGuid.ToString();}
 static string[] Ids(IEnumerable items){return items.Cast<SimpleBlueprint>().Select(Id).ToArray();}
 static T Find<T>(string id) where T:SimpleBlueprint {
  T b=ResourcesLibrary.TryGetBlueprint(id) as T;
  if(b==null)throw new Exception("Missing blueprint "+id);
  return b;
 }
 static HarmonyMethod H(string name){return name==null?null:new HarmonyMethod(typeof(DialogCheckpoint),name);}
 static void Patch(Harmony h,Type t,string name,string pre=null,string post=null,string trans=null,string final=null){
  h.Patch(AccessTools.Method(t,name),H(pre),H(post),H(trans),H(final));
 }
 public static bool Load(UMM.ModEntry entry){
  mod=entry;
  var h=new Harmony("rt.dialogcheckpoint.v1");
  try{
   Patch(h,typeof(SaveManager),"PrepareSave",null,"Capture");
   Patch(h,typeof(SaveInfo),"GetWriteScope",null,"Write");
   Patch(h,typeof(ZipSaver),"SaveJson","Header");
   Patch(h,typeof(SaveManager),"LoadRoutine","Loading");
   Patch(h,typeof(SaveInfo),"GetReadScope",null,"Read");
   Patch(h,typeof(Game),"OnAreaLoadGameModeSet",null,"Ready");
   Patch(h,DC,"StartScheduledDialogImmediately",null,null,"Guard");
   Patch(h,DC,"set_CurrentCue",null,null,"Guard");
   Patch(h,DC,"PlayBasicCue",null,null,"Guard");
   Patch(h,DC,"PlayCue","BeforeCue",null,null,"AfterCue");
   Patch(h,DC,"AddAnswers","Answers");
   Patch(h,typeof(SaveManager),"IsSaveAllowed",null,null,"Guard");
   entry.OnUpdate=Update;
   entry.OnToggle=(e,on)=>{enabled=on;return true;};
   Log("Ready");
   return true;
  }catch(Exception ex){h.UnpatchAll(h.Id);entry.Logger.Error(ex.ToString());return false;}
 }
 static bool Eligible(){
  var g=Game.Instance;
  var d=g.DialogController;
  return enabled && !NetworkingManager.IsMultiplayer && !g.Player.IsInCombat &&
   g.IsModeActive(GameModeType.Dialog) && !g.IsModeActive(GameModeType.Cutscene) &&
   !g.IsModeActive(GameModeType.CutsceneProcessionalMap) && d.Dialog!=null && d.CurrentCue!=null &&
   d.FirstSpeaker!=null && Field(d,"<Initiator>k__BackingField")!=null &&
   !d.CuePlayScheduled && !d.DialogStopScheduled && (int)Field(d,"m_PlayingBookPageCount")==0 &&
   ((ICollection)Field(d,"m_Sequences")).Count==0 && d.Answers.Any() && restoring==null;
 }
 static bool Permit(bool original,SaveInfo.SaveType type){
  if(original)return true;
  if((int)type>1)return false;
  try{return Eligible();}catch(Exception e){Log(e.Message);return false;}
 }
 static bool Skip(){return starting||playing;}
 static BlueprintCueBase SavedCue(){return target;}
 // Keep the game's normal checks and only change the final dialogue gate.
 // Suppress one-shot actions only while reconstructing the saved page.
 static IEnumerable<CodeInstruction> Guard(IEnumerable<CodeInstruction> instructions,ILGenerator generator,MethodBase __originalMethod){
  int count=0;
  string method=__originalMethod.Name;
  foreach(var ins in instructions){
   var call=ins.operand as MethodInfo;
   if(call!=null && call.Name=="get_AllowSaveInCutscenesAndDialogs"){
    yield return ins;yield return new CodeInstruction(OpCodes.Ldarg_1);
    yield return CodeInstruction.Call(typeof(DialogCheckpoint),"Permit");count++;continue;
   }
   if(call!=null && (call.Name=="Run" && call.DeclaringType.Name=="ActionList" ||
     call.Name=="ApplyShiftDialog" || method==start.Name && (call.Name=="Select" && call.DeclaringType.Name=="CueSelection" || call.Name=="Check" && call.DeclaringType.Name=="ConditionsChecker"))){
    var normal=generator.DefineLabel();var done=generator.DefineLabel();
    var check=CodeInstruction.Call(typeof(DialogCheckpoint),"Skip");
    check.labels.AddRange(ins.labels);ins.labels.Clear();
    yield return check;yield return new CodeInstruction(OpCodes.Brfalse,normal);
    for(int i=0;i<call.GetParameters().Length+(call.IsStatic?0:1);i++) yield return new CodeInstruction(OpCodes.Pop);
    if(call.Name=="Select")yield return CodeInstruction.Call(typeof(DialogCheckpoint),"SavedCue");
    if(call.Name=="Check")yield return new CodeInstruction(OpCodes.Ldc_I4_1);
    yield return new CodeInstruction(OpCodes.Br,done);
    ins.labels.Add(normal);yield return ins;
    var end=new CodeInstruction(OpCodes.Nop);end.labels.Add(done);yield return end;count++;continue;
   }
   yield return ins;
  }
  if(count<(method==start.Name?4:method=="set_CurrentCue"?2:1))throw new Exception("Unsupported game build: "+method);
 }
 static void Capture(SaveInfo __0){
  writes.Remove(__0);
  if(!Eligible() || (int)__0.Type>1)return;
  var g=Game.Instance;var d=g.DialogController;
  var s=new Snapshot{area=Id(g.CurrentlyLoadedArea),dialog=Id(d.Dialog),cue=Id(d.CurrentCue),
   speaker=d.FirstSpeaker.UniqueId,initiator=((BaseUnitEntity)Field(d,"<Initiator>k__BackingField")).UniqueId,
   next=Id(Field(d,"m_ContinueCue") as SimpleBlueprint),answers=Ids(d.Answers),
   local=groups.Select(n=>Ids((IEnumerable)Field(d,n))).ToArray()};
  writes.Add(__0,JsonConvert.SerializeObject(s));
  Log("Captured "+s.cue+" answers "+string.Join(",",s.answers));
 }
 static object Saver(SaveInfo si){return AccessTools.Property(typeof(SaveInfo),"Saver").GetValue(si,null);}
 static void Write(SaveInfo __instance){
  string json;
  if(writes.TryGetValue(__instance,out json)){
   var saver=Saver(__instance);
   active.Remove(saver);active.Add(saver,json);writes.Remove(__instance);
  }
 }
 static void Header(object __instance,string __0){
  string json;
  if(__0!="header" || !active.TryGetValue(__instance,out json))return;
  active.Remove(__instance);
  AccessTools.Method(__instance.GetType(),"SaveJson").Invoke(__instance,new object[]{Key,json});
  Log("Embedded checkpoint");
 }
 static void Loading(SaveInfo __0){loading=__0;pending=null;wait=-1;restoring=null;}
 static void Read(SaveInfo __instance){
  if(!enabled || !ReferenceEquals(loading,__instance))return;
  try{
   object saver=Saver(__instance);var json=(string)AccessTools.Method(saver.GetType(),"ReadJson").Invoke(saver,new object[]{Key});
   if(string.IsNullOrEmpty(json))return;
   pending=JsonConvert.DeserializeObject<Snapshot>(json,new JsonSerializerSettings{TypeNameHandling=TypeNameHandling.None,MaxDepth=8});
   Log("Read "+pending.cue);
  }catch(Exception e){Log(e.ToString());}
 }
 static void Ready(){loading=null;if(pending!=null){wait=0;Log("Area ready");}}
 static void Update(UMM.ModEntry entry,float dt){
  if(restoring!=null && !starting && !playing && ++timeout>600){restoring=null;Log("Resume timed out");}
  if(wait<0 || pending==null)return;
  if(++wait>1800){pending=null;wait=-1;Log("Area timeout");return;}
  var g=Game.Instance;
  if(wait<10 || g.CurrentMode!=GameModeType.Default || g.IsLoadingProgressPaused)return;
  var s=pending;pending=null;wait=-1;
  try{
   if(!enabled || NetworkingManager.IsMultiplayer || Id(g.CurrentlyLoadedArea)!=s.area || g.DialogController.Dialog!=null || g.Player.IsInCombat)return;
   var dialog=Find<BlueprintDialog>(s.dialog);target=Find<BlueprintCue>(s.cue);
   var unit=g.State.AllBaseUnitsIncludingSpawning.First(x=>x.UniqueId==s.speaker);
   var who=g.State.AllBaseUnitsIncludingSpawning.First(x=>x.UniqueId==s.initiator);
   foreach(var id in s.answers)Find<BlueprintAnswer>(id);
   if(s.next!=null)Find<BlueprintCueBase>(s.next);
   if(s.local.Length!=groups.Length)throw new Exception("Invalid groups");
   for(int i=0;i<groups.Length;i++)foreach(var id in s.local[i])
    if(!AccessTools.Field(DC,groups[i]).FieldType.GetGenericArguments()[0].IsInstanceOfType(Find<SimpleBlueprint>(id)))throw new Exception("Invalid state");
   restoring=s;timeout=0;starting=true;
   start.Invoke(g.DialogController,new object[]{DialogController.SetupDialogWithUnit(dialog,unit,who)});
   Log("Resuming "+s.cue);
  }catch(Exception e){restoring=null;Log(e.ToString());}finally{starting=false;}
 }
 static int timeout;
 static void BeforeCue(DialogController __instance,BlueprintCueBase __0){
  if(restoring==null || __0!=target || Id(__instance.Dialog)!=restoring.dialog)return;
  playing=true;
  for(int i=0;i<groups.Length;i++){
   object set=Field(__instance,groups[i]);
   var add=set.GetType().GetMethod("Add");
   foreach(string id in restoring.local[i])add.Invoke(set,new object[]{Find<SimpleBlueprint>(id)});
  }
 }
 static bool Answers(DialogController __instance){
  if(!playing)return true;
  var list=(List<BlueprintAnswer>)Field(__instance,"m_Answers");list.Clear();
  list.AddRange(restoring.answers.Select(Find<BlueprintAnswer>));
  AccessTools.Field(DC,"m_ContinueCue").SetValue(__instance,restoring.next==null?null:Find<BlueprintCueBase>(restoring.next));
  return false;
 }
 static void AfterCue(DialogController __instance,Exception __exception){
  if(!playing)return;
  playing=false;restoring=null;
  Log(__exception!=null?__exception.ToString():"Restored "+Id(__instance.CurrentCue)+" answers "+string.Join(",",Ids(__instance.Answers)));
 }
}

