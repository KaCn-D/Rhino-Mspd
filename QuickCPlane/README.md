# Rhino 命名构造平面快切

版本 0.1.0。使用 C#、RhinoCommon 和 Eto.Forms。面向 Windows Rhino 8.16 及以上版本和 Rhino 9 的 .NET Core 模式。

## 安装与使用

1. 将 ZIP 解压到固定目录，把 `QuickCPlane.rhp` 拖入 Rhino。将 `.deps.json` 和 `.runtimeconfig.json` 与插件放在一起。也可以用 `_PlugInManager` 安装。若 Rhino 正在使用 .NET Framework，先通过 `_SetDotNetRuntime` 选择 .NET Core 并重启。
2. 点击待切换的视口，运行 `_QuickCPlane`。搜索框可输入完整名称或部分文字，支持中文和空格。显示结果时用方向键进入列表，按 Enter、双击或点「恢复」。按 Esc、点「取消」或关闭窗口可退出。
3. 如果要给固定的平面绑定工具栏按钮，可将下面的宏粘贴到按钮编辑器，并将双引号里的内容替换为实际名称。

```text
! _-QuickCPlane "Fixture A"
```

命令读取当前 .3dm 的命名构造平面表。确认时只恢复当前视口的原点和 X/Y/Z 轴，保留该视口原有的网格与捕捉参数。相机、其他视口、几何及已保存的命名条目都保持原样。命令要求 Rhino 的建模辅助使用 **Standard 构造平面模式**。Universal 模式联动多个视口，会先提示切换至 Standard。

## 测试与验收

从仓库根目录用 .NET 8 SDK 编译并运行跨平台测试：

```powershell
dotnet build .\QuickCPlane\QuickCPlane.csproj -c Release -warnaserror
dotnet run --project .\QuickCPlane\tests\Portable\Portable.csproj -c Release -- ./QuickCPlane-demo.3dm
```

生成的插件在 `QuickCPlane/bin/Release/net7.0/`。测试使用 Rhino3dm/OpenNURBS 读写 .3dm，使用模拟视口检查选择逻辑、连续切换与拒绝路径。共 7 组，已在云端通过。

Windows Rhino 实机验收：

1. 打开 ZIP 中的 `QuickCPlane-demo.3dm`。使用至少两个模型视口，例如用 `_4View`。将建模辅助设为 Standard 构造平面。运行 `_RunPythonScript`，选择同包内的 `VerifyQuickCPlane.py`。脚本会调用命令的按名模式做 A → B → A 切换并检查起点、三轴、相机、网格、其他视口和几何。最后出现选择窗口时按 Esc，应再得到一条 `PASS`。
2. 单独运行 `_QuickCPlane`，分别搜索 `Fixture` 与 `侧面`。用 Enter 和双击确认各一次，核对下面的原点与轴向。再打开窗口并尝试用关闭按钮和「取消」退出，检查视口仍停留在上一次已恢复的平面。

| 名称 | 原点 | X 轴 | Y 轴 | Z 轴 |
| --- | --- | --- | --- | --- |
| Fixture A | (15, -10, 5) | (1, 0, 0) | (0, 1, 0) | (0, 0, 1) |
| 侧面 B | (40, 12, 30) | (0, 1, 0) | (0, 0, 1) | (1, 0, 0) |

真实 Rhino 宿主下的插件加载、对话框键盘行为、活动视口写入与上述隔离验收仍待执行。
