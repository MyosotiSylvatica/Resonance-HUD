# Resonance HUD 1.5.0.2 — build and verify

Use the source archive or commit associated with the release you are checking. Keep the
original file contents and the seven compressed image resources intact. The build runs
locally and writes only to `bin/`. It does not install the mod or change game files.

## Requirements

* Windows x64, PowerShell 7 and the .NET 10 x64 runtime on PATH. The reference build
  used PowerShell 7.7.0, Microsoft.NETCore.App 9.0.17 for Roslyn and 10.0.12 for the
  tests. Roslyn also permits major-version roll-forward. No .NET SDK is required.
* A local SPT 5 client for game build 1.3.5.1.48982 with SPTushonka.Reflection 5.0.1.
  Launch the client once to generate `BepInEx/interop`. Use the folder containing
  `dotnet` and `BepInEx` as `-Root`. The response file generated during compilation
  lists all references. Fika is optional. Game and Fika binaries are not distributed.
* The two NuGet packages below. Keep the compiler package contents together, including
  its dependencies and runtime configuration. The build checks the hashes of the
  compiler and analyzer entry assemblies before invoking Roslyn.

| Package | Version | Package SHA-256 |
| --- | --- | --- |
| [Microsoft.Net.Compilers.Toolset](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.14.0) | 4.14.0 | `941A9CF3EA618D88D01A3DD6B1A45A06BCF07716A9F81CE4031CAA3EDD24A845` |
| [SPTushonka.Analyzers.IL2CPP](https://nuget.sp-tushonka.com/v3/index.json) | 1.3.5.1-48982.8 | `C2ADF51DC56BAC373D4B83F6BEC048198D80A6CFEDF072B928E48DFF73D03DC7` |

## Obtain the build tools

If the packages are already available locally, skip the download and point the build
at the extracted files. Otherwise run this optional block from the repository root in
PowerShell. It reads each NuGet v3 feed separately and verifies each package before
extracting it into a new temporary directory.

```powershell
$ErrorActionPreference = 'Stop'
$tools = Join-Path $env:TEMP ("ResonanceHud-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tools | Out-Null

function Get-HudToolPackage($Feed, $Id, $Version, $Hash) {
    $base = (Invoke-RestMethod -Uri $Feed).resources |
        Where-Object { $_.'@type' -eq 'PackageBaseAddress/3.0.0' } |
        Select-Object -First 1 -ExpandProperty '@id'
    if (!$base) { throw "No package endpoint in $Feed" }
    $url = $base.TrimEnd('/') + "/$Id/$Version/$Id.$Version.nupkg"
    $archive = Join-Path $tools "$Id.zip"
    Invoke-WebRequest -Uri $url -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $Hash) {
        throw "Package checksum mismatch for $Id"
    }
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $tools $Id)
}

Get-HudToolPackage 'https://api.nuget.org/v3/index.json' 'microsoft.net.compilers.toolset' '4.14.0' '941A9CF3EA618D88D01A3DD6B1A45A06BCF07716A9F81CE4031CAA3EDD24A845'
Get-HudToolPackage 'https://nuget.sp-tushonka.com/v3/index.json' 'sptushonka.analyzers.il2cpp' '1.3.5.1-48982.8' 'C2ADF51DC56BAC373D4B83F6BEC048198D80A6CFEDF072B928E48DFF73D03DC7'
```

## Compile and run the offline tests

Replace the example game directory with your local path. Keep the same PowerShell
session if you ran the download block.

```powershell
$params = @{
    Root = 'D:\SPT'
    Compiler = "$tools/microsoft.net.compilers.toolset/tasks/netcore/bincore/csc.dll"
    Analyzer = "$tools/sptushonka.analyzers.il2cpp/analyzers/dotnet/cs/SPTushonka.Analyzers.IL2CPP.dll"
}
./build.ps1 @params -Test
```

The build passes the production files directly to Roslyn in a fixed order, with
optimization, deterministic compilation and source path mapping enabled. The
`HudPlugin.*.cs` parts are sorted ordinally after `HudPlugin.cs`. Each `.gz` file is
embedded unmodified under its filename. No source generator outside the compiler
invocation, minification, obfuscation or post-build rewriting is needed.

The rules suite loads `bin/ResonanceHUD.dll` and checks the rules and embedded
resources. The audio suite compiles `Feedback.cs` against simulated engine
interfaces. It deliberately invalidates clips to exercise fallback, so its fallback
messages are expected. It cannot verify audible output, rendering or multiplayer
timing. To rerun the tests after a successful build, use
`./test.ps1 -Root $params.Root -Compiler $params.Compiler`.

## Compare the release

The final console line prints the SHA-256 of `bin/ResonanceHUD.dll`.
`bin/SHA256SUMS.txt` lists the local source, resource, script and test inputs and
the resulting DLL. `bin/REFERENCES.sha256` records the external assemblies relative
to the game directory. The response files contain local paths and are for local
inspection only. Distribute only the plugin DLL and its documented runtime files.

Compare the rebuilt DLL with the DLL extracted from the matching release archive.
The ZIP and DLL have separate hashes. A local build's hashes alone cannot establish
that a downloaded release matches it.

```powershell
$release = 'D:\ExtractedRelease\BepInEx\plugins\ResonanceHUD\ResonanceHUD.dll'
$publishedHash = (Get-FileHash -LiteralPath $release -Algorithm SHA256).Hash
$rebuiltHash = (Get-FileHash -LiteralPath ./bin/ResonanceHUD.dll -Algorithm SHA256).Hash
if ($publishedHash -ne $rebuiltHash) { throw 'Release and rebuilt DLL differ.' }
$rebuiltHash
```

For a mismatch, compare the release revision, package versions and resource hashes
first. Check the local reference list against the reference build, especially
generated interop assemblies. Different SPT builds can produce different outputs.

## Review notes

The seven gzip resources contain image data. Each starts with two little-endian Int32 dimensions followed by bottom-up RGBA pixels. The rules test validates these resources.
For an independent comparison of muzzle projection see [Simple Crosshair](https://github.com/DrakiaXYZ/SPT-SimpleCrosshair/blob/cff5bbe125d2c7b549b86c4521f9c9ccbad84286/UI/SimpleCrosshairComponent.cs#L235-L310).

The -Test step also exports the five original mono 24 kHz PCM WAV files into bin/Defaults from the built-in fallback synthesizer. Package this folder beside the DLL. The offline harness simulates Unity APIs and cannot measure real mixer output or game frame times.









