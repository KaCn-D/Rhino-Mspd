using System;
using Rhino.Geometry;

namespace RhinoMspd.RailTweenCurves;

internal static class TweenGeometry
{
    public const int MaxTweenCount = 100;
    private const double BasisTolerance = 1e-12;

    // The sampler receives the rail in its stored direction and an arc-length fraction.
    internal delegate Point3d SampleRail(Curve rail, double fraction);

    internal static bool TryMatchRails(
        Curve firstProfile, Curve secondProfile, Curve firstRail, Curve secondRail,
        double tolerance, out RailMatch match, out string error)
    {
        match = default;
        error = "";

        if (!Numeric.IsFinite(tolerance) || tolerance <= 0)
        {
            error = "The document absolute tolerance must be positive.";
            return false;
        }

        if (!ValidOpen(firstProfile, tolerance) || !ValidOpen(secondProfile, tolerance) ||
            !ValidOpen(firstRail, tolerance) || !ValidOpen(secondRail, tolerance))
        {
            error = "Select four valid, open curves with distinct endpoints.";
            return false;
        }

        Curve[] rails = { firstRail, secondRail };
        int matches = 0;
        for (int startIndex = 0; startIndex < rails.Length; startIndex++)
        {
            for (int reversedProfile = 0; reversedProfile <= 1; reversedProfile++)
            {
                bool reverseSecond = reversedProfile == 1;
                Point3d secondStart = reverseSecond ? secondProfile.PointAtEnd : secondProfile.PointAtStart;
                Point3d secondEnd = reverseSecond ? secondProfile.PointAtStart : secondProfile.PointAtEnd;
                Curve start = rails[startIndex];
                Curve end = rails[1 - startIndex];
                if (TryOrientRail(start, firstProfile.PointAtStart, secondStart, tolerance, out bool reverseStart) &&
                    TryOrientRail(end, firstProfile.PointAtEnd, secondEnd, tolerance, out bool reverseEnd))
                {
                    match = new RailMatch(reverseSecond, start, reverseStart, end, reverseEnd);
                    matches++;
                }
            }
        }

        if (matches == 1)
            return true;

        error = matches == 0
            ? "Each rail must connect one endpoint of each profile within document tolerance."
            : "The rail endpoints match more than one corner arrangement. Check endpoints and tolerance.";
        return false;
    }

    internal static bool TryCreate(
        NurbsCurve first, NurbsCurve second, RailMatch match, int count, double tolerance,
        SampleRail sample, out NurbsCurve[] curves, out string error)
    {
        curves = Array.Empty<NurbsCurve>();
        error = "";
        if (count < 1 || count > MaxTweenCount)
        {
            error = $"Choose between 1 and {MaxTweenCount} curves.";
            return false;
        }

        using var aligned = new NurbsCurve(second);
        if (match.ReverseSecond && !aligned.Reverse())
        {
            error = "Could not align the second profile direction.";
            return false;
        }

        if (!HasMatchingBasis(first, aligned, out error))
            return false;

        int pointCount = first.Points.Count;
        var before = new Point3d[pointCount];
        var after = new Point3d[pointCount];
        var blend = new double[pointCount];
        var weights = new double[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            if (!first.Points.GetPoint(i, out before[i]) || !aligned.Points.GetPoint(i, out after[i]))
            {
                error = "Could not read a profile control point.";
                return false;
            }

            weights[i] = first.Points.GetWeight(i);
            // With clamped knots the first and last control points interpolate the endpoints.
            blend[i] = first.Domain.NormalizedParameterAt(first.GrevilleParameter(i));
        }

        var created = new NurbsCurve[count];
        int completed = 0;
        try
        {
            for (int i = 0; i < count; i++)
            {
                double fraction = (i + 1.0) / (count + 1.0);
                Point3d start = sample(match.StartRail, match.ReverseStart ? 1 - fraction : fraction);
                Point3d end = sample(match.EndRail, match.ReverseEnd ? 1 - fraction : fraction);
                if (!start.IsValid || !end.IsValid)
                {
                    error = "Could not find a point at the requested rail arc length.";
                    return false;
                }

                Vector3d startShift = start - Lerp(before[0], after[0], fraction);
                Vector3d endShift = end - Lerp(before[pointCount - 1], after[pointCount - 1], fraction);
                var curve = new NurbsCurve(first);
                created[completed++] = curve;
                for (int j = 0; j < pointCount; j++)
                {
                    Point3d point = j switch
                    {
                        0 => start,
                        _ when j == pointCount - 1 => end,
                        _ => Lerp(before[j], after[j], fraction) +
                             startShift * (1 - blend[j]) + endShift * blend[j]
                    };
                    if (!point.IsValid || !curve.Points.SetPoint(j, point, weights[j]))
                    {
                        error = "Could not write a valid control point to the result.";
                        return false;
                    }
                }

                if (!ValidOpen(curve, tolerance) || !Near(curve.PointAtStart, start, tolerance) ||
                    !Near(curve.PointAtEnd, end, tolerance))
                {
                    error = "The result is degenerate or fails an endpoint constraint.";
                    return false;
                }
            }

            curves = created;
            return true;
        }
        finally
        {
            if (curves.Length == 0)
            {
                for (int i = 0; i < completed; i++)
                    created[i].Dispose();
            }
        }
    }

    private static bool HasMatchingBasis(NurbsCurve first, NurbsCurve second, out string error)
    {
        error = "";
        if (first.Degree != second.Degree || first.Points.Count != second.Points.Count)
        {
            error = "The two profiles must have the same NURBS degree and control-point count.";
            return false;
        }

        if (!first.Knots.IsClampedStart || !first.Knots.IsClampedEnd ||
            !second.Knots.IsClampedStart || !second.Knots.IsClampedEnd)
        {
            error = "Both profiles must have clamped knots at their endpoints.";
            return false;
        }

        for (int i = 0; i < first.Knots.Count; i++)
        {
            bool sameMultiplicity = i == 0 ||
                (first.Knots[i] == first.Knots[i - 1]) == (second.Knots[i] == second.Knots[i - 1]);
            double a = first.Domain.NormalizedParameterAt(first.Knots[i]);
            double b = second.Domain.NormalizedParameterAt(second.Knots[i]);
            if (!sameMultiplicity || Math.Abs(a - b) > BasisTolerance)
            {
                error = "The normalized knot vectors differ. Rebuild copies of both profiles with identical settings.";
                return false;
            }
        }

        double firstWeight = first.Points.GetWeight(0);
        double secondWeight = second.Points.GetWeight(0);
        for (int i = 0; i < first.Points.Count; i++)
        {
            double a = first.Points.GetWeight(i);
            double b = second.Points.GetWeight(i);
            double normalizedA = a / firstWeight;
            double normalizedB = b / secondWeight;
            if (a <= 0 || b <= 0 || !Numeric.IsFinite(normalizedA) || !Numeric.IsFinite(normalizedB) ||
                Math.Abs(normalizedA - normalizedB) > BasisTolerance * Math.Max(normalizedA, normalizedB))
            {
                error = "Rational profiles must have positive and proportional control-point weights.";
                return false;
            }
        }

        return true;
    }

    private static bool TryOrientRail(Curve rail, Point3d first, Point3d second, double tolerance, out bool reverse)
    {
        bool forward = Near(rail.PointAtStart, first, tolerance) && Near(rail.PointAtEnd, second, tolerance);
        reverse = Near(rail.PointAtEnd, first, tolerance) && Near(rail.PointAtStart, second, tolerance);
        return forward != reverse;
    }

    private static bool ValidOpen(Curve curve, double tolerance) =>
        curve.IsValid && !curve.IsClosed && !Near(curve.PointAtStart, curve.PointAtEnd, tolerance);

    private static bool Near(Point3d first, Point3d second, double tolerance) =>
        first.DistanceTo(second) <= tolerance;

    private static Point3d Lerp(Point3d first, Point3d second, double fraction) =>
        first + (second - first) * fraction;

    internal readonly record struct RailMatch(
        bool ReverseSecond, Curve StartRail, bool ReverseStart, Curve EndRail, bool ReverseEnd);
}
