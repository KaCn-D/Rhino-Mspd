using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.Geometry;

namespace RhinoMspd.LocalAssemblyClearance;

internal static class ClearanceGeometry
{
    // A distance tolerance does not by itself establish parallelism.
    private const double ParallelSine = 1e-8;

    public static bool TryMeasure(
        BrepFace reference, BrepFace moving, double tolerance, out Measurement measurement, out string error)
    {
        measurement = default;
        error = "";
        if (!reference.Brep.IsValid || !IsClosedSolid(moving.Brep))
        {
            error = "Select a valid reference face and a face on a valid closed solid to move.";
            return false;
        }

        if (!TryGetOrientedPlane(reference, tolerance, out Plane fixedPlane) ||
            !TryGetOrientedPlane(moving, tolerance, out Plane movingPlane) ||
            Vector3d.CrossProduct(fixedPlane.Normal, movingPlane.Normal).Length > ParallelSine ||
            !IsParallelOverExtent(fixedPlane, movingPlane, moving, tolerance))
        {
            error = "Both mating faces must be planar and parallel.";
            return false;
        }

        // Travel is positive when the moving solid retreats from the reference face.
        Vector3d inward = -movingPlane.Normal;
        double alignment = Vector3d.Multiply(fixedPlane.Normal, inward);
        if (reference.Brep.IsSolid && alignment < 0)
        {
            error = "The outward normals of the two solid faces must point toward each other.";
            return false;
        }

        Vector3d away = alignment < 0 ? -fixedPlane.Normal : fixedPlane.Normal;
        double gap = Vector3d.Multiply(movingPlane.Origin - fixedPlane.Origin, away);
        if (!HasFaceOverlap(reference, moving, fixedPlane, tolerance))
        {
            error = "The trimmed mating faces must overlap in projection.";
            return false;
        }

        measurement = new Measurement(gap, inward, Math.Abs(alignment), fixedPlane, movingPlane);
        return true;
    }

    public static bool TryPreview(
        BrepFace reference, BrepFace moving, Measurement measurement, GapAdjustment adjustment,
        double tolerance, out Brep? preview, out int resultFaceIndex, out string error)
    {
        preview = null;
        resultFaceIndex = -1;
        error = "";
        Brep source = moving.Brep;
        int[] adjacent = moving.AdjacentFaces();
        if (adjacent.Any(index => !source.Faces[index].IsPlanar(tolerance)))
        {
            error = "The moving face must have planar neighboring faces. Choose a face without an adjacent fillet.";
            return false;
        }

        Vector3d travel = measurement.Travel(adjustment);
        Plane expectedPlane = measurement.MovingPlane;
        expectedPlane.Origin += travel;

        // PushPullExtend works on a detached copy. Only the command's Apply step edits the document.
        using Brep working = source.DuplicateBrep();
        Brep? candidate = working.PushPullExtend(moving.FaceIndex, Transform.Translation(travel), tolerance);
        if (candidate == null)
        {
            error = "Rhino could not extend and trim the neighboring faces for this offset.";
            return false;
        }

        bool handedOff = false;
        try
        {
            if (!IsClosedSolid(candidate) || candidate.SolidOrientation != source.SolidOrientation ||
                candidate.Faces.Count != source.Faces.Count || !VolumeChangesAsExpected(source, candidate, adjustment))
            {
                error = "The offset does not produce a valid closed solid with the original face layout.";
                return false;
            }

            foreach (BrepFace face in candidate.Faces)
            {
                if (!StaysOnPlane(face, expectedPlane, tolerance) ||
                    !HasFaceOverlap(reference, face, measurement.ReferencePlane, tolerance) ||
                    !KeepsFixedFaces(source, moving.FaceIndex, adjacent, candidate, face, tolerance))
                    continue;

                if (resultFaceIndex >= 0)
                {
                    error = "More than one result face matches the requested move.";
                    return false;
                }

                resultFaceIndex = face.FaceIndex;
            }

            if (resultFaceIndex < 0)
            {
                error = "The target gap, projected overlap, or fixed face positions could not be verified.";
                return false;
            }

            preview = candidate;
            handedOff = true;
            return true;
        }
        finally
        {
            if (!handedOff)
                candidate.Dispose();
        }
    }

    private static bool IsClosedSolid(Brep brep) =>
        brep.IsValid && brep.IsSolid && brep.IsManifold &&
        (brep.SolidOrientation == BrepSolidOrientation.Outward || brep.SolidOrientation == BrepSolidOrientation.Inward);

    private static bool TryGetOrientedPlane(BrepFace face, double tolerance, out Plane plane)
    {
        if (!face.TryGetPlane(out plane, tolerance))
            return false;

        // The underlying surface's positive normal may point into the Brep solid.
        Surface surface = face.UnderlyingSurface();
        Vector3d normal = surface.NormalAt(surface.Domain(0).Mid, surface.Domain(1).Mid);
        if (!normal.Unitize())
            return false;

        if (face.OrientationIsReversed)
            normal = -normal;
        if (face.Brep.SolidOrientation == BrepSolidOrientation.Inward)
            normal = -normal;
        if (Vector3d.Multiply(plane.Normal, normal) < 0)
            plane.Flip();

        return plane.IsValid;
    }

    private static bool IsParallelOverExtent(Plane plane, Plane facePlane, BrepFace face, double tolerance)
    {
        double sine = Vector3d.CrossProduct(plane.Normal, facePlane.Normal).Length;
        if (sine == 0)
            return true;

        using Brep trim = face.DuplicateFace(false);
        BoundingBox bounds = trim.GetBoundingBox(true);
        if (!bounds.IsValid)
            return false;

        // The bounding box gives a conservative upper bound on drift over the trimmed face.
        double extent = bounds.GetCorners().Max(point => point.DistanceTo(facePlane.Origin));
        return extent * sine <= tolerance;
    }

    private static bool StaysOnPlane(BrepFace face, Plane expected, double tolerance)
    {
        if (!TryGetOrientedPlane(face, tolerance, out Plane actual) ||
            Vector3d.Multiply(expected.Normal, actual.Normal) <= 0 ||
            Vector3d.CrossProduct(expected.Normal, actual.Normal).Length > ParallelSine)
            return false;

        double positionError = Math.Abs(expected.DistanceTo(actual.Origin));
        return positionError <= tolerance &&
            IsParallelOverExtent(expected, actual, face, tolerance - positionError);
    }

    private static bool HasFaceOverlap(BrepFace reference, BrepFace moving, Plane plane, double tolerance)
    {
        Brep[]? fixedRegions = ProjectTrim(reference, plane, tolerance);
        Brep[]? movingRegions = null;
        try
        {
            movingRegions = ProjectTrim(moving, plane, tolerance);
            if (fixedRegions?.Length != 1 || movingRegions?.Length != 1)
                return false;

            Brep fixedRegion = fixedRegions[0];
            Brep movingRegion = movingRegions[0];
            // Coincident boundaries are common with mating faces. A verified interior point
            // also establishes positive-area overlap when the planar Boolean is ambiguous.
            if (CentroidInsideBoth(fixedRegion, movingRegion, tolerance) ||
                CentroidInsideBoth(movingRegion, fixedRegion, tolerance))
                return true;

            Brep[]? overlap = Brep.CreatePlanarIntersection(fixedRegion, movingRegion, plane, tolerance);
            if (overlap == null)
                return false;

            try
            {
                foreach (Brep region in overlap)
                {
                    using AreaMassProperties? properties = AreaMassProperties.Compute(region);
                    if (properties != null && properties.Area > tolerance * tolerance)
                        return true;
                }
                return false;
            }
            finally
            {
                foreach (Brep region in overlap)
                    region.Dispose();
            }
        }
        finally
        {
            DisposeRegions(fixedRegions);
            DisposeRegions(movingRegions);
        }
    }

    private static Brep[]? ProjectTrim(BrepFace face, Plane plane, double tolerance)
    {
        var projected = new List<Curve>(face.Loops.Count);
        try
        {
            foreach (BrepLoop loop in face.Loops)
            {
                using Curve outline = loop.To3dCurve();
                Curve? curve = Curve.ProjectToPlane(outline, plane);
                if (curve == null)
                    return null;
                projected.Add(curve);
            }

            return Brep.CreatePlanarBreps(projected, tolerance);
        }
        finally
        {
            foreach (Curve curve in projected)
                curve.Dispose();
        }
    }

    private static bool CentroidInsideBoth(Brep first, Brep second, double tolerance)
    {
        using AreaMassProperties? properties = AreaMassProperties.Compute(first);
        return properties != null && properties.Area > tolerance * tolerance &&
            ContainsInterior(first.Faces[0], properties.Centroid, tolerance) &&
            ContainsInterior(second.Faces[0], properties.Centroid, tolerance);
    }

    private static bool ContainsInterior(BrepFace face, Point3d point, double tolerance) =>
        face.ClosestPoint(point, out double u, out double v) &&
        face.IsPointOnFace(u, v, tolerance) == PointFaceRelation.Interior;

    private static void DisposeRegions(Brep[]? regions)
    {
        if (regions == null)
            return;
        foreach (Brep region in regions)
            region.Dispose();
    }

    private static bool VolumeChangesAsExpected(Brep source, Brep result, GapAdjustment adjustment)
    {
        using VolumeMassProperties? before = VolumeMassProperties.Compute(source);
        using VolumeMassProperties? after = VolumeMassProperties.Compute(result);
        return before != null && after != null && Math.Abs(after.Volume) > 0 &&
            (Math.Abs(after.Volume) - Math.Abs(before.Volume)) * adjustment.Offset < 0;
    }

    private static bool KeepsFixedFaces(
        Brep source, int movingIndex, int[] adjacent, Brep result, BrepFace resultFace, double tolerance)
    {
        var oldNeighbors = new HashSet<int>(adjacent);
        var newNeighbors = new HashSet<int>(resultFace.AdjacentFaces());
        if (oldNeighbors.Count != newNeighbors.Count)
            return false;

        var used = new HashSet<int> { resultFace.FaceIndex };
        foreach (BrepFace fixedFace in source.Faces)
        {
            if (fixedFace.FaceIndex == movingIndex)
                continue;

            bool canRetrim = oldNeighbors.Contains(fixedFace.FaceIndex);
            bool planar = TryGetOrientedPlane(fixedFace, tolerance, out Plane support);
            int match = -1;
            foreach (BrepFace other in result.Faces)
            {
                if (used.Contains(other.FaceIndex) || newNeighbors.Contains(other.FaceIndex) != canRetrim)
                    continue;

                bool sameSupport = planar
                    ? StaysOnPlane(other, support, tolerance)
                    : GeometryBase.GeometryEquals(fixedFace.UnderlyingSurface(), other.UnderlyingSurface());

                if (sameSupport && (canRetrim || HasSameBoundary(fixedFace, other, tolerance)))
                {
                    match = other.FaceIndex;
                    break;
                }
            }

            if (match < 0)
                return false;
            used.Add(match);
        }

        return true;
    }

    private static bool HasSameBoundary(BrepFace first, BrepFace second, double tolerance)
    {
        int[] edges = first.AdjacentEdges();
        var unmatched = new List<int>(second.AdjacentEdges());
        if (edges.Length != unmatched.Count)
            return false;

        foreach (int index in edges)
        {
            BrepEdge edge = first.Brep.Edges[index];
            int match = unmatched.FindIndex(otherIndex => SameEdge(edge, second.Brep.Edges[otherIndex], tolerance));
            if (match < 0)
                return false;
            unmatched.RemoveAt(match);
        }

        return true;
    }

    private static bool SameEdge(BrepEdge first, BrepEdge second, double tolerance)
    {
        bool direct = first.PointAtStart.DistanceTo(second.PointAtStart) <= tolerance &&
            first.PointAtEnd.DistanceTo(second.PointAtEnd) <= tolerance;
        bool reverse = first.PointAtStart.DistanceTo(second.PointAtEnd) <= tolerance &&
            first.PointAtEnd.DistanceTo(second.PointAtStart) <= tolerance;
        if (!direct && !reverse)
            return false;
        if (first.IsLinear(tolerance) && second.IsLinear(tolerance))
            return true;

        return GeometryBase.GeometryEquals(first, second) ||
            (Curve.GetDistancesBetweenCurves(first, second, tolerance, out double deviation,
                out _, out _, out _, out _, out _) && deviation <= tolerance);
    }

    internal readonly record struct Measurement(
        double CurrentGap, Vector3d Inward, double Alignment, Plane ReferencePlane, Plane MovingPlane)
    {
        public Vector3d Travel(GapAdjustment adjustment) => Inward * (adjustment.Offset / Alignment);
    }
}
