# Rhino 局部装配间隙

版本 0.1.0。使用 C# 和 RhinoCommon，面向 Windows Rhino 8.16 及以上版本和 Rhino 9 的 .NET Core 模式。Rhino 8.16 是 `Brep.PushPullExtend` 的最低版本。Rhino 8.16 与 Rhino 9 均需要实机验收。

## 安装

解压安装包到固定目录，把 `LocalAssemblyClearance.rhp` 拖入 Rhino。也可在 `_PlugInManager` 中安装该文件。若 Rhino 设置为 .NET Framework，运行 `_SetDotNetRuntime`，切换到 .NET Core 并重启。插件加载后，在命令行运行 `_LocalAssemblyClearance`。

要从源码构建，在仓库根目录使用 .NET 8 SDK：

```powershell
dotnet build .\LocalAssemblyClearance\LocalAssemblyClearance.csproj -c Release
```

插件位于 `LocalAssemblyClearance/bin/Release/net7.0/`。保留同目录下的 `.deps.json` 和 `.runtimeconfig.json`。

## 使用

1. 在着色视图中点击固定参考面的内部，再点击另一个零件要移动的面。按 Rhino 的子对象选择操作可用 `Ctrl+Shift` 指定面。
2. 命令行显示当前有符号间隙。负值表示两配合面在法向顺序上相互侵入。按文档单位输入目标间隙，允许输入 `0`。
3. 预览中橙线表示原面，青线表示新面。命令行显示当前间隙、目标间隙和实际移动量。`ChangeTarget` 可重新输入。`Apply` 提交，`Esc` 退出预览。
4. 用 `_Undo` 撤回这一次替换。若目标与当前间隙之差在文档绝对公差内，命令直接结束。

移动面必须在有效闭合的 Brep 或封闭挤出实体上。参考面可为独立平面或另一个物体上的面。两个修剪后的平行面必须具有投影重叠面积。两个零件都是闭合实体时，所选面需要外法向相对。相邻面须为平面，带相邻圆角的面需要先换用其他加工方式。封闭挤出实体应用后会转成 Brep。

修改时，选定面的支撑平面沿法向移动。相邻面的支撑平面保持原位，邻接边界随移动面重新裁剪。插件检查 B-rep 有效性、闭合性、流形性、固定面的支撑位置和远离移动面的边界。内核无法生成或校验结果时，可以减小偏移再尝试。此版本计算所选配合面的间隙，全模型干涉检查需在 Rhino 中另行进行。

## 验收

### 云端检查

```powershell
dotnet build .\LocalAssemblyClearance\LocalAssemblyClearance.csproj -c Release -warnaserror
dotnet run --project .\LocalAssemblyClearance\tests\Arithmetic\Arithmetic.csproj -c Release
```

Release 构建通过。14 项纯数值用例通过，覆盖间隙增加、减小、负间隙、零间隙、公差内结束及无效输入。

### Windows Rhino 检查

1. 加载插件，运行 `_LocalAssemblyClearanceSelfTest` 并按 Enter。这个命令使用 Rhino 几何内核验证移动槽壁、移动插块、缩小间隙，以及拒绝不平行、投影分离和导致实体塌缩的情况。通过时命令行显示 `PASS`。
2. 新建空的毫米文档，将绝对公差设为 `0.001 mm`。再次运行 `_LocalAssemblyClearanceSelfTest`，选择 `Fixture`，生成 30.00 mm 插块和 30.10 mm 槽。初始左侧贴合于 `X=0`，底面位于 `Z=0`。
3. 以插块右面 `X=30.00` 为参考，点选槽的右内壁 `X=30.10`。输入 `0.30`，预览应报告当前 `0.10 mm`、移动 `0.20 mm`。可先按 Esc 确认模型无编辑，再运行一次并选择 `Apply`。
4. 右内壁应移到 `X=30.30`，左定位面应保持在 `X=0`，槽底应保持在 `Z=0`。在 `_Check` 中确认槽有效，`_What` 中确认其为闭合实体。再运行插件测量同一对面，应得到 `0.30 mm`。按 Esc，执行 `_Undo` 后应恢复到 `0.10 mm`。
5. 在将要使用的 Windows Rhino 版本中检查 `_Box` 建成的封闭挤出物和导入的多重曲面，确认面拾取和映射准确、着色预览可辨认、对象属性随替换保留，以及撤销与重做正常。

几何内核、面选择、预览效果和文档撤销的实机验收待完成。云端构建和数值用例未覆盖这些功能。
