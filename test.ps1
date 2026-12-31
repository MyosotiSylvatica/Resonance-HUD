#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Root,
    [Parameter(Mandatory)] [string] $Compiler
)

$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
Push-Location -LiteralPath $PSScriptRoot
try {
    if (!(Test-Path -LiteralPath bin/ResonanceHUD.dll)) {
        throw 'Build with ./build.ps1 -Test first.'
    }
    $references = Get-ChildItem -LiteralPath (Join-Path (Split-Path (Get-Command dotnet).Source) "shared/Microsoft.NETCore.App/10.0.12") -File -Filter '*.dll' |
        Where-Object { $_.Name -match '^(System|mscorlib|netstandard)' -and $_.Name -notmatch 'Native' } |
        ForEach-Object { '/reference:"' + $_.FullName + '"' }

    function Invoke-HudTest([string] $Name, [string] $Dependency) {
        $options = @(
            '/target:exe', '/nologo', '/nostdlib', '/deterministic+'
            "/out:bin/$Name.dll"
            $Dependency
            "tests/$Name.cs"
        )
        $references + $options | Set-Content -LiteralPath "bin/$Name.rsp" -Encoding utf8
        dotnet $Compiler /noconfig "@bin/$Name.rsp"
        if ($LASTEXITCODE) { throw "$Name failed to compile." }
        dotnet exec --runtimeconfig "tests/$Name.runtimeconfig.json" "bin/$Name.dll"
        if ($LASTEXITCODE) { throw "$Name failed." }
    }

    # The rules suite loads the built plugin. Audio tests compile the same source against test doubles.
    Invoke-HudTest 'RulesTest' '/reference:bin/ResonanceHUD.dll'
    Invoke-HudTest 'audioHarness' 'Feedback.cs'
}
finally {
    Pop-Location
}
