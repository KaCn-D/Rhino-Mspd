using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace RhinoMspd.QuickCPlane;

internal readonly record struct NamedPlane(string Name, Plane Plane);

internal static class NamedPlaneSelection
{
    public static NamedPlane[] Read(IEnumerable<ConstructionPlane> table) => table
        .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Name) && item.Plane.IsValid)
        .Select(item => new NamedPlane(item.Name, item.Plane))
        .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
        .ThenBy(item => item.Name, StringComparer.Ordinal)
        .ToArray();

    public static NamedPlane[] Filter(NamedPlane[] planes, string search)
    {
        string query = search.Trim();
        if (query.Length == 0)
            return planes;

        return planes
            .Where(item => item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(item => item.Name.Equals(query, StringComparison.OrdinalIgnoreCase) ? 0 :
                item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ToArray();
    }

    public static string? ResolveName(NamedPlane[] planes, string text)
    {
        string query = text.Trim();
        foreach (NamedPlane plane in planes)
        {
            if (plane.Name.Equals(query, StringComparison.Ordinal))
                return plane.Name;
        }

        string? match = null;
        foreach (NamedPlane plane in planes)
        {
            if (!plane.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
                continue;
            if (match != null)
                return null;
            match = plane.Name;
        }

        return match;
    }

    public static RestoreResult TryRestore(
        string? name, IEnumerable<ConstructionPlane> table, Guid targetViewport, Guid activeViewport,
        bool universalMode, Action<Plane> setActivePlane)
    {
        if (name == null)
            return RestoreResult.Cancelled;
        if (activeViewport == Guid.Empty || targetViewport != activeViewport)
            return RestoreResult.ViewportChanged;
        if (universalMode)
            return RestoreResult.UniversalMode;

        // Re-read the document table at confirmation and use the name, not a filtered row index.
        foreach (ConstructionPlane item in table)
        {
            if (item != null && item.Name == name && item.Plane.IsValid)
            {
                setActivePlane(item.Plane);
                return RestoreResult.Applied;
            }
        }

        return RestoreResult.MissingPlane;
    }

    internal enum RestoreResult
    {
        Applied,
        Cancelled,
        ViewportChanged,
        UniversalMode,
        MissingPlane
    }
}
