using System;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace RhinoMspd.LocalAssemblyClearance;

public sealed class LocalAssemblyClearanceSelfTestCommand : Command
{
    // The Rhino geometry kernel is required for these checks.
    private const double Tolerance = 0.001;

    public override string EnglishName => "LocalAssemblyClearanceSelfTest";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        using var input = new GetOption();
        input.SetCommandPrompt("Press Enter to test the geometry, or choose Fixture in a blank millimeter document");
        input.AcceptNothing(true);
        int fixture = input.AddOption("Fixture");
        GetResult pick = input.Get();
        if (pick != GetResult.Nothing && (pick != GetResult.Option || input.OptionIndex() != fixture))
            return input.CommandResult();

        try
        {
            using Brep insert = Brep.CreateFromBox(new BoundingBox(
                new Point3d(0, 2, 0), new Point3d(30, 18, 10)));
            using Brep slot = MakeSlot();
            Require(insert.IsValid && insert.IsSolid && slot.IsValid && slot.IsSolid, "Invalid test fixture.");

            if (pick == GetResult.Option)
                return AddFixture(doc, insert, slot);

            VerifySlotWall(insert, slot);
            VerifyInsertWall(insert, slot);
            VerifyRejectedPairs(insert, slot);
            RhinoApp.WriteLine("PASS: slot wall, insert wall, and rejected geometry checks.");
            return Result.Success;
        }
        catch (InvalidOperationException failure)
        {
            RhinoApp.WriteLine($"FAIL: {failure.Message}");
            return Result.Failure;
        }
    }

    private static Brep MakeSlot()
    {
        // Cross section in XZ, with the insert seated at X=0 and Z=0.
        using var outline = new PolylineCurve(new[]
        {
            new Point3d(-5, 0, -5), new Point3d(35.1, 0, -5),
            new Point3d(35.1, 0, 14), new Point3d(30.1, 0, 14),
            new Point3d(30.1, 0, 0), new Point3d(0, 0, 0),
            new Point3d(0, 0, 14), new Point3d(-5, 0, 14),
            new Point3d(-5, 0, -5),
        });
        using Surface surface = Surface.CreateExtrusion(outline, new Vector3d(0, 20, 0));
        using Brep open = surface.ToBrep();
        Brep slot = open.CapPlanarHoles(Tolerance) ?? throw new InvalidOperationException("Could not cap the slot.");
        slot.Faces.SplitKinkyFaces(RhinoMath.DefaultAngleTolerance, true);
        if (slot.SolidOrientation == BrepSolidOrientation.Inward)
            slot.Flip();
        return slot;
    }

    private static Result AddFixture(RhinoDoc doc, Brep insert, Brep slot)
    {
        Require(doc.ModelUnitSystem == UnitSystem.Millimeters, "Open a millimeter template for the fixture.");
        var insertId = doc.Objects.AddBrep(insert, new Rhino.DocObjects.ObjectAttributes { Name = "Insert 30.00 mm" });
        Require(insertId != Guid.Empty, "Could not add the test insert.");
        var slotId = doc.Objects.AddBrep(slot, new Rhino.DocObjects.ObjectAttributes { Name = "Slot 30.10 mm" });
        if (slotId == Guid.Empty)
        {
            doc.Objects.Delete(insertId, true);
            throw new InvalidOperationException("Could not add the test slot.");
        }

        doc.Views.Redraw();
        RhinoApp.WriteLine("Fixture created. Set absolute tolerance to 0.001 mm and run _LocalAssemblyClearance.");
        return Result.Success;
    }

    private static void VerifySlotWall(Brep insert, Brep slot)
    {
        BrepFace insertRight = FindFace(insert, Vector3d.XAxis, 30);
        BrepFace slotRight = FindFace(slot, Vector3d.XAxis, 30.1);
        using Brep edited = GetResultSolid(insertRight, slotRight, 0.30);
        RequireOnPlane(edited, Vector3d.XAxis, 30.30, "Right slot wall");
        RequireOnPlane(edited, Vector3d.ZAxis, 0, "Slot floor");
        RequireOnPlane(edited, Vector3d.XAxis, 0, "Left locating wall");
        RequireOnPlane(edited, Vector3d.XAxis, 35.1, "Outer wall");
        RequireOnPlane(slot, Vector3d.XAxis, 30.10, "Original slot after preview");
        RequireOnPlane(insert, Vector3d.XAxis, 30.00, "Reference insert after preview");
    }

    private static void VerifyInsertWall(Brep insert, Brep slot)
    {
        BrepFace slotRight = FindFace(slot, Vector3d.XAxis, 30.1);
        BrepFace insertRight = FindFace(insert, Vector3d.XAxis, 30);
        using Brep edited = GetResultSolid(slotRight, insertRight, 0.30);
        RequireOnPlane(edited, Vector3d.XAxis, 29.80, "Right insert face");
        RequireOnPlane(edited, Vector3d.ZAxis, 0, "Insert bottom");
        RequireOnPlane(edited, Vector3d.XAxis, 0, "Left locating face");
        RequireOnPlane(insert, Vector3d.XAxis, 30.00, "Original insert after preview");

        using Brep smallerGap = GetResultSolid(slotRight, insertRight, 0.05);
        RequireOnPlane(smallerGap, Vector3d.XAxis, 30.05, "Right insert face for reduced clearance");
    }

    private static void VerifyRejectedPairs(Brep insert, Brep slot)
    {
        BrepFace slotRight = FindFace(slot, Vector3d.XAxis, 30.1);
        BrepFace insertRight = FindFace(insert, Vector3d.XAxis, 30);
        BrepFace insertBottom = FindFace(insert, Vector3d.ZAxis, 0);
        Require(!ClearanceGeometry.TryMeasure(slotRight, insertBottom, Tolerance, out _, out _),
            "Nonparallel faces were accepted.");

        using Brep farInsert = insert.DuplicateBrep();
        farInsert.Transform(Transform.Translation(0, 40, 0));
        Require(!ClearanceGeometry.TryMeasure(slotRight, FindFace(farInsert, Vector3d.XAxis, 30), Tolerance, out _, out _),
            "Faces with disjoint projections were accepted.");

        Require(ClearanceGeometry.TryMeasure(slotRight, insertRight, Tolerance, out var measurement, out string error), error);
        Require(GapAdjustment.TryCreate(measurement.CurrentGap, 100, Tolerance, out var adjustment), "Invalid test gap.");
        bool accepted = ClearanceGeometry.TryPreview(
            slotRight, insertRight, measurement, adjustment, Tolerance, out Brep? invalid, out _, out _);
        using (invalid)
            Require(!accepted, "An offset past the opposite wall was accepted.");
    }

    private static Brep GetResultSolid(BrepFace reference, BrepFace moving, double target)
    {
        Require(ClearanceGeometry.TryMeasure(reference, moving, Tolerance, out var measurement, out string error), error);
        Require(Math.Abs(measurement.CurrentGap - 0.10) <= Tolerance, "Initial gap should be 0.10 mm.");
        Require(GapAdjustment.TryCreate(measurement.CurrentGap, target, Tolerance, out var adjustment), "Invalid test gap.");
        Require(Math.Abs(adjustment.Offset - (target - 0.10)) <= Tolerance, "Unexpected face offset.");
        Require(ClearanceGeometry.TryPreview(
            reference, moving, measurement, adjustment, Tolerance, out Brep? result, out int movedFace, out error), error);
        if (result == null)
            throw new InvalidOperationException("The preview did not return a solid.");

        try
        {
            Require(result.IsValid && result.IsSolid && result.IsManifold, "The result is not a valid closed solid.");
            Require(ClearanceGeometry.TryMeasure(reference, result.Faces[movedFace], Tolerance, out var measured, out error), error);
            Require(Math.Abs(measured.CurrentGap - target) <= Tolerance, "Measured gap differs from the target.");
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private static BrepFace FindFace(Brep solid, Vector3d axis, double distance) =>
        solid.Faces.FirstOrDefault(face => LiesOnPlane(face, axis, distance)) ??
        throw new InvalidOperationException($"No fixture face at {distance:G9} along {axis}.");

    private static void RequireOnPlane(Brep solid, Vector3d axis, double distance, string label) =>
        Require(solid.Faces.Any(face => LiesOnPlane(face, axis, distance)), $"{label} does not lie on its expected plane.");

    private static bool LiesOnPlane(BrepFace face, Vector3d axis, double distance) =>
        face.TryGetPlane(out Plane plane, Tolerance) &&
        Math.Abs(Vector3d.Multiply(axis, plane.Normal)) > 0.999999 &&
        Math.Abs(Vector3d.Multiply(axis, plane.Origin - Point3d.Origin) - distance) <= Tolerance;

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
