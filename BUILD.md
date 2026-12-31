# Resonance HUD 1.4.4 for SPT 4.1.6 (experimental)

Use PowerShell 7, .NET 10.0.12, Roslyn 4.14.0 (Microsoft.Net.Compilers.Toolset tasks/netcore/bincore/csc.dll) and CSharpier 1.x. Use the same reference package versions and directory names below. No game assemblies are distributed. This is a Mono client build only. The .NET 10 test process does not simulate the full client.

Extract each package into its lowercase ID folder below a common reference root. The first four packages are from https://nuget.sp-tushonka.com/v3/index.json and the last two from https://api.nuget.org/v3/index.json.

* EscapeFromTushonka.GameLibs 0.16.9.5-40743.2
* SPTushonka.Modules 4.1.6
* BepInEx.BaseLib 5.4.21
* UnityEngine.Modules 2022.3.43
* HarmonyX 2.10.1
* NETStandard.Library.Ref 2.1.0

Run pwsh -File ./build.ps1 -Root <reference-root> -Compiler <csc.dll> -Test from the source root. Check bin/SHA256SUMS.txt and bin/REFERENCES.sha256 against the release. Ship only the plugin DLL, generated Defaults WAVs and documentation. Roslyn may report CS1701 when resolving netstandard 2.0 against 2.1. Test in a separate 4.1.6 client before relying on the build.
