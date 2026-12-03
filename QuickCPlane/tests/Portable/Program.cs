using System;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using RhinoMspd.QuickCPlane;
using Result = RhinoMspd.QuickCPlane.NamedPlaneSelection.RestoreResult;

const string firstName = "Fixture A";
const string secondName = "侧面 B";
Plane first = new(new Point3d(15, -10, 5), Vector3d.XAxis, Vector3d.YAxis);
Plane second = new(new Point3d(40, 12, 30), Vector3d.YAxis, Vector3d.ZAxis);
ConstructionPlane[] table = { Entry(secondName, second), Entry(firstName, first) };
Guid activeId = Guid.NewGuid();
Guid neighborId = Guid.NewGuid();
Plane active = Plane.WorldXY;
Plane neighbor = Plane.WorldZX;
int writes = 0;
Plane originalNeighbor = neighbor;
void SetActive(Plane plane)
{
    active = plane;
    writes++;
}

Run("read the model's planes and filter full names, substrings, spaces and Chinese", () =>
{
    NamedPlane[] planes = NamedPlaneSelection.Read(table);
    Check(planes.Select(item => item.Name).SequenceEqual(new[] { firstName, secondName }), "Unexpected list order.");
    Check(NamedPlaneSelection.Filter(planes, "  fixture a  ").Single().Name == firstName, "Case-insensitive search failed.");
    Check(NamedPlaneSelection.Filter(planes, "面").Single().Name == secondName, "Unicode search failed.");
    Check(NamedPlaneSelection.Filter(planes, "missing").Length == 0, "Unexpected match.");
});

Run("search puts exact names ahead of prefixes and other substrings", () =>
{
    NamedPlane[] planes = NamedPlaneSelection.Read(new[]
    {
        Entry("A fixture", first), Entry("Fixture Rear", second), Entry("Fixture", first)
    });
    Check(NamedPlaneSelection.Filter(planes, "fixture").Select(item => item.Name)
        .SequenceEqual(new[] { "Fixture", "Fixture Rear", "A fixture" }), "Unexpected search ranking.");
});

Run("script input resolves full names and rejects partial or ambiguous input", () =>
{
    NamedPlane[] planes = NamedPlaneSelection.Read(new[] { table[0], table[1], Entry("FIXTURE A", second) });
    Check(NamedPlaneSelection.ResolveName(planes, firstName) == firstName, "Exact name lost priority.");
    Check(NamedPlaneSelection.ResolveName(planes, "侧面 b") == secondName, "Case-folded Unicode name failed.");
    Check(NamedPlaneSelection.ResolveName(planes, "Fixture") == null, "Partial name was accepted.");
    Check(NamedPlaneSelection.ResolveName(planes, "fixture a") == null, "Ambiguous name was accepted.");
});

Run("switch between two named planes without mutating the named table", () =>
{
    foreach (ConstructionPlane source in new[] { table[1], table[0], table[1] })
    {
        Result result = NamedPlaneSelection.TryRestore(source.Name, table, activeId, activeId, false, SetActive);
        Check(result == Result.Applied, "Restore failed.");
        AssertPlane(active, source.Plane);
        AssertPlane(neighbor, originalNeighbor);
    }

    AssertPlane(table[1].Plane, first);
    AssertPlane(table[0].Plane, second);
    Check(writes == 3, "Each confirmation should set the plane once.");
});

Run("cancel, changed viewport and linked mode produce no writes", () =>
{
    int previousWrites = writes;
    Plane previous = active;
    Check(NamedPlaneSelection.TryRestore(null, table, activeId, activeId, false, SetActive) == Result.Cancelled,
        "Cancel failed.");
    Check(NamedPlaneSelection.TryRestore(firstName, table, activeId, neighborId, false, SetActive) == Result.ViewportChanged,
        "Changed viewport was accepted.");
    Check(NamedPlaneSelection.TryRestore(firstName, table, activeId, Guid.Empty, false, SetActive) == Result.ViewportChanged,
        "Unavailable viewport was accepted.");
    Check(NamedPlaneSelection.TryRestore(firstName, table, activeId, activeId, true, SetActive) == Result.UniversalMode,
        "Universal mode was accepted.");
    Check(writes == previousWrites, "A guarded operation edited the active plane.");
    AssertPlane(active, previous);
    AssertPlane(neighbor, originalNeighbor);
});

Run("a missing, invalid or renamed entry does not apply a stale plane", () =>
{
    int previousWrites = writes;
    var changed = new[] { Entry(firstName, Plane.Unset), Entry("Renamed", second) };
    Check(NamedPlaneSelection.Read(changed).Length == 1, "Invalid plane was listed.");
    Check(NamedPlaneSelection.Read(Array.Empty<ConstructionPlane>()).Length == 0, "Unexpected empty document list.");
    Check(NamedPlaneSelection.TryRestore(firstName, changed, activeId, activeId, false, SetActive) == Result.MissingPlane,
        "Invalid entry was accepted.");
    Check(NamedPlaneSelection.TryRestore(secondName, changed, activeId, activeId, false, SetActive) == Result.MissingPlane,
        "Missing entry was accepted.");
    Check(writes == previousWrites, "A stale selection edited the active plane.");
});

string fixture = args.Length == 1 ? args[0] : System.IO.Path.GetTempFileName();
try
{
    Run("round-trip two named planes with complete axes and existing geometry in a 3DM file", () =>
    {
        using var file = new File3dm();
        file.Settings.ModelUnitSystem = UnitSystem.Millimeters;
        foreach (ConstructionPlane entry in table)
            file.AllNamedConstructionPlanes.Add(entry);
        using var line = new LineCurve(Point3d.Origin, new Point3d(25, 10, 15));
        Check(file.Objects.AddCurve(line, new ObjectAttributes { Name = "World reference line" }) != Guid.Empty,
            "Could not add sample geometry.");
        Check(file.Write(fixture, 8), "Could not write the sample document.");
        using File3dm reloaded = File3dm.Read(fixture) ?? throw new InvalidOperationException("Could not open the sample.");
        NamedPlane[] planes = NamedPlaneSelection.Read(reloaded.AllNamedConstructionPlanes);
        Check(planes.Length == 2 && reloaded.Objects.Count == 1, "Expected two named planes and one object.");
        AssertPlane(planes.Single(item => item.Name == firstName).Plane, first);
        AssertPlane(planes.Single(item => item.Name == secondName).Plane, second);
    });
}
finally
{
    if (args.Length == 0)
        System.IO.File.Delete(fixture);
}

Console.WriteLine("PASS: 7 named-plane cases.");

static ConstructionPlane Entry(string name, Plane plane) => new() { Name = name, Plane = plane };

static void Run(string name, Action check)
{
    check();
    Console.WriteLine("PASS: " + name);
}

static void Check(bool valid, string error)
{
    if (!valid)
        throw new InvalidOperationException(error);
}

static void AssertPlane(Plane actual, Plane expected)
{
    Check(actual.IsValid && actual.Origin.DistanceTo(expected.Origin) < 1e-10 &&
        (actual.XAxis - expected.XAxis).Length < 1e-10 &&
        (actual.YAxis - expected.YAxis).Length < 1e-10 &&
        (actual.ZAxis - expected.ZAxis).Length < 1e-10,
        "A plane's origin or signed axes differ.");
}
