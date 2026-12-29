# Resonance HUD 1.1.5 · Build and verification / 构建与验证

This revision reformats the 1.1.5 source, explains raid cleanup and exposes the rule tests through the build script. The original release tag remains unchanged. The plugin runs on clients only.

本次整理对应 HUD 1.1.5，保留原发布标签和插件版本。源码包含客户端、配置、补丁、布局和测试，无需服务端插件。

## Prerequisites / 环境

- Windows, PowerShell 7, .NET 10 runtime and an SPT 5.0 installation. Launch the game once to generate BepInEx interop assemblies.
- Use Roslyn from Microsoft.Net.Compilers.Toolset 4.14.0 (the tested compiler is `tasks/netcore/bincore/csc.dll`) or a compatible .NET SDK.
- Extract SPTushonka.Analyzers.IL2CPP 1.3.5.1-48982.8 from the SPT NuGet feed to `analyzer/` or pass the DLL path with `-Analyzer`.

先启动一次游戏生成互操作程序集。将上面的编译器与分析器解压到本地，按实际位置替换以下路径，在仓库根目录执行。

```powershell
./build.ps1 -root 'D:\SPT' -compiler 'D:\tools\tasks\netcore\bincore\csc.dll' -Analyzer 'D:\tools\SPTushonka.Analyzers.IL2CPP.dll' -Test
Get-FileHash ./ResonanceHUD.dll -Algorithm SHA256
```

The build writes `ResonanceHUD.dll` locally. The optional `-Test` switch compiles and runs `RulesTest.cs` against that DLL using the local SPT server runtime configuration. It checks magazine tracking, layout, aiming, hit feedback and projection. No files are installed into the game.

输出为仓库根目录中的 `ResonanceHUD.dll`。测试使用本机 SPT_Runtime 运行时配置，检查弹匣、布局、瞄准、命中反馈和投影，不会覆盖游戏文件。

To review the code, start with `HudPlugin.cs` for startup, state and disposal, `Patches.cs` for hooks, `Settings.cs` for options and `Layout.cs` for positioning. Game libraries are supplied by your installation. Compiler versions and inputs can affect binary hashes.
