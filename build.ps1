param($a,$u)
$ErrorActionPreference='Stop'
Set-Location $a
$refs='Newtonsoft.Json','Kingmaker.Controllers.Enums','Kingmaker.ElementsSystem.Interfaces','Code.DialogueSystem.Interfaces','GameCore.Mics.InterfaceServiceLocator.InterfaceServiceLocator','mscorlib','System','System.Core','Kingmaker.Controllers.Interfaces','StateHasher','MemoryPack','Kingmaker.Blueprints.JsonSystem.Hepers','Owlcat.Runtime.Core','Kingmaker.UI.Models.Tooltip.Base','netstandard','0Harmony','Code','RogueTrader.GameCore','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule','UnityEngine.InputLegacyModule','Kingmaker.PubSubSystem.Core.Interfaces','Kingmaker.Blueprints.Base','Kingmaker.Localization.Enums'
$argsList=foreach($ref in $refs){"/r:$ref.dll"}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /utf8output  /noconfig /nostdlib+ /target:library /optimize+ "/out:$PSScriptRoot\DialogCheckpoint.dll" "/r:$u\UnityModManager.dll" @argsList "$PSScriptRoot\DialogCheckpoint.cs"
if($LASTEXITCODE){throw 'Build failed'}







