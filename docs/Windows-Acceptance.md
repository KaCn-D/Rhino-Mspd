# Schrodinger 0.1.0-preview.2 · Windows 实机验收

适用于 Windows Rhino 8.16 及以上和 Rhino 9。Yak 包包含 .NET Framework 4.8 和 .NET Core 构建，Rhino 按当前运行时选择。Rhino 8.16 是局部装配间隙所需 RhinoCommon 方法的最低版本。

## 更新与安装

如果已装同名 preview.1，先从 `_PackageManager` 卸载 `schrodinger` 并退出 Rhino，再安装 preview.2。保留当前运行时设置，以便复测原先的加载故障。

1. 若装过旧名的 `rhino-mspd` 预览包，先到 `_PackageManager` 的已安装页卸载它，再退出 Rhino。也可在 Rhino 已关闭时用目标版本的 `Yak.exe uninstall rhino-mspd`。旧包和 `schrodinger` 使用同一个插件 ID，应在同一 Rhino 版本中只保留一个。
2. 若已装过独立版，在目标 Rhino 版本运行 `_PlugInManager`，找到 `LocalAssemblyClearance`、`RailTweenCurves` 和 `QuickCPlane` 中已安装的条目。对每个启用加载保护或取消「已启用」，然后退出 Rhino。独立版文件可留作回退。
3. 双击从 GitHub Releases 下载的 `schrodinger-0.1.0-preview.2-rh8_16-win.yak`。若文件关联会打开另一版 Rhino，可退出后在 PowerShell 里显式调用目标版本的 `Yak.exe`：

   ```powershell
   & "C:\Program Files\Rhino 9\System\Yak.exe" install "C:\Downloads\schrodinger-0.1.0-preview.2-rh8_16-win.yak"
   ```

   Rhino 8 用户将示例路径中的 `Rhino 9` 改为 `Rhino 8`。安装完成后重新启动同一个 Rhino 版本。
4. 启动 Rhino，在工具列清单中找到 `Mspd`。若未显示，运行 `_Toolbar`，在 `Schrodinger` 工具列库中显示 `Mspd`。若该库未列出，先运行一个工具箱命令触发加载，再检查。需要手动打开 RUI 时，可在 `_PlugInManager` 中通过插件所在文件夹找到同名 `Schrodinger.rui`。
5. 按顺序点三个按钮，分别核对 Rhino 命令行启动 `LocalAssemblyClearance`、`RailTweenCurves`、`QuickCPlane`。用 `_PlugInManager` 的命令清单核对它们属于 `Schrodinger`，旧独立插件在重启后应处于停用状态。

## 局部装配间隙

1. 运行 `_LocalAssemblyClearanceSelfTest` 并按 Enter，记录 Rhino 几何内核自检结果。
2. 打开 `LocalAssemblyClearance-demo.3dm`，运行 `_4View`。用 `_RunPythonScript` 运行 `VerifyClearance.py` 并选择 `Baseline`。安装包在同一工具箱保留了原自检命令。
3. 点工具列第一个按钮。在 `QA Insert Right Face` 选择蓝色插块伸出部分的右面，在 `QA Slot Right Wall` 选择槽后半段空腔的右内壁。必要时按住 Ctrl+Shift 点面内部。输入 `0.30`，应报告原间隙 `0.10 mm` 和偏移 `0.20 mm`，并显示橙色原面与青色新面。
4. 首次按 Esc，运行脚本选 `Cancelled`，间隙仍为 `0.10 mm`。再做一次并选 `Apply`，脚本选 `Applied` 应报告间隙 `0.30 mm`、左壁 `X=0`、底面 `Z=0`、槽为有效闭合实体。执行一次 `_Undo` 后，脚本选 `Undone` 验证恢复至 `0.10 mm`。

## 双轨约束均分曲线

1. 打开 `RailTweenCurves-demo.3dm`，在 Top 视口观察。中间两条为主曲线，两侧向外弯的是轨道。
2. 点第二个按钮，依次选两条主曲线与两条轨道，输入 `3`。确认青色预览，按 Esc，文档应仍只有四条输入曲线。
3. 重跑，调换两条轨道的选择顺序后选 `Apply`。生成三条线，两端分别位于轨道弧长的 25%、50% 和 75% 处。中间线端点约为 `(-10,15,0)` 和 `(48,15,0)`。用 `_What` 核对三条新线均为 Degree 3、4 个控制点。一次 `_Undo` 应撤销三条新线。

## 命名构造平面快切

1. 打开 `QuickCPlane-demo.3dm` 并保留至少两个模型视口。Rhino 建模辅助使用 Standard 构造平面模式。
2. 点第三个按钮，搜索 `Fixture A`，按 Enter 恢复。再搜索 `侧面 B` 并双击。两个原点分别为 `(15,-10,5)` 和 `(40,12,30)`，第二个平面的 X/Y/Z 轴分别对应世界的 +Y/+Z/+X。
3. 用 `_RunPythonScript` 运行 `VerifyQuickCPlane.py`。脚本做 A → B → A 连续切换，核对原点、三轴、当前视口范围、相机、网格及几何。最后按 Esc 验证取消。

## 回传及更新

回传 Rhino 完整版本、.NET 运行时、哪个按钮和功能通过、第一条错误以及你观察到的预览或布局情况。若使用多个 Rhino 版本，请分别记录。安装正式版或较新预览版时，关闭 Rhino 后用目标版本的 `Yak.exe install` 安装新包，再启动 Rhino。旧独立插件在继续使用工具箱期间保持停用。正式升级时另行验证旧按钮、新按钮和已有布局。

要退回独立版，可先用目标 Rhino 自带的 `Yak.exe uninstall schrodinger` 或 `_PackageManager` 的已安装页移除预览包。退出再打开 Rhino 后，在 `_PlugInManager` 恢复需要的独立插件。
