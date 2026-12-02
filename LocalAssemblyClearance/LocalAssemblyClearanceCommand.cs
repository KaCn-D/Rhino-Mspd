using System;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace RhinoMspd.LocalAssemblyClearance;

public sealed class LocalAssemblyClearanceCommand : Command
{
    public override string EnglishName => "LocalAssemblyClearance";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        Result result = PickFace("Select the fixed reference face", false, out FacePick? reference);
        if (reference == null)
            return result;

        using (reference)
        {
            result = PickFace("Select the face to move on the other solid", true, out FacePick? moving);
            if (moving == null)
                return result;

            using (moving)
            {
                if (reference.ObjectId == moving.ObjectId)
                    return ReportFailure("Choose faces on two separate objects.");

                double tolerance = doc.ModelAbsoluteTolerance;
                if (!ClearanceGeometry.TryMeasure(reference.Face, moving.Face, tolerance, out var measurement, out string error))
                    return ReportFailure(error);

                RhinoApp.WriteLine($"Current gap: {measurement.CurrentGap:G9} ({doc.ModelUnitSystem}). A negative gap indicates interference.");
                return RunPreview(doc, reference, moving, measurement, tolerance);
            }
        }
    }

    private static Result RunPreview(
        RhinoDoc doc, FacePick reference, FacePick moving, ClearanceGeometry.Measurement measurement, double tolerance)
    {
        while (true)
        {
            using var number = new GetNumber();
            number.SetCommandPrompt($"Target gap ({doc.ModelUnitSystem})");
            number.SetLowerLimit(0.0, false);
            if (number.Get() != GetResult.Number)
                return number.CommandResult();

            if (!GapAdjustment.TryCreate(measurement.CurrentGap, number.Number(), tolerance, out var adjustment))
                return ReportFailure("Enter a finite target gap of zero or greater.");

            RhinoApp.WriteLine(
                $"Current gap: {adjustment.CurrentGap:G9}; target: {adjustment.TargetGap:G9}; " +
                $"face offset: {measurement.Travel(adjustment).Length:G9} ({doc.ModelUnitSystem}).");

            if (adjustment.IsNoOp)
            {
                RhinoApp.WriteLine("The target is within the document tolerance. The model was left unchanged.");
                return Result.Nothing;
            }

            if (!ClearanceGeometry.TryPreview(
                    reference.Face, moving.Face, measurement, adjustment, tolerance,
                    out Brep? candidate, out int faceIndex, out string error) || candidate == null)
            {
                RhinoApp.WriteLine(error);
                // Allow another target without asking the user to pick both faces again.
                continue;
            }

            using (candidate)
            using (Brep originalFace = moving.Face.DuplicateFace(false))
            using (Brep proposedFace = candidate.Faces[faceIndex].DuplicateFace(false))
            {
                using var confirmation = new GetOption();
                confirmation.SetCommandPrompt("Preview: orange = original face, cyan = proposed face");
                int apply = confirmation.AddOption("Apply");
                int change = confirmation.AddOption("ChangeTarget");
                using var material = new DisplayMaterial(ProposedColor, 0.82);
                var conduit = new ClearancePreview(candidate, originalFace, proposedFace, material);
                try
                {
                    conduit.Enabled = true;
                    doc.Views.Redraw();
                    if (confirmation.Get() != GetResult.Option)
                        return confirmation.CommandResult();
                    if (confirmation.OptionIndex() == change)
                        continue;
                    if (confirmation.OptionIndex() != apply)
                        return Result.Cancel;

                    if (!reference.IsCurrent(doc) || !moving.IsCurrent(doc))
                        return ReportFailure("A selected object changed. Run the command again to rebuild the preview.");

                    // A normal Rhino command records this single replacement for _Undo.
                    if (!doc.Objects.Replace(moving.ObjectId, candidate))
                        return ReportFailure("Rhino could not replace the moving solid.");

                    RhinoApp.WriteLine($"Applied local clearance: {adjustment.TargetGap:G9} ({doc.ModelUnitSystem}).");
                    return Result.Success;
                }
                finally
                {
                    conduit.Enabled = false;
                    doc.Views.Redraw();
                }
            }
        }
    }

    private static Result PickFace(string prompt, bool moving, out FacePick? pick)
    {
        pick = null;
        using var input = new GetObject
        {
            GeometryFilter = ObjectType.Surface,
            SubObjectSelect = true,
            ProxyBrepFromSubD = false,
            DeselectAllBeforePostSelect = false,
            ReferenceObjectSelect = !moving,
        };
        input.SetCommandPrompt(prompt);
        input.EnablePreSelect(false, true);
        input.EnableHighlight(false);
        if (input.Get() != GetResult.Object)
            return input.CommandResult();

        using ObjRef selected = input.Object(0);
        RhinoObject? obj = selected.Object();
        if (obj == null)
            return ReportFailure("Rhino could not resolve the selected object.");

        ComponentIndex index = selected.GeometryComponentIndex;
        Brep? brep;
        if (obj.Geometry is Extrusion extrusion)
        {
            // Keep the extrusion-to-Brep face mapping, including cap selections.
            if (index.ComponentIndexType != ComponentIndexType.BrepFace)
                index = extrusion.GetBrepFormComponentIndex(index);
            brep = extrusion.ToBrep(false);
        }
        else
        {
            brep = obj.Geometry is Brep source ? source.DuplicateBrep() : (obj.Geometry as Surface)?.ToBrep();
        }

        if (brep == null)
            return ReportFailure("Select a Brep or extrusion face.");

        int faceIndex = index.ComponentIndexType == ComponentIndexType.BrepFace ? index.Index : -1;
        if (faceIndex < 0 && brep.Faces.Count == 1)
            faceIndex = 0;

        if (faceIndex < 0 || faceIndex >= brep.Faces.Count)
        {
            brep.Dispose();
            return ReportFailure("Pick the face itself. In a shaded view, click inside the face away from its edges.");
        }

        pick = new FacePick(obj.Id, obj.RuntimeSerialNumber, brep, faceIndex);
        return Result.Success;
    }

    private static Result ReportFailure(string error)
    {
        RhinoApp.WriteLine(error);
        return Result.Failure;
    }

    private sealed class FacePick : IDisposable
    {
        private readonly uint _serialNumber;
        private readonly Brep _brep;
        private readonly int _faceIndex;
        public Guid ObjectId { get; }
        public BrepFace Face => _brep.Faces[_faceIndex];

        public FacePick(Guid id, uint serialNumber, Brep brep, int faceIndex)
        {
            ObjectId = id;
            _serialNumber = serialNumber;
            _brep = brep;
            _faceIndex = faceIndex;
        }

        public bool IsCurrent(RhinoDoc doc) => doc.Objects.FindId(ObjectId)?.RuntimeSerialNumber == _serialNumber;

        public void Dispose() => _brep.Dispose();
    }

    private static readonly Color ProposedColor = Color.FromArgb(40, 210, 232);

    private sealed class ClearancePreview : DisplayConduit
    {
        private static readonly Color OriginalColor = Color.FromArgb(255, 157, 58);
        private readonly Brep _result;
        private readonly Brep _originalFace;
        private readonly Brep _proposedFace;
        private readonly BoundingBox _bounds;
        private readonly DisplayMaterial _material;

        public ClearancePreview(Brep result, Brep originalFace, Brep proposedFace, DisplayMaterial material)
        {
            _result = result;
            _originalFace = originalFace;
            _proposedFace = proposedFace;
            _material = material;
            _bounds = result.GetBoundingBox(true);
        }

        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e) =>
            e.IncludeBoundingBox(_bounds);

        protected override void PostDrawObjects(DrawEventArgs e) =>
            e.Display.DrawBrepShaded(_result, _material);

        protected override void DrawForeground(DrawEventArgs e)
        {
            e.Display.DrawBrepWires(_originalFace, OriginalColor, 3);
            e.Display.DrawBrepWires(_proposedFace, ProposedColor, 2);
        }
    }
}
