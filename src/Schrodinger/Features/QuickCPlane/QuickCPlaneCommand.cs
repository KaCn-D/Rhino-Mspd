using System;
using Rhino;
using Rhino.ApplicationSettings;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using RestoreResult = RhinoMspd.QuickCPlane.NamedPlaneSelection.RestoreResult;

namespace RhinoMspd.QuickCPlane;

public sealed class QuickCPlaneCommand : Command
{
    private const string UniversalMessage = "当前启用了 Universal 构造平面模式。请在建模辅助设置中切换为 Standard 后重试。";

    public override string EnglishName => "QuickCPlane";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        RhinoViewport? viewport = doc.Views.ActiveView?.ActiveViewport;
        if (viewport == null)
            return Report("当前没有可用视口。", Result.Failure);

        Guid targetId = viewport.Id;
        if (ModelAidSettings.UniversalConstructionPlaneMode)
            return Report(UniversalMessage, Result.Failure);

        NamedPlane[] planes = NamedPlaneSelection.Read(doc.NamedConstructionPlanes);
        if (planes.Length == 0)
            return Report("文档没有可恢复的命名构造平面。可先用 _NamedCPlane 保存。", Result.Nothing);

        string? selected;
        if (mode == RunMode.Scripted)
        {
            using var input = new GetString();
            input.SetCommandPrompt("输入构造平面名称");
            input.AcceptNothing(true);
            GetResult result = input.Get();
            if (result == GetResult.Nothing || result == GetResult.Cancel)
                return Result.Cancel;
            if (result != GetResult.String)
                return input.CommandResult();

            string name = input.StringResult();
            selected = NamedPlaneSelection.ResolveName(planes, name);
            if (selected == null && name.Length >= 2 && name[0] == '"' && name[name.Length - 1] == '"')
                selected = NamedPlaneSelection.ResolveName(planes, name.Substring(1, name.Length - 2));
            if (selected == null)
                return Report("找不到唯一匹配的构造平面，请使用保存时的完整名称。", Result.Failure);
        }
        else
        {
            using var picker = new PlanePicker(viewport.Name, planes);
            picker.UseRhinoStyle();
            selected = picker.ShowModal(RhinoEtoApp.MainWindowForDocument(doc));
        }

        if (selected == null)
            return Result.Cancel;

        if (doc.Views.ActiveView is not { ActiveViewport: { } active } view)
            return Report("当前没有可用视口。", Result.Failure);

        RestoreResult restored = NamedPlaneSelection.TryRestore(
            selected, doc.NamedConstructionPlanes, targetId, active.Id,
            ModelAidSettings.UniversalConstructionPlaneMode, plane =>
            {
                // Preserve the active viewport's grid and snap settings.
                var current = active.GetConstructionPlane();
                current.Plane = plane;
                active.SetConstructionPlane(current);
            });

        switch (restored)
        {
            case RestoreResult.Applied:
                view.Redraw();
                return Report($"已在「{active.Name}」恢复构造平面「{selected}」。", Result.Success);
            case RestoreResult.UniversalMode:
                return Report(UniversalMessage, Result.Failure);
            case RestoreResult.ViewportChanged:
                return Report("活动视口已改变，请重新运行快切命令。", Result.Failure);
            case RestoreResult.MissingPlane:
                return Report("选中的构造平面已被删除、重命名或无法恢复。", Result.Failure);
            default:
                return Result.Cancel;
        }
    }

    private static Result Report(string message, Result result)
    {
        RhinoApp.WriteLine(message);
        return result;
    }
}
