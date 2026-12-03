# Rhino 双轨约束均分曲线

版本 0.1.0。C# RhinoCommon 插件，目标为 Windows Rhino 8.16 及以上版本或 Rhino 9 的 .NET Core 模式。对应两条主曲线和两条端部边界曲线的建模场景，可生成轮廓过渡或放样用的中间截线。

## 安装与使用

1. 将安装包解压到固定目录，把 `RailTweenCurves.rhp` 拖入 Rhino。保留同目录的 `.deps.json` 和 `.runtimeconfig.json`。也可在 `_PlugInManager` 里安装。使用 .NET Framework 的 Rhino 可通过 `_SetDotNetRuntime` 切换到 .NET Core，重启后加载。
2. 运行 `_RailTweenCurves`。依次选两条主曲线和两条端部轨道。轨道顺序、主曲线及轨道的绘制方向可不同。四个角点应在文档绝对公差内对应。
3. 输入生成曲线数，范围 1–100，默认 1。青色线为预览。`ChangeCount` 改数量，`Apply` 将曲线写入当前图层，`Esc` 取消。一次 `_Undo` 可撤销这一批生成的曲线。

## 均分与 NURBS 结构

- 生成 (N) 条时，每条轨道从第一条主曲线向第二条按弧长取 `i / (N+1)` 的点。两条轨道长度不同时，各自等分。每条输出的首末端分别经过同一序号的轨道分点。
- 中间形状从两条主曲线的对应控制点插值而来。再按控制点的 Greville 参数分布两端的位移，平顺地引入轨道约束。直线轨道的结果等于兼容主曲线在对应参数上的插值。弯曲轨道时，曲线内部形状由端点校正后的控制点决定。算法未求解曲面的等距线、切向连续性或自交。
- 两条主曲线需为开放、端节点夹持的 NURBS，且方向匹配后具有相同次数、控制点数和归一化节点向量。有理曲线还需采用彼此成比例的正权重。结果继承第一条主曲线的节点和权重。若主曲线结构不匹配，可先用 `_Rebuild` 对副本设置相同次数和点数，再检查端点是否仍与轨道相接。

Rhino 命令用 Degree 表示多项式次数。严格术语中 Order 比 Degree 大 1。样件采用 Degree 3、Order 4、4 个控制点。两个值均从第一条主曲线继承。

## 构建与验证

在仓库根目录用 .NET 8 SDK 执行：

```powershell
dotnet build .\RailTweenCurves\RailTweenCurves.csproj -c Release -warnaserror
dotnet run --project .\RailTweenCurves\tests\Geometry\Geometry.csproj -c Release -- ./RailTweenCurves-demo.3dm
```

插件在 `RailTweenCurves/bin/Release/net7.0/`。第二条命令使用 Rhino3dm/OpenNURBS 运行与插件共享的几何源文件，并可生成可在 Rhino 打开的四曲线样件。测试覆盖直线轨道逐点均分、弧形轨道的三条中间线、反向与换序、非均匀节点和有理权重、容差、错误输入、约束求解失败以及退化结果。测试的直线和圆弧样件使用解析弧长分点，实际 Rhino 命令通过 RhinoCommon 求任意轨道的弧长参数。

Windows Rhino 验收步骤：

1. 打开 `RailTweenCurves-demo.3dm`，用 Top 视口。中间两条为主曲线，两侧向外弯的是轨道。输入 `3`，查看三条青色预览。按 Esc，文档应仍只有四条输入曲线。
2. 再次运行，可把两侧轨道的选择顺序互换。输入 `3`，选择 `Apply`。输出两端落在两侧轨道的 25%、50%、75% 弧长处。中间一条起点约为 `(-10,15,0)`，终点约为 `(48,15,0)`。
3. 用 `_What` 核查输出为 Degree 3、4 个控制点的新曲线。输入曲线仍在，执行一次 `_Undo` 后重新只剩四条输入曲线。

Windows Rhino 下的加载、原生选取和弧长求值、视口预览及撤销尚待实机验证。
