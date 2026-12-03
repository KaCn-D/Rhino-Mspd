"""Build and verify the interactive acceptance fixture with rhino3dm 8.17.0."""

import argparse
from pathlib import Path

import rhino3dm as r


TOLERANCE = 0.001
INSERT_NAME = "Insert 30.00 mm"
SLOT_NAME = "Slot 30.10 mm"
INSERT_VIEW = "QA Insert Right Face"
SLOT_VIEW = "QA Slot Right Wall"


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def build_slot():
    # XZ profile, with a positive Y extrusion and the slot open upward.
    profile = [(-5, -5), (35.10, -5), (35.10, 14), (30.10, 14),
               (30.10, 0), (0, 0), (0, 14), (-5, 14), (-5, -5)]
    curve = r.PolylineCurve([r.Point3d(x, 0, z) for x, z in profile])
    plane = r.Plane(r.Point3d(0, 0, 0), r.Vector3d(1, 0, 0), r.Vector3d(0, 0, -1))
    extrusion = r.Extrusion.CreateWithPlane(curve, plane, 20, True)
    require(extrusion is not None, "Could not create the capped slot extrusion.")
    return extrusion.ToBrep(True)


def attributes(name, color):
    attr = r.ObjectAttributes()
    attr.Name = name
    attr.ObjectColor = color
    attr.ColorSource = r.ObjectColorSource.ColorFromObject
    return attr


def add_named_view(document, name, camera, target):
    view = r.ViewInfo()
    view.Name = name
    viewport = view.Viewport
    direction = r.Vector3d(target.X - camera.X, target.Y - camera.Y, target.Z - camera.Z)
    require(viewport.SetCameraLocation(camera), "Could not set the camera location.")
    require(viewport.SetCameraDirection(direction), "Could not set the camera direction.")
    require(viewport.SetCameraUp(r.Vector3d(0, 0, 1)), "Could not set the camera up vector.")
    require(viewport.ChangeToPerspectiveProjection(direction.Length(), True, 50), "Could not set perspective.")
    require(viewport.SetFrustum(-0.32, 0.32, -0.25, 0.25, 1, 200), "Could not set the frustum.")
    document.NamedViews.Add(view)


def face_on_plane(brep, axis, location):
    for face in brep.Faces:
        bounds = face.GetBoundingBox()
        a, b = getattr(bounds.Min, axis), getattr(bounds.Max, axis)
        if face.IsPlanar(TOLERANCE) and abs(a - location) < TOLERANCE and abs(b - location) < TOLERANCE:
            return True
    return False


def make_fixture(destination):
    sample = r.File3dm()
    sample.Settings.ModelUnitSystem = r.UnitSystem.Millimeters
    sample.Settings.ModelAbsoluteTolerance = TOLERANCE
    # Expose Y<0 on the insert and Y>12 inside the slot for clear face picks.
    insert = r.Brep.CreateFromBoundingBox(r.BoundingBox(r.Point3d(0, -8, 0), r.Point3d(30, 12, 10)))
    slot = build_slot()
    sample.Objects.AddBrep(insert, attributes(INSERT_NAME, (43, 148, 189, 255)))
    sample.Objects.AddBrep(slot, attributes(SLOT_NAME, (176, 168, 152, 255)))

    add_named_view(sample, INSERT_VIEW, r.Point3d(75, -58, 29), r.Point3d(24, -1, 5))
    add_named_view(sample, SLOT_VIEW, r.Point3d(-6, 55, 46), r.Point3d(26, 13, 5))
    require(sample.Write(str(destination), 8), "Could not write the .3dm fixture.")

    loaded = r.File3dm.Read(str(destination))
    require(loaded is not None and len(loaded.Objects) == 2, "Could not reopen both sample objects.")
    require(loaded.Settings.ModelUnitSystem == r.UnitSystem.Millimeters and
            loaded.Settings.ModelAbsoluteTolerance == TOLERANCE, "Unexpected document units or tolerance.")
    require([view.Name for view in loaded.NamedViews] == [INSERT_VIEW, SLOT_VIEW], "Two pick views must be saved.")
    parts = {item.Attributes.Name: item.Geometry for item in loaded.Objects}
    for name in (INSERT_NAME, SLOT_NAME):
        geometry = parts[name]
        require(geometry.IsValid and geometry.IsSolid and geometry.IsManifold, "Invalid or open solid: " + name)
    require(face_on_plane(parts[INSERT_NAME], "X", 30), "Missing 30.00 mm insert reference face.")
    require(face_on_plane(parts[SLOT_NAME], "X", 30.10), "Missing 30.10 mm slot wall.")
    require(face_on_plane(parts[SLOT_NAME], "X", 0) and face_on_plane(parts[SLOT_NAME], "Z", 0),
            "Missing the left locating wall or slot floor.")
    print("PASS: 3DM round-trip, two closed B-reps, locating planes and two named pick views.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    make_fixture(parser.parse_args().output)
