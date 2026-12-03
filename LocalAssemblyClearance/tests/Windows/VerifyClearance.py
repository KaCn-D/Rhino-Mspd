# -*- coding: utf-8 -*-
from __future__ import print_function

import Rhino
import scriptcontext as sc


TOLERANCE = 0.001
INSERT_NAME = "Insert 30.00 mm"
SLOT_NAME = "Slot 30.10 mm"
PICK_VIEWS = ("QA Insert Right Face", "QA Slot Right Wall")


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def fixture_parts(doc):
    objects = list(doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.Brep))
    parts = {obj.Attributes.Name: obj for obj in objects}
    require(len(objects) == 2 and INSERT_NAME in parts and SLOT_NAME in parts,
            "Open LocalAssemblyClearance-demo.3dm without adding or renaming objects.")
    for part in parts.values():
        require(part.Geometry.IsValid and part.Geometry.IsSolid and part.Geometry.IsManifold,
                "Not a valid closed manifold Brep: " + part.Attributes.Name)
    return parts[INSERT_NAME], parts[SLOT_NAME]


def plane_coordinate(obj, axis, expected):
    vector = Rhino.Geometry.Vector3d.XAxis if axis == "X" else Rhino.Geometry.Vector3d.ZAxis
    matches = []
    for face in obj.Geometry.Faces:
        ok, plane = face.TryGetPlane(TOLERANCE)
        if not ok:
            continue
        coordinate = getattr(plane.Origin, axis)
        if (abs(Rhino.Geometry.Vector3d.Multiply(plane.Normal, vector)) > 1.0 - 1e-8 and
                abs(coordinate - expected) <= TOLERANCE):
            matches.append(coordinate)
    require(len(matches) == 1, "{} needs a unique plane at {}={:.3f} mm.".format(
        obj.Attributes.Name, axis, expected))
    return matches[0]


def attributes(obj):
    attr = obj.Attributes
    return (attr.Name, attr.LayerIndex, attr.ObjectColor.ToArgb(), int(attr.ColorSource))


def configure_pick_views(doc):
    views = list(doc.Views.GetViewList(True, False))
    tables = doc.NamedViews
    indices = [tables.FindByName(name) for name in PICK_VIEWS]
    if len(views) < 2 or min(indices) < 0:
        print("Pick views unavailable. Use a shaded perspective view and orbit between face picks.")
        return
    shaded = Rhino.Display.DisplayModeDescription.GetDisplayMode(Rhino.Display.DisplayModeDescription.ShadedId)
    for view, index, name in zip(views, indices, PICK_VIEWS):
        viewport = view.MainViewport
        if not tables.Restore(index, viewport, False):
            print("Could not restore '{}'. Use a shaded perspective view and orbit.".format(name))
            return
        viewport.Name = name
        if shaded is not None:
            viewport.DisplayMode = shaded
        view.Redraw()
    doc.Views.ActiveView = views[0]


def main():
    doc = sc.doc
    require(doc.ModelUnitSystem == Rhino.UnitSystem.Millimeters and
            abs(doc.ModelAbsoluteTolerance - TOLERANCE) < 1e-10,
            "The fixture needs millimeters and 0.001 mm absolute tolerance.")
    with Rhino.Input.Custom.GetOption() as options:
        options.SetCommandPrompt("Choose the clearance acceptance stage")
        baseline = options.AddOption("Baseline")
        cancelled = options.AddOption("Cancelled")
        applied = options.AddOption("Applied")
        undone = options.AddOption("Undone")
        if options.Get() != Rhino.Input.GetResult.Option:
            return
        stage = options.OptionIndex()

    insert, slot = fixture_parts(doc)
    inserted_right = plane_coordinate(insert, "X", 30.00)
    slot_right = plane_coordinate(slot, "X", 30.30 if stage == applied else 30.10)
    slot_left = plane_coordinate(slot, "X", 0.0)
    slot_floor = plane_coordinate(slot, "Z", 0.0)

    key = ("RhinoMspd.ClearanceAcceptance.0.1.0", doc.RuntimeSerialNumber)
    slot_crc = slot.Geometry.DataCRC(0)
    insert_crc = insert.Geometry.DataCRC(0)
    slot_info = (slot.Id, attributes(slot))
    insert_info = (insert.Id, attributes(insert))
    if stage == baseline:
        sc.sticky[key] = (slot_info, insert_info, slot_crc, insert_crc)
        configure_pick_views(doc)
    else:
        require(key in sc.sticky, "Run Baseline first in this document.")
        original_slot, original_insert, original_slot_crc, original_insert_crc = sc.sticky[key]
        require(slot_info == original_slot, "The slot ID, name, layer, or color changed.")
        require(insert_info == original_insert and insert_crc == original_insert_crc, "The reference insert changed.")
        if stage != applied:
            require(slot_crc == original_slot_crc, "The slot geometry differs from the original.")
        else:
            require(slot_crc != original_slot_crc, "The slot geometry was not updated.")

    label = {baseline: "Baseline", cancelled: "Cancelled", applied: "Applied", undone: "Undone"}[stage]
    print("PASS [{}] gap={:.3f} mm, slot right X={:.3f}, left X={:.3f}, floor Z={:.3f}; valid closed solids.".format(
        label, slot_right - inserted_right, slot_right, slot_left, slot_floor))


if __name__ == "__main__":
    try:
        main()
    except RuntimeError as error:
        print("FAIL: {}".format(error))
