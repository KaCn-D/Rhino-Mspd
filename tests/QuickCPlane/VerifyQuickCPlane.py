# -*- coding: utf-8 -*-
from __future__ import print_function

import Rhino
import scriptcontext as sc


def xyz(value):
    return (value.X, value.Y, value.Z)


def frame(plane):
    return (xyz(plane.Origin), xyz(plane.XAxis), xyz(plane.YAxis), xyz(plane.ZAxis))


def camera(viewport):
    return (
        xyz(viewport.CameraLocation), xyz(viewport.CameraTarget),
        xyz(viewport.CameraDirection), xyz(viewport.CameraUp),
        viewport.Camera35mmLensLength, viewport.IsParallelProjection,
        viewport.GetFrustum(),
    )


def grid(viewport):
    settings = viewport.GetConstructionPlane()
    return (settings.GridSpacing, settings.SnapSpacing, settings.GridLineCount,
            settings.ThickLineFrequency, settings.DepthBuffered)


def snapshot(doc):
    views = {}
    for view in doc.Views.GetViewList(True, False):
        viewport = view.ActiveViewport
        views[viewport.Id] = (frame(viewport.ConstructionPlane()), camera(viewport), grid(viewport))
    objects = {}
    for obj in doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.AnyObject):
        objects[obj.Id] = obj.Geometry.DataCRC(0)
    return views, objects


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def almost_equal_frame(actual, expected, tolerance=1e-9):
    return all(abs(a - b) <= tolerance
               for pair in zip(actual, expected) for a, b in zip(pair[0], pair[1]))


def check_run(doc, start_views, start_objects, target, expected):
    views, objects = snapshot(doc)
    require(doc.Views.ActiveView.ActiveViewport.Id == target, "Active viewport changed.")
    require(set(views) == set(start_views), "Viewport set changed.")
    require(objects == start_objects, "Model object IDs or geometry checksums changed.")
    require(almost_equal_frame(views[target][0], expected), "Target origin or one of its axes differs.")
    for viewport_id in views:
        require(views[viewport_id][1] == start_views[viewport_id][1], "Camera changed.")
        require(views[viewport_id][2] == start_views[viewport_id][2], "Grid or snap settings changed.")
        if viewport_id != target:
            require(views[viewport_id][0] == start_views[viewport_id][0], "Another viewport's CPlane changed.")


def main():
    doc = sc.doc
    require(not Rhino.ApplicationSettings.ModelAidSettings.UniversalConstructionPlaneMode,
            "Switch to Standard construction planes in Modeling Aids for this test.")
    start_views, start_objects = snapshot(doc)
    require(len(start_views) >= 2, "Open QuickCPlane-demo.3dm and use multiple modeling viewports.")
    require(len(start_objects) == 1, "Open the unmodified QuickCPlane-demo.3dm sample.")
    target = doc.Views.ActiveView.ActiveViewport.Id
    first = ((15, -10, 5), (1, 0, 0), (0, 1, 0), (0, 0, 1))
    second = ((40, 12, 30), (0, 1, 0), (0, 0, 1), (1, 0, 0))

    for name, expected in ((u"Fixture A", first), (u"侧面 B", second), (u"Fixture A", first)):
        command = u'_-QuickCPlane "{0}"'.format(name)
        require(Rhino.RhinoApp.RunScript(command, False), "QuickCPlane did not run.")
        require(Rhino.Commands.Command.LastCommandResult == Rhino.Commands.Result.Success,
                "QuickCPlane did not return success.")
        check_run(doc, start_views, start_objects, target, expected)

    print("PASS: A/B/A, the active origin and axes, camera, geometry, grid and other viewports.")
    Rhino.RhinoApp.WriteLine("Press Esc in the QuickCPlane picker. The verification then checks cancellation.")
    Rhino.RhinoApp.RunScript("_QuickCPlane", False)
    require(Rhino.Commands.Command.LastCommandResult == Rhino.Commands.Result.Cancel, "Expected cancellation.")
    check_run(doc, start_views, start_objects, target, first)
    print("PASS: Esc cancelled without changing viewport or model state.")


if __name__ == "__main__":
    main()
