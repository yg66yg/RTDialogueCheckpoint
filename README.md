# Dialogue Checkpoint · 对话中存档

[Download v0.1.0 beta / 下载测试版](./DialogCheckpoint-0.1.0.zip)

## 中文
《战锤40K：行商浪人》单人模式下，等普通 NPC 对话的回答选项出现后，按 Esc → 保存游戏 → 新存档。载入后，模组会尝试恢复当前台词、回答顺序和本轮已选记录。对话状态保存在 .zks 内，无需单独复制文件。

**请保留一份对话前的普通存档。** 这个测试版仅在织血罗网圣殿的宿老对话中实测过手动存档、读档和继续选择。没有实现对话前后自动保存。请使用 Esc 菜单，F5 未验证成功。联机、战斗、过场、书页事件、连续播放和没有回答选项的页面不在支持范围内。脚本触发的特殊对话、技能检定及其他模组可能影响恢复。恢复失败时请读对话前的普通档。

退出游戏，解压后将 DialogCheckpoint 整个文件夹放到下方 UnityModManager 目录，确认文件夹内直接包含 DLL 和 Info.json。重启游戏。卸载前请先结束对话并另存普通档，再退出并移走模组文件夹。读取对话档时需要本模组。

## English
In Warhammer 40,000 Rogue Trader, wait for reply choices in a single-player NPC conversation. Choose Esc → Save Game → New Save. On load the mod attempts to restore the current line, reply order and local dialogue history from the .zks file.

**Keep a separate normal save before talking.** This beta was tested by saving mid-conversation with the elder in the Temple of the Bloodspun Web, reloading the same choices and selecting a reply. Use the Esc menu. F5 did not produce a confirmed save. No automatic saves are added. Multiplayer, combat, cutscenes, book events, sequences and pages without replies are unsupported. Scripted encounters, checks and other mods may affect restoration. If anything looks wrong, use your earlier normal save.

Exit the game. Extract the DialogCheckpoint folder under the following directory. The DLL and Info.json must be directly inside DialogCheckpoint. Restart the game. Keep the mod enabled when loading a dialogue save. To uninstall, finish the conversation, make a new normal save, exit and remove the folder.

    %USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager

## Build / 编译
Windows PowerShell with .NET Framework 4.x. Pass the game Managed path and the folder containing UnityModManager.dll as absolute paths.

    .\build.ps1 "D:\Games\Rogue Trader\WH40KRT_Data\Managed" "$env:USERPROFILE\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager"
