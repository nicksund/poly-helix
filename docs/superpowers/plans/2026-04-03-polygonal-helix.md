# Polygonal Helix Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a generalized Polygonal Helix FeatureScript feature that wraps a helix along any regular N-gon cross-section, matching the standard OnShape helix UI.

**Architecture:** Single file `polygonal-helix.fs` replacing `triangular-helix.fs`. All three axis input modes (Surface/Axis/Circle) converge on a common `PolygonHelixData` map, then a generalized N-gon point generator creates a spline via `opFitSpline`. The existing triangle corner-rounding algorithm is generalized to N sides.

**Tech Stack:** FeatureScript 2260, OnShape Standard Library (`onshape/std/common.fs`)

**Testing note:** FeatureScript has no unit test framework. Each task produces a compilable file that can be pasted into OnShape's Feature Studio for manual verification. "Verify" steps mean: open Feature Studio, paste the file, confirm no red underlines (compile errors), and if the body is functional, insert the feature and check the output.

**Reference files:**
- `helix-reference.fs` — Standard helix source (1239 lines), downloaded from GitHub mirror
- `triangular-helix.fs` — Existing feature being replaced
- `docs/superpowers/specs/2026-04-02-polygonal-helix-design.md` — Approved design spec

---

### Task 1: File Skeleton — Imports, Constants, and Full Precondition

**Files:**
- Create: `polygonal-helix.fs`

This task creates the complete UI definition. The feature body is a no-op so we can verify the precondition compiles and the dialog renders correctly in OnShape.

- [ ] **Step 1: Create `polygonal-helix.fs` with imports, constants, full precondition, and empty body**

```featurescript
FeatureScript 2260;
import(path : "onshape/std/common.fs", version : "2260.0");

// ============ Constants ============

const POLY_HELIX_TURN_BOUNDS =
{
    (unitless) : [1e-5, 4, 1000]
} as RealBoundSpec;

const POLY_SIDE_LENGTH_BOUNDS =
{
    (millimeter) : [0.1, 50, 500]
} as LengthBoundSpec;

const POLY_CORNER_RADIUS_BOUNDS =
{
    (millimeter) : [0, 5, 100]
} as LengthBoundSpec;

const POLY_POINTS_PER_TURN_BOUNDS =
{
    (unitless) : [12, 90, 720]
} as IntegerBoundSpec;

const POLY_NUM_SIDES_BOUNDS =
{
    (unitless) : [3, 3, 100]
} as IntegerBoundSpec;

const POLY_HEIGHT_MANIPULATOR = "polyHeightManipulator";
const POLY_DIRECTION_MANIPULATOR = "polyDirectionManipulator";

// ============ Feature Definition ============

annotation {
    "Feature Type Name" : "Polygonal Helix",
    "Manipulator Change Function" : "polyHelixManipulatorChange",
    "Editing Logic Function" : "polyHelixEditingLogic"
}
export const polygonalHelix = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        // Hidden preselection placeholder
        annotation {
            "Name" : "Initial Entities",
            "UIHint" : UIHint.ALWAYS_HIDDEN,
            "Filter" : QueryFilterCompound.ALLOWS_AXIS
        }
        definition.initEntities is Query;

        annotation {
            "Name" : "Helix axis type",
            "UIHint" : UIHint.HORIZONTAL_ENUM
        }
        definition.axisType is AxisType;

        if (definition.axisType == AxisType.SURFACE)
        {
            annotation {
                "Name" : "Prism side face",
                "MaxNumberOfPicks" : 1,
                "Filter" : EntityType.FACE && GeometryType.PLANE,
                "UIHint" : UIHint.PREVENT_CREATING_NEW_MATE_CONNECTORS
            }
            definition.entities is Query;
        }
        else if (definition.axisType == AxisType.AXIS)
        {
            annotation {
                "Name" : "Helix axis",
                "MaxNumberOfPicks" : 1,
                "Filter" : QueryFilterCompound.ALLOWS_AXIS
            }
            definition.axis is Query;
        }
        else
        {
            annotation {
                "Name" : "Circular edge",
                "MaxNumberOfPicks" : 1,
                "Filter" : GeometryType.CIRCLE || GeometryType.ARC
            }
            definition.edge is Query;
        }

        if (definition.axisType != AxisType.SURFACE)
        {
            annotation { "Name" : "Number of sides" }
            isInteger(definition.numSides, POLY_NUM_SIDES_BOUNDS);
        }

        annotation {
            "Name" : "Input type",
            "UIHint" : UIHint.SHOW_LABEL
        }
        definition.pathType is PathType;

        annotation {
            "Name" : "Opposite direction",
            "UIHint" : UIHint.OPPOSITE_DIRECTION
        }
        definition.oppositeDirection is boolean;

        annotation {
            "Name" : "Start condition",
            "UIHint" : UIHint.SHOW_LABEL
        }
        definition.startType is StartType;

        if (definition.axisType == AxisType.AXIS)
        {
            annotation {
                "Name" : "Opposite origin",
                "UIHint" : UIHint.OPPOSITE_DIRECTION
            }
            definition.oppositeOrigin is boolean;
        }

        if (definition.startType == StartType.START_ANGLE)
        {
            annotation { "Name" : "Start angle" }
            isAngle(definition.startAngle, ANGLE_360_ZERO_DEFAULT_BOUNDS);

            if (definition.axisType == AxisType.AXIS)
            {
                annotation { "Name" : "Side length" }
                isLength(definition.sideLength, POLY_SIDE_LENGTH_BOUNDS);
            }
        }
        else
        {
            annotation {
                "Name" : "Start point",
                "MaxNumberOfPicks" : 1,
                "Filter" : EntityType.VERTEX,
                "UIHint" : UIHint.PREVENT_CREATING_NEW_MATE_CONNECTORS
            }
            definition.startPoint is Query;
        }

        if (definition.pathType != PathType.TURNS_PITCH)
        {
            annotation {
                "Name" : "End condition",
                "UIHint" : UIHint.SHOW_LABEL
            }
            definition.endType is EndType;

            if (definition.axisType != AxisType.SURFACE && definition.endType == EndType.HEIGHT)
            {
                annotation { "Name" : "Height" }
                isLength(definition.height, NONNEGATIVE_LENGTH_BOUNDS);

                if (definition.axisType == AxisType.AXIS)
                {
                    annotation { "Name" : "End side length" }
                    definition.endSideLengthToggle is boolean;

                    if (definition.endSideLengthToggle)
                    {
                        annotation { "Name" : "End side length" }
                        isLength(definition.endSideLength, POLY_SIDE_LENGTH_BOUNDS);
                    }
                }
            }

            if (definition.endType == EndType.END_POINT)
            {
                annotation {
                    "Name" : "End point",
                    "MaxNumberOfPicks" : 1,
                    "Filter" : EntityType.VERTEX,
                    "UIHint" : UIHint.PREVENT_CREATING_NEW_MATE_CONNECTORS
                }
                definition.endPoint is Query;
            }
        }

        if (definition.pathType == PathType.TURNS || definition.pathType == PathType.TURNS_PITCH)
        {
            annotation { "Name" : "Target revolutions" }
            isReal(definition.revolutions, POLY_HELIX_TURN_BOUNDS);
        }

        if (definition.pathType == PathType.PITCH || definition.pathType == PathType.TURNS_PITCH)
        {
            annotation { "Name" : "Target pitch" }
            isLength(definition.helicalPitch, NONNEGATIVE_LENGTH_BOUNDS);
        }

        annotation { "Name" : "Handedness" }
        definition.handedness is Direction;

        annotation { "Name" : "Corner radius" }
        isLength(definition.cornerRadius, POLY_CORNER_RADIUS_BOUNDS);

        annotation { "Name" : "Points per turn" }
        isInteger(definition.pointsPerTurn, POLY_POINTS_PER_TURN_BOUNDS);

        annotation { "Name" : "Show start and end profiles" }
        definition.showStartEndProfiles is boolean;
    }
    {
        // Body — placeholder, will be implemented in Task 2
    },
    {
        initEntities : qNothing(),
        axisType : AxisType.AXIS,
        pathType : PathType.TURNS,
        startType : StartType.START_ANGLE,
        endType : EndType.HEIGHT,
        handedness : Direction.CW,
        numSides : 3,
        oppositeDirection : false,
        oppositeOrigin : false,
        endSideLengthToggle : false,
        showStartEndProfiles : false
    });

// ============ Manipulator Change (stub) ============

export function polyHelixManipulatorChange(context is Context, definition is map, manipulators is map) returns map
{
    return definition;
}

// ============ Editing Logic (stub) ============

export function polyHelixEditingLogic(context is Context, id is Id, oldDefinition is map, definition is map) returns map
{
    return definition;
}
```

- [ ] **Step 2: Verify in Feature Studio**

Paste into a new Feature Studio tab in OnShape. Confirm:
- No compile errors (no red underlines)
- The feature appears in the toolbar
- Clicking it opens a dialog with all the expected parameters
- Switching axis type shows/hides the correct fields
- Switching path type and start/end conditions shows/hides correctly
- Number of sides only shows for Axis and Circle modes

- [ ] **Step 3: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: polygonal helix skeleton with full precondition UI"
```

---

### Task 2: Axis Mode End-to-End — Point Generation + First Working Path

**Files:**
- Modify: `polygonal-helix.fs`

This is the most important task. It implements the core math (N-gon vertex computation, edge traversal with corner rounding, circumradius formulas) and wires up Axis mode with TURNS + HEIGHT path for the first fully working end-to-end feature.

- [ ] **Step 1: Add math helper functions after the editing logic stub**

These go at the bottom of `polygonal-helix.fs`:

```featurescript
// ============ Math Helpers ============

function circumradiusFromSideLength(sideLength is ValueWithUnits, numSides is number) returns ValueWithUnits
{
    return sideLength / (2 * sin(PI / numSides * radian));
}

function sideLengthFromCircumradius(circumradius is ValueWithUnits, numSides is number) returns ValueWithUnits
{
    return 2 * circumradius * sin(PI / numSides * radian);
}

function maxCornerRadius(circumradius is ValueWithUnits, numSides is number) returns ValueWithUnits
{
    return circumradius * cos(PI / numSides * radian);
}
```

- [ ] **Step 2: Add the N-gon position function**

This generalizes the existing triangle edge-traversal. Add after the math helpers:

```featurescript
// ============ Polygon Position ============

// Maps a fraction [0, 1) around one turn to a 2D position on the N-gon perimeter.
// vertices: array of N 2D vectors (ValueWithUnits).
// cornerRadius, sideLength: for corner rounding.
function getPolygonPosition(vertices is array, numSides is number, frac is number,
    cornerRadius is ValueWithUnits, sideLength is ValueWithUnits) returns Vector
{
    const edgeParam = frac * numSides;
    var edgeIndex is number = floor(edgeParam);
    if (edgeIndex >= numSides)
    {
        edgeIndex = numSides - 1;
    }
    const edgeFrac = edgeParam - edgeIndex;

    const v0 = vertices[edgeIndex];
    const v1 = vertices[(edgeIndex + 1) % numSides];

    if (cornerRadius > 0 * millimeter && sideLength > 0 * millimeter)
    {
        var cornerFrac is number = cornerRadius / sideLength;
        cornerFrac = min(cornerFrac, 0.5);

        if (edgeFrac < cornerFrac)
        {
            const blendT = edgeFrac / cornerFrac;
            const smooth = 0.5 * (1 - cos(blendT * PI * radian));

            const vPrev = vertices[(edgeIndex + numSides - 1) % numSides];
            const px = vPrev[0] + (v0[0] - vPrev[0]) * (1 - cornerFrac + cornerFrac * blendT);
            const py = vPrev[1] + (v0[1] - vPrev[1]) * (1 - cornerFrac + cornerFrac * blendT);
            const cx = v0[0] + (v1[0] - v0[0]) * cornerFrac * blendT;
            const cy = v0[1] + (v1[1] - v0[1]) * cornerFrac * blendT;

            return vector(px * (1 - smooth) + cx * smooth, py * (1 - smooth) + cy * smooth);
        }
        else if (edgeFrac > (1 - cornerFrac))
        {
            const blendT = (edgeFrac - (1 - cornerFrac)) / cornerFrac;
            const smooth = 0.5 * (1 - cos(blendT * PI * radian));

            const vNext = vertices[(edgeIndex + 2) % numSides];
            const cx = v0[0] + (v1[0] - v0[0]) * (1 - cornerFrac + cornerFrac * blendT);
            const cy = v0[1] + (v1[1] - v0[1]) * (1 - cornerFrac + cornerFrac * blendT);
            const nx = v1[0] + (vNext[0] - v1[0]) * cornerFrac * blendT;
            const ny = v1[1] + (vNext[1] - v1[1]) * cornerFrac * blendT;

            return vector(cx * (1 - smooth) + nx * smooth, cy * (1 - smooth) + ny * smooth);
        }
    }

    return vector(v0[0] + (v1[0] - v0[0]) * edgeFrac, v0[1] + (v1[1] - v0[1]) * edgeFrac);
}
```

- [ ] **Step 3: Add the helix point generation function**

```featurescript
// ============ Point Generation ============

function generateHelixPoints(localCoordSys is CoordSystem, numSides is number,
    startCircumradius is ValueWithUnits, endCircumradius is ValueWithUnits,
    height is ValueWithUnits, revolutions is number, startAngle is ValueWithUnits,
    handedness is Direction, cornerRadius is ValueWithUnits, pointsPerTurn is number) returns array
{
    const sign = (handedness == Direction.CW) ? -1 : 1;

    // Precompute vertex unit directions for the N-gon
    var vertexDirs is array = [];
    for (var vi = 0; vi < numSides; vi += 1)
    {
        const angle = startAngle + sign * vi * (360 / numSides) * degree;
        vertexDirs = append(vertexDirs, vector(cos(angle), sin(angle)));
    }

    const totalPoints = max(1, round(revolutions * pointsPerTurn));
    var points is array = [];

    for (var i = 0; i <= totalPoints; i += 1)
    {
        const t = revolutions * i / totalPoints;

        var frac is number = t - floor(t);
        if (i == totalPoints)
        {
            frac = revolutions - floor(revolutions);
            if (abs(frac) < 1e-10)
            {
                frac = 0;
            }
        }

        const hFrac = i / totalPoints;
        const currentRadius = startCircumradius + (endCircumradius - startCircumradius) * hFrac;
        const currentSideLength = sideLengthFromCircumradius(currentRadius, numSides);
        const effectiveCornerRadius = min(cornerRadius, maxCornerRadius(currentRadius, numSides));

        // Scale vertex directions by current radius
        var vertices is array = [];
        for (var vi = 0; vi < numSides; vi += 1)
        {
            vertices = append(vertices, vertexDirs[vi] * currentRadius);
        }

        const pos2d = getPolygonPosition(vertices, numSides, frac, effectiveCornerRadius, currentSideLength);
        const z = height * hFrac;
        const worldPt = toWorld(localCoordSys, vector(pos2d[0], pos2d[1], z));
        points = append(points, worldPt);
    }

    return points;
}
```

- [ ] **Step 4: Add axis data extraction function**

```featurescript
// ============ Axis Data Extraction ============

function getAxisData(context is Context, id is Id, definition is map) returns map
{
    const remainingTransform = getRemainderPatternTransform(context, { "references" : definition.axis });

    var axisObj;
    try silent
    {
        axisObj = evAxis(context, { "axis" : definition.axis });
    }
    catch
    {
        throw regenError(ErrorStringEnum.HELIX_INPUT_AXIS, ["axis"]);
    }

    const boxResult = evBox3d(context, {
            "topology" : definition.axis,
            "cSys" : coordSystem(axisObj.origin, perpendicularVector(axisObj.direction), axisObj.direction)
    });
    const axisLength = boxResult.maxCorner[2] - boxResult.minCorner[2];

    // Position origin at one end of the axis
    axisObj.origin -= (definition.oppositeOrigin ? -(axisLength / 2) : (axisLength / 2)) * axisObj.direction;

    // Flip direction based on combined toggles
    axisObj.direction = (definition.oppositeDirection != definition.oppositeOrigin) ? -axisObj.direction : axisObj.direction;

    var localCoordSys = coordSystem(axisObj.origin, perpendicularVector(axisObj.direction), axisObj.direction);
    localCoordSys = coordSystem(alignCanonically(context, plane(localCoordSys)));

    const numSides = definition.numSides;

    // Circumradius
    var startCircumradius;
    if (definition.startType == StartType.START_ANGLE)
    {
        startCircumradius = circumradiusFromSideLength(definition.sideLength, numSides);
    }
    else
    {
        const startPtWorld = evVertexPoint(context, { "vertex" : definition.startPoint });
        const startPtLocal = fromWorld(localCoordSys, startPtWorld);
        startCircumradius = norm(vector(startPtLocal[0], startPtLocal[1], 0 * meter));
    }

    var endCircumradius = startCircumradius;
    if (definition.endSideLengthToggle && definition.pathType != PathType.TURNS_PITCH &&
        definition.endType == EndType.HEIGHT)
    {
        endCircumradius = circumradiusFromSideLength(definition.endSideLength, numSides);
    }

    // Height
    var height = 0 * meter;
    if (definition.pathType == PathType.TURNS_PITCH)
    {
        height = definition.revolutions * definition.helicalPitch;
    }
    else if (definition.endType == EndType.HEIGHT)
    {
        height = definition.height;
    }
    else
    {
        const endPtWorld = evVertexPoint(context, { "vertex" : definition.endPoint });
        const endPtLocal = fromWorld(localCoordSys, endPtWorld);
        height = abs(endPtLocal[2]);
    }

    return {
        "localCoordSys" : localCoordSys,
        "numSides" : numSides,
        "startCircumradius" : startCircumradius,
        "endCircumradius" : endCircumradius,
        "height" : height,
        "remainingTransform" : remainingTransform
    };
}
```

- [ ] **Step 5: Add the main body function and wire it into the feature**

Add `doPolygonalHelix` function:

```featurescript
// ============ Main Body ============

function doPolygonalHelix(context is Context, id is Id, definition is map)
{
    // Extract axis data based on mode
    var data;
    if (definition.axisType == AxisType.AXIS)
    {
        data = getAxisData(context, id, definition);
    }
    else
    {
        // Surface and Circle modes added in later tasks
        throw regenError("This axis type is not yet supported");
    }

    var height is ValueWithUnits = data.height;
    if (definition.pathType == PathType.TURNS_PITCH)
    {
        height = definition.revolutions * definition.helicalPitch;
    }

    // Compute revolutions
    var revolutions is number;
    if (definition.pathType == PathType.TURNS || definition.pathType == PathType.TURNS_PITCH)
    {
        revolutions = definition.revolutions;
    }
    else
    {
        revolutions = abs(height / definition.helicalPitch);
    }

    // Compute start angle
    var startAngle is ValueWithUnits = 0 * degree;
    if (definition.startType == StartType.START_ANGLE)
    {
        startAngle = definition.startAngle;
    }
    else
    {
        const startPtWorld = evVertexPoint(context, { "vertex" : definition.startPoint });
        const startPtLocal = fromWorld(data.localCoordSys, startPtWorld);
        startAngle = atan2(startPtLocal[1], startPtLocal[0]);
    }

    // Generate points and create spline
    const points = generateHelixPoints(data.localCoordSys, data.numSides,
        data.startCircumradius, data.endCircumradius, height, revolutions,
        startAngle, definition.handedness, definition.cornerRadius, definition.pointsPerTurn);

    opFitSpline(context, id + "spline", { "points" : points });

    transformResultIfNecessary(context, id, data.remainingTransform);
}
```

Then replace the empty feature body `{ }` with:

```featurescript
    {
        doPolygonalHelix(context, id, definition);
    },
```

- [ ] **Step 6: Verify in Feature Studio**

Paste updated file into Feature Studio. Confirm:
- No compile errors
- Switch to Axis mode, select a line/edge as axis
- Set Number of sides = 3, Side length = 50mm, Height = 100mm, Revolutions = 4
- Feature creates a triangular helix spline
- Change Number of sides to 5 — creates a pentagonal helix
- Change Number of sides to 6 — creates a hexagonal helix
- Adjust Corner radius — corners round smoothly
- Toggle CW/CCW — handedness changes

- [ ] **Step 7: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: axis mode end-to-end with N-gon point generation"
```

---

### Task 3: Circle Mode

**Files:**
- Modify: `polygonal-helix.fs`

- [ ] **Step 1: Add circle data extraction function**

Add after `getAxisData`:

```featurescript
function getCircleData(context is Context, id is Id, definition is map) returns map
{
    verifyNoMesh(context, definition, "edge");

    const remainingTransform = getRemainderPatternTransform(context, { "references" : definition.edge });

    var edge;
    try silent
    {
        edge = evCurveDefinition(context, { "edge" : definition.edge, "returnBSplinesAsOther" : true });
    }
    catch
    {
        throw regenError(ErrorStringEnum.HELIX_INPUT_CIRCLE, ["edge"]);
    }

    verify(edge is Circle, ErrorStringEnum.HELIX_INPUT_CIRCLE, { "faultyParameters" : ["edge"] });

    var localCoordSys = edge.coordSystem;
    if (definition.oppositeDirection)
    {
        localCoordSys.zAxis = -localCoordSys.zAxis;
    }

    localCoordSys = coordSystem(alignCanonically(context, plane(localCoordSys)));

    const numSides = definition.numSides;

    // Height
    var height = 0 * meter;
    if (definition.pathType == PathType.TURNS_PITCH)
    {
        height = definition.revolutions * definition.helicalPitch;
    }
    else if (definition.endType == EndType.HEIGHT)
    {
        height = definition.height;
    }
    else
    {
        const endPtWorld = evVertexPoint(context, { "vertex" : definition.endPoint });
        const endPtLocal = fromWorld(localCoordSys, endPtWorld);
        height = abs(endPtLocal[2]);
    }

    return {
        "localCoordSys" : localCoordSys,
        "numSides" : numSides,
        "startCircumradius" : edge.radius,
        "endCircumradius" : edge.radius,
        "height" : height,
        "remainingTransform" : remainingTransform
    };
}
```

- [ ] **Step 2: Wire circle mode into the main body**

In `doPolygonalHelix`, replace the `else` branch:

```featurescript
    else if (definition.axisType == AxisType.CIRCLE)
    {
        data = getCircleData(context, id, definition);
    }
    else
    {
        // Surface mode added in later task
        throw regenError("Surface mode is not yet supported");
    }
```

- [ ] **Step 3: Verify in Feature Studio**

- Switch to Circle mode, select a circular sketch edge
- Set Number of sides = 4, Height = 80mm, Revolutions = 3
- Feature creates a square helix whose circumradius matches the circle
- Toggle opposite direction — helix flips

- [ ] **Step 4: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: add circle mode data extraction"
```

---

### Task 4: Surface Mode — Prism Detection

**Files:**
- Modify: `polygonal-helix.fs`

The most complex task. Given a selected side face of a prism, reconstruct the polygon cross-section.

- [ ] **Step 1: Add surface data extraction function**

Add after `getCircleData`:

```featurescript
function getSurfaceData(context is Context, id is Id, definition is map) returns map
{
    verifyNoMesh(context, definition, "entities");

    const remainingTransform = getRemainderPatternTransform(context, { "references" : definition.entities });

    // Verify the selected face is planar
    try silent
    {
        evPlane(context, { "face" : definition.entities });
    }
    catch
    {
        throw regenError("Select a planar side face of a prism", { "faultyParameters" : ["entities"] });
    }

    // Get the two distinct edge directions of the rectangular side face.
    // One is the prism axis (height), the other is a polygon side (base).
    const faceEdges = evaluateQuery(context, qAdjacent(definition.entities, AdjacencyType.EDGE, EntityType.EDGE));
    verify(size(faceEdges) >= 3, "Select a side face of a prism", { "faultyParameters" : ["entities"] });

    var directions is array = [];
    var dirLengths is array = [];
    for (var e in faceEdges)
    {
        try silent
        {
            const curve = evCurveDefinition(context, { "edge" : e, "returnBSplinesAsOther" : true });
            if (curve is Line)
            {
                const edgeLen = evLength(context, { "entities" : e });
                var isNew = true;
                for (var i = 0; i < size(directions); i += 1)
                {
                    if (abs(dot(directions[i], curve.direction)) > 0.99)
                    {
                        isNew = false;
                    }
                }
                if (isNew)
                {
                    directions = append(directions, curve.direction);
                    dirLengths = append(dirLengths, edgeLen);
                }
            }
        }
    }

    verify(size(directions) == 2, "Select a side face of a prism", { "faultyParameters" : ["entities"] });

    // Determine which direction is the prism axis by checking which one has
    // planar faces with parallel normals (end faces). The axis direction will
    // have exactly 2 such faces (top and bottom).
    const body = qOwnerBody(definition.entities);
    const allFaces = evaluateQuery(context, qOwnedByBody(body, EntityType.FACE));

    var endFaceCounts is array = [0, 0];
    var endFaceSets is array = [[], []];
    for (var di = 0; di < 2; di += 1)
    {
        for (var f in allFaces)
        {
            try silent
            {
                const pl = evPlane(context, { "face" : f });
                if (abs(dot(pl.normal, directions[di])) > 0.99)
                {
                    endFaceCounts[di] = endFaceCounts[di] + 1;
                    endFaceSets[di] = append(endFaceSets[di], f);
                }
            }
        }
    }

    // Pick the direction that yields exactly 2 end faces.
    // Tiebreaker for square prisms (both directions give 2): use the longer edge.
    var axisIndex = -1;
    if (endFaceCounts[0] == 2 && endFaceCounts[1] != 2)
    {
        axisIndex = 0;
    }
    else if (endFaceCounts[1] == 2 && endFaceCounts[0] != 2)
    {
        axisIndex = 1;
    }
    else if (endFaceCounts[0] == 2 && endFaceCounts[1] == 2)
    {
        axisIndex = (dirLengths[0] > dirLengths[1]) ? 0 : 1;
    }

    verify(axisIndex >= 0, "Select a side face of a prism", { "faultyParameters" : ["entities"] });

    const heightDirection = directions[axisIndex];
    const endFaces = endFaceSets[axisIndex];

    const endFace1 = endFaces[0];
    const endFace2 = endFaces[1];

    const endVertices1 = evaluateQuery(context, qAdjacent(endFace1, AdjacencyType.VERTEX, EntityType.VERTEX));
    const endVertices2 = evaluateQuery(context, qAdjacent(endFace2, AdjacencyType.VERTEX, EntityType.VERTEX));

    const numSides = size(endVertices1);
    verify(numSides >= 3, "Select a side face of a prism", { "faultyParameters" : ["entities"] });

    // Compute centroid and circumradius for end face 1
    var centroid1 = vector(0, 0, 0) * meter;
    var vertexPositions1 is array = [];
    for (var v in endVertices1)
    {
        const pt = evVertexPoint(context, { "vertex" : v });
        vertexPositions1 = append(vertexPositions1, pt);
        centroid1 = centroid1 + pt;
    }
    centroid1 = centroid1 / size(endVertices1);

    var startCircumradius = 0 * meter;
    for (var pt in vertexPositions1)
    {
        startCircumradius = startCircumradius + norm(pt - centroid1);
    }
    startCircumradius = startCircumradius / size(vertexPositions1);

    // Compute centroid and circumradius for end face 2 (for tapering)
    var centroid2 = vector(0, 0, 0) * meter;
    var vertexPositions2 is array = [];
    for (var v in endVertices2)
    {
        const pt = evVertexPoint(context, { "vertex" : v });
        vertexPositions2 = append(vertexPositions2, pt);
        centroid2 = centroid2 + pt;
    }
    centroid2 = centroid2 / size(endVertices2);

    var endCircumradius = 0 * meter;
    for (var pt in vertexPositions2)
    {
        endCircumradius = endCircumradius + norm(pt - centroid2);
    }
    endCircumradius = endCircumradius / size(endVertices2);

    // Height = distance between centroids along the height direction
    const height = abs(dot(centroid2 - centroid1, heightDirection));

    // Build coordinate system: origin at centroid closest to the "start" end
    // Determine which centroid is the base (lower along height direction)
    var origin = centroid1;
    var zAxis = heightDirection;
    if (dot(centroid2 - centroid1, heightDirection) < 0 * meter)
    {
        // centroid2 is "below" centroid1 — swap
        origin = centroid2;
        const tempR = startCircumradius;
        startCircumradius = endCircumradius;
        endCircumradius = tempR;
    }

    if (definition.oppositeDirection)
    {
        const tempR = startCircumradius;
        startCircumradius = endCircumradius;
        endCircumradius = tempR;
        origin = origin + height * zAxis; // move to other end BEFORE flipping
        zAxis = -zAxis;
    }

    var localCoordSys = coordSystem(origin, perpendicularVector(zAxis), zAxis);
    localCoordSys = coordSystem(alignCanonically(context, plane(localCoordSys)));

    return {
        "localCoordSys" : localCoordSys,
        "numSides" : numSides,
        "startCircumradius" : startCircumradius,
        "endCircumradius" : endCircumradius,
        "height" : height,
        "remainingTransform" : remainingTransform
    };
}
```

- [ ] **Step 2: Wire surface mode into the main body**

Replace the surface mode placeholder in `doPolygonalHelix`:

```featurescript
    if (definition.axisType == AxisType.SURFACE)
    {
        data = getSurfaceData(context, id, definition);
    }
    else if (definition.axisType == AxisType.AXIS)
    {
        data = getAxisData(context, id, definition);
    }
    else
    {
        data = getCircleData(context, id, definition);
    }
```

- [ ] **Step 3: Verify in Feature Studio**

- Create a triangular prism (sketch equilateral triangle, extrude)
- Switch to Surface mode, select a side face of the prism
- Set Revolutions = 3
- Feature creates a triangular helix matching the prism's cross-section
- Number of sides should be auto-detected (not shown in UI for Surface mode)
- Try with a pentagonal prism — should auto-detect 5 sides
- Try opposite direction toggle

- [ ] **Step 4: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: add surface mode with prism face detection"
```

---

### Task 5: Construction Profiles

**Files:**
- Modify: `polygonal-helix.fs`

Draw construction polygon outlines at start and end of the helix, matching how the standard helix draws construction circles.

- [ ] **Step 1: Add the profile drawing function**

Add after `generateHelixPoints`:

```featurescript
// ============ Construction Profiles ============

function drawPolygonProfile(context is Context, sketchId is Id, localCoordSys is CoordSystem,
    heightOffset is ValueWithUnits, circumradius is ValueWithUnits, numSides is number,
    startAngle is ValueWithUnits, handedness is Direction)
{
    const sign = (handedness == Direction.CW) ? -1 : 1;

    const profileOrigin = toWorld(localCoordSys, vector(0 * meter, 0 * meter, heightOffset));
    const profilePlane = plane(profileOrigin, localCoordSys.zAxis, localCoordSys.xAxis);

    // Compute vertex positions in 2D sketch coordinates
    var sketchVertices is array = [];
    for (var vi = 0; vi < numSides; vi += 1)
    {
        const angle = startAngle + sign * vi * (360 / numSides) * degree;
        sketchVertices = append(sketchVertices, vector(circumradius * cos(angle), circumradius * sin(angle)));
    }

    startFeature(context, sketchId);
    const sketch = newSketchOnPlane(context, sketchId, { "sketchPlane" : profilePlane });

    for (var vi = 0; vi < numSides; vi += 1)
    {
        const nextVi = (vi + 1) % numSides;
        skLineSegment(sketch, "edge" ~ vi, {
                "start" : sketchVertices[vi],
                "end" : sketchVertices[nextVi],
                "construction" : true
        });
    }

    skSolve(sketch);
    addDebugEntities(context, qCreatedBy(sketchId), DebugColor.MAGENTA);
    abortFeature(context, sketchId);
}
```

- [ ] **Step 2: Wire construction profiles into the main body**

Add before the `transformResultIfNecessary` call in `doPolygonalHelix`:

```featurescript
    // Construction profiles
    if (definition.showStartEndProfiles && isTopLevelId(id))
    {
        // Compute start angle (same logic as above — extract to avoid duplication)
        drawPolygonProfile(context, id + "startProfile", data.localCoordSys,
            0 * meter, data.startCircumradius, data.numSides, startAngle, definition.handedness);
        drawPolygonProfile(context, id + "endProfile", data.localCoordSys,
            height, data.endCircumradius, data.numSides, startAngle, definition.handedness);
    }
```

- [ ] **Step 3: Verify in Feature Studio**

- Create a polygonal helix (any mode)
- Toggle "Show start and end profiles" on
- Magenta construction polygons should appear at the base and top of the helix
- The polygon shape should match the helix cross-section
- With tapering (Axis mode + end side length), the top polygon should be smaller/larger

- [ ] **Step 4: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: add construction polygon profiles at start and end"
```

---

### Task 6: Manipulators

**Files:**
- Modify: `polygonal-helix.fs`

Add interactive manipulators matching the standard helix: a height drag handle and a direction flip arrow.

- [ ] **Step 1: Add manipulator logic to the main body**

In `doPolygonalHelix`, add manipulator creation. Insert after the data extraction switch but before the height override:

```featurescript
    // Manipulators
    if (definition.axisType == AxisType.SURFACE)
    {
        // Direction flip arrow at midpoint
        const manipBase = toWorld(data.localCoordSys, vector(0 * meter, 0 * meter, data.height / 2));
        addManipulators(context, id, {
                (POLY_DIRECTION_MANIPULATOR) : flipManipulator({
                        "base" : manipBase,
                        "direction" : data.localCoordSys.zAxis,
                        "flipped" : definition.oppositeDirection
                })
        });
    }
    else if (definition.endType == EndType.HEIGHT && definition.pathType != PathType.TURNS_PITCH)
    {
        // Height drag handle along axis
        const baseDir = (definition.axisType == AxisType.AXIS && definition.oppositeOrigin)
            ? -data.localCoordSys.zAxis : data.localCoordSys.zAxis;
        const offset = definition.oppositeDirection ? -definition.height : definition.height;
        addManipulators(context, id, {
                (POLY_HEIGHT_MANIPULATOR) : linearManipulator({
                        "base" : data.localCoordSys.origin,
                        "direction" : baseDir,
                        "offset" : offset,
                        "primaryParameterId" : "height"
                })
        });
    }
```

- [ ] **Step 2: Implement the manipulator change function**

Replace the stub `polyHelixManipulatorChange`:

```featurescript
export function polyHelixManipulatorChange(context is Context, definition is map, manipulators is map) returns map
{
    if (manipulators[POLY_HEIGHT_MANIPULATOR] is map)
    {
        const newOffset = manipulators[POLY_HEIGHT_MANIPULATOR].offset;
        definition.oppositeDirection = newOffset < 0 * meter;
        definition.height = abs(newOffset);
    }

    if (manipulators[POLY_DIRECTION_MANIPULATOR] is map)
    {
        definition.oppositeDirection = manipulators[POLY_DIRECTION_MANIPULATOR].flipped;
    }

    return definition;
}
```

- [ ] **Step 3: Verify in Feature Studio**

- Axis mode with Height end condition: a blue arrow manipulator should appear along the axis. Drag it to change height. Drag past zero to flip direction.
- Surface mode: a flip arrow should appear at the midpoint. Click to toggle direction.
- TURNS_PITCH mode: no height manipulator (height is computed, not user-set)

- [ ] **Step 4: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: add height and direction manipulators"
```

---

### Task 7: Editing Logic (Preselection)

**Files:**
- Modify: `polygonal-helix.fs`

When the user pre-selects geometry before opening the feature dialog, auto-detect the appropriate axis type.

- [ ] **Step 1: Implement the editing logic function**

Replace the stub `polyHelixEditingLogic`:

```featurescript
export function polyHelixEditingLogic(context is Context, id is Id, oldDefinition is map, definition is map) returns map
{
    // Only run on initial preselection (dialog just opened)
    if (oldDefinition == {})
    {
        const faces = qEntityFilter(definition.initEntities, EntityType.FACE);
        const lines = qGeometry(definition.initEntities, GeometryType.LINE);
        const mates = qBodyType(definition.initEntities, BodyType.MATE_CONNECTOR);
        const circles = qGeometry(definition.initEntities, GeometryType.CIRCLE);
        const arcs = qGeometry(definition.initEntities, GeometryType.ARC);
        const circularEdges = qUnion([circles, arcs]);

        if (evaluateQueryCount(context, faces) == 1)
        {
            definition.axisType = AxisType.SURFACE;
            definition.entities = faces;
        }
        else if (evaluateQueryCount(context, circularEdges) == 1)
        {
            definition.axisType = AxisType.CIRCLE;
            definition.edge = circularEdges;
        }
        else if (evaluateQueryCount(context, lines) == 1)
        {
            definition.axisType = AxisType.AXIS;
            definition.axis = lines;
        }
        else if (evaluateQueryCount(context, mates) == 1)
        {
            definition.axisType = AxisType.AXIS;
            definition.axis = mates;
        }

        definition.initEntities = qNothing();
    }

    return definition;
}
```

- [ ] **Step 2: Verify in Feature Studio**

- Select a line edge in the viewport, then insert the Polygonal Helix feature — should auto-switch to Axis mode with the line pre-filled
- Select a circular sketch edge, then insert — should auto-switch to Circle mode
- Select a planar face, then insert — should auto-switch to Surface mode

- [ ] **Step 3: Commit**

```bash
git add polygonal-helix.fs
git commit -m "feat: add preselection editing logic"
```

---

### Task 8: Cleanup and Final Verification

**Files:**
- Modify: `polygonal-helix.fs`
- Delete: `triangular-helix.fs`

- [ ] **Step 1: Refactor duplicate start angle computation**

The start angle is computed in both `getAxisData` (for circumradius from START_POINT) and in `doPolygonalHelix`. Extract it so it's computed once. In `doPolygonalHelix`, move the start angle computation to right after data extraction and before it's used:

```featurescript
    // Compute start angle
    var startAngle is ValueWithUnits = 0 * degree;
    if (definition.startType == StartType.START_ANGLE)
    {
        startAngle = definition.startAngle;
    }
    else if (definition.axisType != AxisType.SURFACE)
    {
        const startPtWorld = evVertexPoint(context, { "vertex" : definition.startPoint });
        const startPtLocal = fromWorld(data.localCoordSys, startPtWorld);
        startAngle = atan2(startPtLocal[1], startPtLocal[0]);
    }
```

No change needed — this already exists. Just verify it handles Surface mode gracefully (Surface mode always uses START_ANGLE since there's no vertex to pick relative to the prism).

- [ ] **Step 2: Remove `triangular-helix.fs`**

```bash
rm triangular-helix.fs
```

- [ ] **Step 3: Full end-to-end verification in Feature Studio**

Test matrix — verify each combination works:

| Axis Type | Path Type | Start | End | Sides | Corner Radius |
|-----------|-----------|-------|-----|-------|---------------|
| Axis | Turns | Angle | Height | 3 | 0 |
| Axis | Turns | Angle | Height | 3 | 5mm |
| Axis | Turns | Angle | Height | 5 | 5mm |
| Axis | Pitch | Angle | Height | 6 | 0 |
| Axis | Turns+Pitch | Angle | — | 4 | 3mm |
| Axis | Turns | Point | Height | 3 | 5mm |
| Axis | Turns | Angle | End point | 4 | 0 |
| Axis | Turns | Angle | Height | 3 | 5mm (with end side length 20mm) |
| Circle | Turns | Angle | Height | 3 | 5mm |
| Circle | Pitch | Angle | Height | 8 | 0 |
| Surface | Turns | Angle | — | auto | 5mm |
| Surface | Pitch | Angle | — | auto | 0 |

For each: verify the spline generates without errors, polygon shape is correct, corner rounding works, construction profiles display correctly.

- [ ] **Step 4: Commit**

```bash
git add -A
git commit -m "feat: complete polygonal helix feature, remove old triangular helix"
```
