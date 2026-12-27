param([Parameter(Mandatory)][string]$root,[Parameter(Mandatory)][string]$compiler)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$files=Get-ChildItem "$root/dotnet/*.dll" |Where-Object {$_.Name -match '^(System|netstandard|mscorlib)' -and $_.Name -notmatch 'Native'}
$files+=Get-Item "$root/BepInEx/core/BepInEx*.dll","$root/BepInEx/core/Il2CppInterop.Runtime.dll","$root/BepInEx/core/0Harmony.dll"
$files+=Get-ChildItem "$root/BepInEx/interop/*.dll"|Where-Object {$_.Name -match '^(Assembly-CSharp|PlayerEnums|Comfort|CoreServices|Il2Cppmscorlib|Il2CppSystem|Diz.Binding|UnityEngine.*|Unity.TextMeshPro|Sirenix.Serialization)\.dll$'}
$r=$files|ForEach-Object {'/r:"'+$_.FullName+'"'}
$r+=@('/target:library','/out:ResonanceHUD.dll','/nostdlib','/optimize+','/nologo','HudPlugin.cs','Tactical.cs','Armor.cs','Settings.cs','Feedback.cs')
$r|Set-Content hud.rsp
if(!(Test-Path $compiler)){$compiler="../$compiler"}
dotnet $compiler '@hud.rsp'
if($LASTEXITCODE){throw 'HUD build failed'}
} finally { Pop-Location }

