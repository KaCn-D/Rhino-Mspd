using System;
using RhinoMspd.LocalAssemblyClearance;

const double tolerance = 0.001;
Check(30.10 - 30.00, 0.30, 0.20, false);
Check(0.10, 0.05, -0.05, false);
Check(-0.10, 0.30, 0.40, false);
Check(-0.10, 0, 0.10, false);
Check(0.10, 0.10, 0, true);
Check(0.10, 0.1005, 0.0005, true);
Check(0, 0, 0, true);
Reject(0.10, -0.30, tolerance);
Reject(double.NaN, 0.30, tolerance);
Reject(0.10, double.NaN, tolerance);
Reject(0.10, double.PositiveInfinity, tolerance);
Reject(0.10, 0.30, 0);
Reject(0.10, 0.30, double.NaN);
Reject(-double.MaxValue, double.MaxValue, tolerance);
Console.WriteLine("PASS: 14 gap-arithmetic cases.");

static void Check(double initial, double target, double offset, bool noOp)
{
    if (!GapAdjustment.TryCreate(initial, target, tolerance, out GapAdjustment result) ||
        Math.Abs(result.Offset - offset) > 1e-10 || result.IsNoOp != noOp ||
        result.CurrentGap != initial || result.TargetGap != target)
        throw new Exception($"Unexpected result for initial {initial}, target {target}.");
}

static void Reject(double initial, double target, double modelTolerance)
{
    if (GapAdjustment.TryCreate(initial, target, modelTolerance, out _))
        throw new Exception($"Accepted invalid input ({initial}, {target}, {modelTolerance}).");
}
