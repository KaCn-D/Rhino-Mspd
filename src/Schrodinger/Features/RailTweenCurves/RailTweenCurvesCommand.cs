using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace RhinoMspd.RailTweenCurves;

public sealed class RailTweenCurvesCommand : Command
{
    public override string EnglishName => "RailTweenCurves";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        string[] prompts =
        {
            "Select the first profile curve",
            "Select the second profile curve",
            "Select the first endpoint rail",
            "Select the second endpoint rail"
        };
        var curves = new List<Curve>(prompts.Length);
        var selection = new Dictionary<Guid, uint>();
        try
        {
            foreach (string prompt in prompts)
            {
                var result = PickCurve(prompt, selection, out Curve? curve);
                if (curve == null)
                    return result;
                curves.Add(curve);
            }

            using NurbsCurve? first = curves[0].ToNurbsCurve();
            using NurbsCurve? second = curves[1].ToNurbsCurve();
            if (first == null || second == null)
                return Fail("Could not read both profiles as NURBS curves.");

            double tolerance = doc.ModelAbsoluteTolerance;
            if (!TweenGeometry.TryMatchRails(first, second, curves[2], curves[3], tolerance, out var match, out string error))
                return Fail(error);

            return PreviewAndApply(doc, first, second, match, selection, tolerance);
        }
        finally
        {
            foreach (Curve curve in curves)
                curve.Dispose();
        }
    }

    private static Result PickCurve(string prompt, Dictionary<Guid, uint> selection, out Curve? curve)
    {
        curve = null;
        using var input = new GetObject
        {
            GeometryFilter = ObjectType.Curve,
            SubObjectSelect = false,
            DeselectAllBeforePostSelect = false
        };
        input.SetCommandPrompt(prompt);
        input.EnablePreSelect(false, true);
        input.EnableHighlight(false);
        input.SetCustomGeometryFilter((obj, _, _) => obj != null && !selection.ContainsKey(obj.Id));
        if (input.Get() != GetResult.Object)
            return input.CommandResult();

        using ObjRef picked = input.Object(0);
        RhinoObject? obj = picked.Object();
        Curve? source = picked.Curve();
        if (obj == null || source == null)
            return Fail("Could not read the selected curve.");

        curve = source.DuplicateCurve();
        if (curve == null)
            return Fail("Could not copy the selected curve.");

        selection.Add(obj.Id, obj.RuntimeSerialNumber);
        return Result.Success;
    }

    private static Result PreviewAndApply(
        RhinoDoc doc, NurbsCurve first, NurbsCurve second, TweenGeometry.RailMatch match,
        Dictionary<Guid, uint> selection, double tolerance)
    {
        int count = 1;
        while (true)
        {
            using var number = new GetInteger();
            number.SetCommandPrompt("Number of tween curves");
            number.SetLowerLimit(1, false);
            number.SetUpperLimit(TweenGeometry.MaxTweenCount, false);
            number.SetDefaultInteger(count);
            if (number.Get() != GetResult.Number)
                return number.CommandResult();

            count = number.Number();
            if (!TweenGeometry.TryCreate(first, second, match, count, tolerance, SampleAtArcLength, out var result, out string error))
                return Fail(error);

            var preview = new TweenPreview(result);
            try
            {
                using var confirmation = new GetOption();
                confirmation.SetCommandPrompt(
                    $"Preview: {count} curve(s), degree {first.Degree}, {first.Points.Count} control points each");
                int apply = confirmation.AddOption("Apply");
                int change = confirmation.AddOption("ChangeCount");
                preview.Enabled = true;
                doc.Views.Redraw();

                if (confirmation.Get() != GetResult.Option)
                    return confirmation.CommandResult();
                if (confirmation.OptionIndex() == change)
                    continue;
                if (confirmation.OptionIndex() != apply)
                    return Result.Cancel;

                foreach (KeyValuePair<Guid, uint> input in selection)
                {
                    if (doc.Objects.FindId(input.Key)?.RuntimeSerialNumber != input.Value)
                        return Fail("An input curve changed. Run the command again.");
                }

                return AddCurves(doc, result);
            }
            finally
            {
                preview.Enabled = false;
                foreach (Curve curve in result)
                    curve.Dispose();
                doc.Views.Redraw();
            }
        }
    }

    private static Point3d SampleAtArcLength(Curve rail, double fraction) =>
        rail.NormalizedLengthParameter(fraction, out double parameter) ? rail.PointAt(parameter) : Point3d.Unset;

    private static Result AddCurves(RhinoDoc doc, NurbsCurve[] curves)
    {
        var added = new List<Guid>(curves.Length);
        bool complete = false;
        using ObjectAttributes attributes = doc.CreateDefaultAttributes();
        try
        {
            foreach (NurbsCurve curve in curves)
            {
                Guid id = doc.Objects.AddCurve(curve, attributes);
                if (id == Guid.Empty)
                    return Fail("Rhino could not add every generated curve.");
                added.Add(id);
            }

            complete = true;
            RhinoApp.WriteLine($"Created {curves.Length} rail-constrained curve(s) on the current layer.");
            return Result.Success;
        }
        finally
        {
            if (!complete)
            {
                foreach (Guid id in added)
                {
                    if (!doc.Objects.Delete(id, true))
                        RhinoApp.WriteLine($"Could not remove partially added curve {id}. Use Undo.");
                }
            }
        }
    }

    private static Result Fail(string message)
    {
        RhinoApp.WriteLine(message);
        return Result.Failure;
    }

    private sealed class TweenPreview : DisplayConduit
    {
        private static readonly Color PreviewColor = Color.FromArgb(42, 205, 222);
        private readonly NurbsCurve[] _curves;
        private readonly BoundingBox _bounds;

        public TweenPreview(NurbsCurve[] curves)
        {
            _curves = curves;
            var bounds = BoundingBox.Empty;
            foreach (NurbsCurve curve in curves)
                bounds.Union(curve.GetBoundingBox(true));
            _bounds = bounds;
        }

        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e) =>
            e.IncludeBoundingBox(_bounds);

        protected override void PostDrawObjects(DrawEventArgs e)
        {
            foreach (NurbsCurve curve in _curves)
                e.Display.DrawCurve(curve, PreviewColor, 3);
        }
    }
}
