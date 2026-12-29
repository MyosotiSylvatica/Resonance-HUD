param(
    [Parameter(Mandatory)] [string]$root,
    [Parameter(Mandatory)] [string]$compiler,
    [string]$Analyzer = $env:ROT_ANALYZER,
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $root).Path
$compiler = (Resolve-Path -LiteralPath $compiler).Path
if (!$Analyzer) {
    $Analyzer = Join-Path $PSScriptRoot 'analyzer/analyzers/dotnet/cs/SPTushonka.Analyzers.IL2CPP.dll'
}
$Analyzer = (Resolve-Path -LiteralPath $Analyzer).Path

Push-Location $PSScriptRoot
try {
    $libraries = Get-ChildItem "$root/dotnet/*.dll" | Where-Object {
        $_.Name -match '^(System|netstandard|mscorlib)' -and $_.Name -notmatch 'Native'
    }
    $libraries += Get-Item "$root/BepInEx/core/BepInEx*.dll",
        "$root/BepInEx/core/Il2CppInterop.Runtime.dll", "$root/BepInEx/core/0Harmony.dll"
    $libraries += Get-ChildItem "$root/BepInEx/interop/*.dll" | Where-Object {
        $_.Name -match '^(Assembly-CSharp|PlayerEnums|Comfort|CoreServices|Il2Cppmscorlib|Il2CppSystem|Diz.Binding|UnityEngine.*|Unity.TextMeshPro|Sirenix.Serialization)\.dll$'
    }
    $libraries += Get-Item "$root/BepInEx/plugins/sptushonka/SPTushonka.Reflection.dll"
    $references = $libraries | ForEach-Object { '/r:"' + $_.FullName + '"' }
    $options = @('/nostdlib', '/optimize+', '/nologo', '/deterministic+')
    $sources = @('Patches.cs', 'Launcher.cs', 'Layout.cs', 'HudPlugin.cs',
        'Tactical.cs', 'Armor.cs', 'Settings.cs', 'Feedback.cs')
    $references + $options + $sources + @(
        '/analyzer:"' + $Analyzer + '"'
        '/target:library'
        '/out:ResonanceHUD.dll'
    ) | Set-Content hud.rsp -Encoding utf8
    dotnet $compiler '@hud.rsp'
    if ($LASTEXITCODE) { throw 'HUD build failed' }

    if ($Test) {
        $references + $options + @(
            '/r:ResonanceHUD.dll', '/target:exe', '/out:RulesTest.dll', 'RulesTest.cs'
        ) | Set-Content tests.rsp -Encoding utf8
        dotnet $compiler '@tests.rsp'
        if ($LASTEXITCODE) { throw 'HUD tests failed to compile' }
        dotnet exec --runtimeconfig "$root/SPT_Runtime/SPT.Server.runtimeconfig.json" RulesTest.dll
        if ($LASTEXITCODE) { throw 'HUD tests failed' }
    }
} finally {
    Pop-Location
}
