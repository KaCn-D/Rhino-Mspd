**Windows 加载修复预览版，待 Rhino 实机验收。**

preview.1 仅带 .NET 7 构建。在 Rhino 9 的 .NET Framework 运行时中，探测命令类型会报缺少 `System.Drawing.Primitives, Version=7.0.0.0`。本版在同一 `.yak` 内提供 .NET Framework 4.8 和 .NET Core 构建，Rhino 根据当前运行时加载对应构建。两个构建使用同一插件 ID、工具列和命令。

| 按钮 | 命令 |
| --- | --- |
| 局部装配间隙 | `_LocalAssemblyClearance` |
| 双轨约束均分曲线 | `_RailTweenCurves` |
| 命名构造平面快切 | `_QuickCPlane` |

- `schrodinger-0.1.0-preview.2-rh8_16-win.yak` 面向 Windows Rhino 8.16+ 和 Rhino 9。如已装 preview.1，先通过 `_PackageManager` 卸载，再安装新版并重启。
- `Schrodinger-0.1.0-preview.2-Windows-Acceptance.zip` 含三份 Rhino 样件、实机验证脚本和中文步骤。
- 本次构建会检查两个程序集的依赖、命令和工具列，并在 Windows .NET Framework 中复核导出类型能否加载。Rhino 中的实际安装、加载和命令交互待复测。
