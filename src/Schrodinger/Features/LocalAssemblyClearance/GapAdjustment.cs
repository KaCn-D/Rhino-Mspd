using System;

namespace RhinoMspd.LocalAssemblyClearance;

internal readonly record struct GapAdjustment(double CurrentGap, double TargetGap, double Offset, bool IsNoOp)
{
    public static bool TryCreate(double currentGap, double targetGap, double tolerance, out GapAdjustment result)
    {
        result = default;
        if (!Numeric.IsFinite(currentGap) || !Numeric.IsFinite(targetGap) || targetGap < 0 ||
            !Numeric.IsFinite(tolerance) || tolerance <= 0)
            return false;

        double offset = targetGap - currentGap;
        if (!Numeric.IsFinite(offset))
            return false;

        result = new GapAdjustment(currentGap, targetGap, offset, Math.Abs(offset) <= tolerance);
        return true;
    }
}
