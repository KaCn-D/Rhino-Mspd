# 局部装配间隙 0.1.0 · Windows Rhino 验收

这个测试包使用原功能分支的 0.1.0 插件二进制。包内的 `LocalAssemblyClearance-demo.3dm` 包含 30.00 mm 插块、30.10 mm 槽和两个选面视角，单位为毫米，绝对公差为 0.001 mm。插块沿槽长方向伸出一段，以便看清右面。用于配合的横向尺寸和左侧、底面定位关系与验收要求一致。

## 安装与准备

1. 在 Windows Rhino 8.16 及以上或 Rhino 9 的 .NET Core 模式下，解压测试包到固定文件夹。尚未安装旧版时，将 `LocalAssemblyClearance.rhp` 拖入 Rhino。已经安装同一 0.1.0 版本时可直接使用。两个 JSON 文件与 `.rhp` 保持在同一目录。
2. 用 `_LocalAssemblyClearanceSelfTest`，按 Enter，记录命令行是否出现 `PASS: slot wall, insert wall, and rejected geometry checks.`。这是 Rhino 几何内核的自检。
3. 打开 `LocalAssemblyClearance-demo.3dm`，运行 `_4View`，然后执行 `_RunPythonScript`，选择同目录的 `VerifyClearance.py` 文件并选 `Baseline`。脚本验证初始尺寸，并将两个模型视口设为着色的选面视角。若预设视角加载失败，可在着色透视视口里转动模型来分别选面。

## 交互验收

运行 `_LocalAssemblyClearance`，按提示选下面两个面。必要时按住 Ctrl+Shift 点面内部。避开边线、槽外壁和槽壁顶部。

- 在 `QA Insert Right Face` 中点蓝色插块伸出槽口部分的 **右侧面**。参考面为 X=30.00 mm。
- 在 `QA Slot Right Wall` 中点米色槽后半段空腔里的 **右内壁**。初始右内壁为 X=30.10 mm。

| 次序 | 操作 | 检查 |
| --- | --- | --- |
| 1 | 输入 `0.30`，观察预览后按 Esc。再运行 `VerifyClearance.py`，选 `Cancelled`。 | 命令报告当前间隙 0.10 mm、移动量 0.20 mm。预览可见，取消后脚本报告间隙仍为 0.10 mm。 |
| 2 | 重跑命令并选择同一对面，输入 `0.30`，选 `Apply`。运行脚本并选 `Applied`。 | 右内壁到 X=30.30 mm，间隙为 0.30 mm。左定位面仍为 X=0，槽底仍为 Z=0，修改件仍为有效闭合实体。 |
| 3 | 执行一次 `_Undo`，再运行脚本并选 `Undone`。 | 右内壁恢复到 X=30.10 mm，间隙恢复为 0.10 mm。左侧、槽底和参考插块均通过复核。 |

如验收脚本失败，可以用 `_Check`、`_What` 及测距命令核对模型。请保留脚本或插件的第一条报错。用 F2 打开命令历史，回传 Rhino 完整版本、自检结果、各阶段的 `PASS` 或 `FAIL`，以及预览中橙色原面和青色新面是否可辨认。

## 已验证范围

原插件已在云端通过 Release 编译和 14 项数值用例。测试包复用同一构建，样件已用 Rhino3dm 读回，核对单位、定位平面、两个闭合 Brep 和两个保存视角。`VerifyClearance.py` 已通过语法检查，Windows Rhino 内的运行结果待实机回传。
