using System;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using RhinoMspd.RailTweenCurves;

const double tolerance = 0.001;
int passed = 0;

using NurbsCurve first = Profile(0);
using NurbsCurve second = Profile(30);
second.Domain = new Interval(20, 38);
using var straightStart = new LineCurve(first.PointAtStart, second.PointAtStart);
using var straightEnd = new LineCurve(first.PointAtEnd, second.PointAtEnd);
using var curvedStart = new ArcCurve(new Arc(first.PointAtStart, new Point3d(-10, 15, 0), second.PointAtStart));
using var curvedEnd = new ArcCurve(new Arc(first.PointAtEnd, new Point3d(48, 15, 0), second.PointAtEnd));

Run("straight rails retain the pointwise cubic midpoint and input curves", () =>
{
    Point3d oldMid = second.PointAt(second.Domain.Mid);
    var match = Match(first, second, straightStart, straightEnd);
    NurbsCurve[] result = Create(first, second, match, 1);
    using NurbsCurve tween = result[0];
    AssertStructure(tween, first);
    AssertPointwiseMidpoint(tween, first, second);
    AssertPoint(second.PointAt(second.Domain.Mid), oldMid);
});

Run("three curves hit equal arc-length divisions on both bowed rails", () =>
{
    NurbsCurve[] result = Create(first, second, Match(first, second, curvedStart, curvedEnd), 3);
    try
    {
        Assert(result.Length == 3, "Wrong curve count.");
        for (int i = 0; i < result.Length; i++)
        {
            double fraction = (i + 1.0) / 4;
            AssertStructure(result[i], first);
            AssertPoint(result[i].PointAtStart, SampleLineOrArc(curvedStart, fraction));
            AssertPoint(result[i].PointAtEnd, SampleLineOrArc(curvedEnd, fraction));
        }

        AssertPoint(result[1].PointAtStart, new Point3d(-10, 15, 0));
        AssertPoint(result[1].PointAtEnd, new Point3d(48, 15, 0));
    }
    finally
    {
        foreach (NurbsCurve curve in result)
            curve.Dispose();
    }
});

Run("profile reversal, rail reversal and swapped rail order give the same result", () =>
{
    using var reversedProfile = new NurbsCurve(second);
    using Curve reversedStart = curvedStart.DuplicateCurve();
    using Curve reversedEnd = curvedEnd.DuplicateCurve();
    Assert(reversedProfile.Reverse() && reversedStart.Reverse() && reversedEnd.Reverse(), "Fixture reversal failed.");

    var match = Match(first, reversedProfile, reversedEnd, reversedStart);
    Assert(match.ReverseSecond && match.ReverseStart && match.ReverseEnd, "Directions were not corrected.");
    using NurbsCurve originalOrder = Create(first, second, Match(first, second, curvedStart, curvedEnd), 1)[0];
    using NurbsCurve otherOrder = Create(first, reversedProfile, match, 1)[0];
    AssertStructure(otherOrder, first);
    for (int i = 0; i <= 24; i++)
    {
        double parameter = first.Domain.ParameterAt(i / 24.0);
        AssertPoint(otherOrder.PointAt(parameter), originalOrder.PointAt(parameter));
    }
});

Run("nonuniform knots and proportional rational weights are preserved", () =>
{
    using NurbsCurve a = RationalProfile(0, 1);
    using NurbsCurve b = RationalProfile(30, 3);
    b.Domain = new Interval(100, 110);
    using var left = new LineCurve(a.PointAtStart, b.PointAtStart);
    using var right = new LineCurve(a.PointAtEnd, b.PointAtEnd);
    using var twin = new NurbsCurve(b);
    Assert(twin.Reverse(), "Fixture reversal failed.");
    using NurbsCurve result = Create(a, twin, Match(a, twin, right, left), 1)[0];
    AssertStructure(result, a);
    AssertPointwiseMidpoint(result, a, b);
});

Run("existing endpoint tolerance is used and output endpoints stay on the rails", () =>
{
    using var nearlyConnected = new LineCurve(
        first.PointAtStart + new Vector3d(tolerance * 0.5, 0, 0), second.PointAtStart);
    using NurbsCurve result = Create(first, second, Match(first, second, nearlyConnected, straightEnd), 1)[0];
    AssertPoint(result.PointAtStart, SampleLineOrArc(nearlyConnected, 0.5));
});

Run("rail without endpoint connection is rejected", () =>
{
    using var disconnected = new LineCurve(new Point3d(0, 5, 0), second.PointAtStart);
    Assert(!TweenGeometry.TryMatchRails(first, second, disconnected, curvedEnd, tolerance, out _, out string error)
        && error.Contains("connect"), error);
});

Run("closed rail and ambiguous corner matching are rejected", () =>
{
    using var closed = new ArcCurve(new Circle(first.PointAtStart, 10));
    Assert(!TweenGeometry.TryMatchRails(first, second, closed, curvedEnd, tolerance, out _, out string closedError)
        && closedError.Contains("open"), closedError);

    using var coincident = new NurbsCurve(first);
    using var crossOne = new LineCurve(first.PointAtStart, first.PointAtEnd);
    using var crossTwo = new ArcCurve(new Arc(first.PointAtStart, new Point3d(20, 10, 0), first.PointAtEnd));
    Assert(!TweenGeometry.TryMatchRails(first, coincident, crossOne, crossTwo, tolerance, out _, out string ambiguousError)
        && ambiguousError.Contains("more than one"), ambiguousError);
});

Run("different degrees, control-point counts, knot vectors and weight ratios are rejected", () =>
{
    var match = Match(first, second, straightStart, straightEnd);
    using NurbsCurve degreeTwo = Profile(30, 2);
    Reject(first, degreeTwo, match, 1, "degree");
    using NurbsCurve fivePoints = NurbsCurve.Create(false, 3, new[]
    {
        second.PointAtStart, new Point3d(10, 26, 0), new Point3d(20, 34, 0),
        new Point3d(30, 31, 0), second.PointAtEnd
    });
    Reject(first, fivePoints, match, 1, "control-point count");

    using NurbsCurve a = RationalProfile(0, 1);
    using NurbsCurve b = RationalProfile(30, 1);
    using var left = new LineCurve(a.PointAtStart, b.PointAtStart);
    using var right = new LineCurve(a.PointAtEnd, b.PointAtEnd);
    var rationalMatch = Match(a, b, left, right);
    b.Knots[3] = 0.30;
    Reject(a, b, rationalMatch, 1, "knot vectors");
    b.Knots[3] = a.Knots[3];
    Assert(b.Points.GetPoint(1, out Point3d point) && b.Points.SetPoint(1, point, 1.2), "Fixture weight failed.");
    Reject(a, b, rationalMatch, 1, "weights");
});

Run("invalid counts and arc-length failures produce no curves", () =>
{
    var match = Match(first, second, straightStart, straightEnd);
    Reject(first, second, match, 0, "between");
    Reject(first, second, match, 101, "between");
    int calls = 0;
    Point3d SampleThenFail(Curve rail, double fraction) =>
        ++calls > 2 ? Point3d.Unset : SampleLineOrArc(rail, fraction);
    Assert(!TweenGeometry.TryCreate(first, second, match, 3, tolerance, SampleThenFail, out var result, out string error)
        && result.Length == 0 && error.Contains("arc length"), error);
});

Run("crossed rails with coinciding output endpoints reject degeneracy", () =>
{
    using var crossingStart = new LineCurve(first.PointAtStart, second.PointAtEnd);
    using var crossingEnd = new LineCurve(first.PointAtEnd, second.PointAtStart);
    Reject(first, second, Match(first, second, crossingStart, crossingEnd), 1, "degenerate");
});

if (args.Length == 1)
{
    using var file = new File3dm();
    file.Settings.ModelUnitSystem = UnitSystem.Millimeters;
    file.Settings.ModelAbsoluteTolerance = tolerance;
    AddFixtureCurve(file, first, "Profile A");
    AddFixtureCurve(file, second, "Profile B");
    AddFixtureCurve(file, curvedStart, "Left rail");
    AddFixtureCurve(file, curvedEnd, "Right rail");
    Assert(file.Write(args[0], 8), "Could not write the Rhino sample.");
    using File3dm loaded = File3dm.Read(args[0]);
    Assert(loaded != null && loaded.Objects.Count == 4, "Sample 3DM did not read back with four objects.");
}
Console.WriteLine($"PASS: {passed} geometry test cases using Rhino3dm/OpenNURBS.");

void Run(string name, Action test)
{
    test();
    passed++;
    Console.WriteLine($"PASS: {name}");
}

static void AddFixtureCurve(File3dm file, Curve curve, string name) =>
    Assert(file.Objects.AddCurve(curve, new ObjectAttributes { Name = name }) != Guid.Empty, $"Could not add {name}.");

static NurbsCurve Profile(double y, int degree = 3) => NurbsCurve.Create(false, degree, new[]
{
    new Point3d(0, y, 0), new Point3d(11, y - 8, 0),
    new Point3d(27, y + 8, 0), new Point3d(40, y, 0)
});

static NurbsCurve RationalProfile(double y, double scale)
{
    var curve = new NurbsCurve(3, true, 4, 6);
    double[] knots = { 0, 0, 0, 0.22, 0.58, 1, 1, 1 };
    double[] weights = { 1, 0.75, 1.25, 0.9, 1.05, 1 };
    for (int i = 0; i < knots.Length; i++)
        curve.Knots[i] = knots[i];
    for (int i = 0; i < weights.Length; i++)
        Assert(curve.Points.SetPoint(i, new Point3d(i * 8, y, i % 2), weights[i] * scale), "Rational fixture failed.");
    Assert(curve.IsValid, "Invalid rational fixture.");
    return curve;
}

// Native ArcCurve's parameter is affine in angle, so these independent fixtures have known arc-length fractions.
static Point3d SampleLineOrArc(Curve rail, double fraction) => rail.PointAt(rail.Domain.ParameterAt(fraction));

static TweenGeometry.RailMatch Match(Curve first, Curve second, Curve a, Curve b)
{
    Assert(TweenGeometry.TryMatchRails(first, second, a, b, tolerance, out var match, out string error), error);
    return match;
}

static NurbsCurve[] Create(NurbsCurve first, NurbsCurve second, TweenGeometry.RailMatch match, int count)
{
    Assert(TweenGeometry.TryCreate(first, second, match, count, tolerance, SampleLineOrArc, out var curves, out string error), error);
    return curves;
}

static void Reject(NurbsCurve first, NurbsCurve second, TweenGeometry.RailMatch match, int count, string message)
{
    Assert(!TweenGeometry.TryCreate(first, second, match, count, tolerance, SampleLineOrArc, out var curves, out string error)
        && curves.Length == 0 && error.Contains(message, StringComparison.OrdinalIgnoreCase), error);
}

static void AssertStructure(NurbsCurve curve, NurbsCurve template)
{
    Assert(curve.IsValid && curve.Degree == template.Degree && curve.Order == template.Order &&
           curve.Points.Count == template.Points.Count && curve.Knots.Count == template.Knots.Count,
        "Unexpected NURBS structure.");
    for (int j = 0; j < curve.Knots.Count; j++)
        Assert(curve.Knots[j] == template.Knots[j], "A knot changed.");
    for (int j = 0; j < curve.Points.Count; j++)
        Assert(Math.Abs(curve.Points.GetWeight(j) - template.Points.GetWeight(j)) < 1e-10, "A weight changed.");
}

static void AssertPointwiseMidpoint(NurbsCurve tween, NurbsCurve first, NurbsCurve second)
{
    for (int i = 0; i <= 40; i++)
    {
        double fraction = i / 40.0;
        Point3d a = first.PointAt(first.Domain.ParameterAt(fraction));
        Point3d b = second.PointAt(second.Domain.ParameterAt(fraction));
        AssertPoint(tween.PointAt(tween.Domain.ParameterAt(fraction)), a + (b - a) * 0.5);
    }
}

static void AssertPoint(Point3d actual, Point3d expected) =>
    Assert(actual.IsValid && expected.IsValid && actual.DistanceTo(expected) <= 1e-8,
        $"Point mismatch: {actual} vs {expected}.");

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
