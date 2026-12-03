**Windows 预览版，待 Rhino 实机验收。**

本次将同一预览版本改名为 Schrodinger。若已安装旧名 `rhino-mspd`，请先卸载旧包，再安装 `schrodinger`。旧名附件可用于回退。

一次安装可测试三个命令。包内为一个 `Schrodinger.rhp`、同名 `Schrodinger.rui` 和一个 `Mspd` 工具列。

| 按钮 | 原命令名 |
| --- | --- |
| 局部装配间隙 | `_LocalAssemblyClearance` |
| 双轨约束均分曲线 | `_RailTweenCurves` |
| 命名构造平面快切 | `_QuickCPlane` |

- `schrodinger-0.1.0-preview.1-rh8-win.yak` 为预览安装包，面向 Windows Rhino 8.16+ 和 Rhino 9 的 .NET Core 模式。
- `Schrodinger-0.1.0-preview.1-Windows-Acceptance.zip` 含三份 Rhino 样件、实机验证脚本和中文步骤。
- 构建任务检查了三个已有测试项目及安装包中的程序集、插件标识、按钮宏和图标。Windows Rhino 下的安装、按钮、预览与撤销待实机验收。
- 并入 `main` 的正式版本按单个功能验收，由独立 PR 合入，再从主分支构建。本预览包含的功能分别保留验收状态。
