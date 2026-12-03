namespace RhinoMspd;

internal static class Numeric
{
    public static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
