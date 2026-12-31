#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Root,
    [Parameter(Mandatory)] [string] $Compiler,
    [switch] $Test
)

$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path

function Test-BuildTool([string] $Path, [string] $ExpectedHash) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $ExpectedHash) {
        throw "Unexpected build tool: $Path. See BUILD.md for the pinned versions."
    }
}

Test-BuildTool $Compiler 'A0A03D13496C6461CFD8D84B587B7E60E8EE226F5D17F3C66968CD775D4727D0'

Push-Location -LiteralPath $PSScriptRoot
try {
    $null = New-Item -ItemType Directory -Path bin -Force
    $folders = @(
        'bepinex.baselib/lib/netstandard2.0', 'escapefromtushonka.gamelibs/ref/netstandard2.0',
        'harmonyx/lib/netstandard2.0', 'netstandard.library.ref/ref/netstandard2.1',
        'sptushonka.modules/lib/netstandard2.1', 'unityengine.modules/lib/netstandard2.0'
    )
    [string[]] $libraries = foreach ($folder in $folders) {
        (Get-ChildItem -LiteralPath (Join-Path $Root $folder) -Filter '*.dll' -File).FullName
    }
    [Array]::Sort($libraries, [StringComparer]::Ordinal)
    $references = $libraries | ForEach-Object { '/reference:"' + $_ + '"' }

    # Preserve partial-class initialization order. Only production sources go into the plugin.
    [string[]] $parts = @(Get-ChildItem -LiteralPath . -Filter 'HudPlugin.*.cs' -File -Name)
    [Array]::Sort($parts, [StringComparer]::Ordinal)
    $sources = @(
        'Studio.cs', 'Presets.cs', 'Strip.cs', 'Patches.cs', 'Launcher.cs', 'Layout.cs', 'HudPlugin.cs'
        $parts
        'Tactical.cs', 'Armor.cs', 'Settings.cs', 'Feedback.cs', 'Media.cs'
    )
    $resources = @('brand.gz', 'range.gz', 'tab0.gz', 'tab1.gz', 'tab2.gz', 'tab3.gz', 'tab4.gz')
    $options = @(
        '/target:library', '/nologo', '/nostdlib', '/optimize+', '/deterministic+', '/debug-'
        '/out:bin/ResonanceHUD.dll'
        '/pathmap:"' + $PSScriptRoot + '=/_/ResonanceHUD"'
        '/warnaserror:CS8032,CS8034,CS9057,AD0001'
    )
    $resourceOptions = $resources | ForEach-Object { "/resource:$_,$_" }
    $references + $options + $sources + $resourceOptions |
        Set-Content -LiteralPath bin/build.rsp -Encoding utf8
    dotnet $Compiler /noconfig '@bin/build.rsp'
    if ($LASTEXITCODE) { throw 'HUD build failed.' }

    if ($Test) {
        & ./test.ps1 -Root $Root -Compiler $Compiler
    }

    # Record the exact external reference set without publishing local paths or game DLLs.
    $libraries | ForEach-Object {
        $relativePath = [IO.Path]::GetRelativePath($Root, $_).Replace('\', '/')
        (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash + '  ' + $relativePath
    } | Set-Content -LiteralPath bin/REFERENCES.sha256 -Encoding utf8
    $inputs = $sources + $resources + @(
        'build.ps1', 'test.ps1'
        'tests/RulesTest.cs', 'tests/RulesTest.runtimeconfig.json'
        'tests/audioHarness.cs', 'tests/audioHarness.runtimeconfig.json'
        'bin/ResonanceHUD.dll'
    )
    $inputs | ForEach-Object {
        (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash + '  ' + $_
    } | Set-Content -LiteralPath bin/SHA256SUMS.txt -Encoding ascii
    Get-Content -LiteralPath bin/SHA256SUMS.txt -Tail 1
}
finally {
    Pop-Location
}
