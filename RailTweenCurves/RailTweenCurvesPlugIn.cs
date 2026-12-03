using System.Reflection;
using System.Runtime.InteropServices;
using Rhino.PlugIns;

[assembly: Guid("11f0c793-c546-44f1-bf8f-554dbbbe7d5a")]
[assembly: AssemblyDescription("Create between-profile NURBS curves with endpoints constrained to two rails.")]

namespace RhinoMspd.RailTweenCurves;

public sealed class RailTweenCurvesPlugIn : PlugIn
{
}
