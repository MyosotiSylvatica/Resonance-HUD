# Legacy build
PowerShell 7, .NET 10.0.12, Roslyn 4.14.0. Use build.ps1 -Root <references> -Compiler <csc.dll> -Test.
Extract packages under their lower-case names. EscapeFromTushonka.GameLibs 0.16.9.5-40743.2, BepInEx.BaseLib 5.4.21, UnityEngine.Modules 2022.3.43, HarmonyX 2.10.1 and NETStandard.Library.Ref 2.1.0. No SPT module assemblies are linked. CS1701 is expected for HarmonyX netstandard 2.0 against 2.1.
Run verify.ps1 -Cecil <Mono.Cecil.dll> after building. Distribute only bin/ResonanceHUD.dll, Defaults, README.md, CHANGELOG.md and LICENSE under BepInEx/plugins/ResonanceHUD. Keep separate from the SPT 5 package.
