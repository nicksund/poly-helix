FeatureScript 2260;
import(path : "onshape/std/common.fs", version : "2260.0");
export import(path : "onshape/std/helix.fs", version : "2260.0");

// ============ Constants ============

const POLY_HELIX_TURN_BOUNDS =
{
    (unitless) : [1e-5, 4, 1000]
} as RealBoundSpec;

const POLY_CORNER_RADIUS_BOUNDS =
{
    (millimeter) : [0, 0, 100]
} as LengthBoundSpec;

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
                annotation { "Name" : "Start radius" }
                isLength(definition.startRadius, NONNEGATIVE_ZERO_INCLUSIVE_LENGTH_BOUNDS);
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
                    annotation { "Name" : "End radius" }
                    definition.endRadToggle is boolean;

                    if (definition.endRadToggle)
                    {
                        annotation { "Name" : "End radius" }
                        isLength(definition.endRadius, NONNEGATIVE_ZERO_INCLUSIVE_LENGTH_BOUNDS);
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

        annotation { "Name" : "Show start and end profiles" }
        definition.showStartEndProfiles is boolean;
    }
    {
        doPolygonalHelix(context, id, definition);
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
        endRadToggle : false,
        showStartEndProfiles : false
    });

// ============ Manipulator Change ============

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

// ============ Editing Logic ============

export function polyHelixEditingLogic(context is Context, id is Id, oldDefinition is map, definition is map) returns map
{
    if (oldDefinition == {})
    {
        const faces = qEntityFilter(definition.initEntities, EntityType.FACE);
        const lines = qGeometry(definition.initEntities, GeometryType.LINE);
        const mates = qBodyType(definition.initEntities, BodyType.MATE_CONNECTOR);
        const circles = qGeometry(definition.initEntities, GeometryType.CIRCLE);
        const arcs = qGeometry(definition.initEntities, GeometryType.ARC);
        const circularEdges = qUnion([circles, arcs]);

        if (size(evaluateQuery(context, faces)) == 1)
        {
            definition.axisType = AxisType.SURFACE;
            definition.entities = faces;
        }
        else if (size(evaluateQuery(context, circularEdges)) == 1)
        {
            definition.axisType = AxisType.CIRCLE;
            definition.edge = circularEdges;
        }
        else if (size(evaluateQuery(context, lines)) == 1)
        {
            definition.axisType = AxisType.AXIS;
            definition.axis = lines;
        }
        else if (size(evaluateQuery(context, mates)) == 1)
        {
            definition.axisType = AxisType.AXIS;
            definition.axis = mates;
        }

        definition.initEntities = qNothing();
    }

    return definition;
}

// ============ Main Body ============

function doPolygonalHelix(context is Context, id is Id, definition is map)
{
    var data;
    if (definition.axisType == AxisType.SURFACE)
    {
        data = getSurfaceData(context, id, definition);
    }
    else if (definition.axisType == AxisType.AXIS)
    {
        data = getAxisData(context, id, definition);
    }
    else if (definition.axisType == AxisType.CIRCLE)
    {
        data = getCircleData(context, id, definition);
    }
    else
    {
        throw regenError("Unsupported axis type");
    }

    // Manipulators
    if (definition.axisType == AxisType.SURFACE)
    {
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
        const offset = definition.oppositeDirection ? -definition.height : definition.height;
        addManipulators(context, id, {
                (POLY_HEIGHT_MANIPULATOR) : linearManipulator({
                        "base" : data.localCoordSys.origin,
                        "direction" : data.localCoordSys.zAxis,
                        "offset" : offset,
                        "primaryParameterId" : "height"
                })
        });
    }

    var height is ValueWithUnits = data.height;
    if (definition.pathType == PathType.TURNS_PITCH)
    {
        height = definition.revolutions * definition.helicalPitch;
    }

    var revolutions is number = 0;
    if (definition.pathType == PathType.TURNS || definition.pathType == PathType.TURNS_PITCH)
    {
        revolutions = definition.revolutions;
    }
    else
    {
        revolutions = abs(height / definition.helicalPitch);
    }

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

    // Generate exact polygon helix geometry
    generatePolygonalHelix(context, id, data.localCoordSys, data.numSides,
        data.startCircumradius, data.endCircumradius, height, revolutions,
        startAngle, definition.handedness, definition.cornerRadius);

    // Construction profiles
    if (definition.showStartEndProfiles && isTopLevelId(id))
    {
        drawPolygonProfile(context, id + "startProfile", data.localCoordSys,
            0 * meter, data.startCircumradius, data.numSides, startAngle, definition.handedness);
        drawPolygonProfile(context, id + "endProfile", data.localCoordSys,
            height, data.endCircumradius, data.numSides, startAngle, definition.handedness);
    }

    transformResultIfNecessary(context, id, data.remainingTransform);
}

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

    axisObj.origin -= (definition.oppositeOrigin ? -(axisLength / 2) : (axisLength / 2)) * axisObj.direction;
    axisObj.direction = (definition.oppositeDirection != definition.oppositeOrigin) ? -axisObj.direction : axisObj.direction;

    var localCoordSys = coordSystem(axisObj.origin, perpendicularVector(axisObj.direction), axisObj.direction);
    localCoordSys = coordSystem(alignCanonically(context, plane(localCoordSys)));

    const numSides = definition.numSides;

    // Circumradius (now directly from "Start radius" parameter)
    var startCircumradius = 0 * meter;
    if (definition.startType == StartType.START_ANGLE)
    {
        startCircumradius = definition.startRadius;
    }
    else
    {
        const startPtWorld = evVertexPoint(context, { "vertex" : definition.startPoint });
        const startPtLocal = fromWorld(localCoordSys, startPtWorld);
        startCircumradius = norm(vector(startPtLocal[0], startPtLocal[1], 0 * meter));
    }

    var endCircumradius = startCircumradius;
    if (definition.endRadToggle && definition.pathType != PathType.TURNS_PITCH &&
        definition.endType == EndType.HEIGHT)
    {
        endCircumradius = definition.endRadius;
    }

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

// ============ Circle Data Extraction ============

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

// ============ Surface Data Extraction ============

function getSurfaceData(context is Context, id is Id, definition is map) returns map
{
    verifyNoMesh(context, definition, "entities");

    const remainingTransform = getRemainderPatternTransform(context, { "references" : definition.entities });

    try silent
    {
        evPlane(context, { "face" : definition.entities });
    }
    catch
    {
        throw regenError("Select a planar side face of a prism", { "faultyParameters" : ["entities"] });
    }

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
    startCircumradius = startCircumradius / size(endVertices1);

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

    const height = abs(dot(centroid2 - centroid1, heightDirection));

    var origin = centroid1;
    var zAxis = heightDirection;
    if (dot(centroid2 - centroid1, heightDirection) < 0 * meter)
    {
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
        origin = origin + height * zAxis;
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

// ============ Polygon Helix Generation ============

// Generates exact polygonal helix geometry using line segments for edges
// and rational quadratic B-spline arcs (exact circular arcs) for filleted corners.
function generatePolygonalHelix(context is Context, id is Id, localCoordSys is CoordSystem,
    numSides is number, startCircumradius is ValueWithUnits, endCircumradius is ValueWithUnits,
    height is ValueWithUnits, revolutions is number, startAngle is ValueWithUnits,
    handedness is Direction, cornerRadius is ValueWithUnits)
{
    const sign = (handedness == Direction.CW) ? -1 : 1;
    const totalEdges = round(revolutions * numSides);
    verify(totalEdges >= 1, "Revolutions too small to create geometry");

    const heightPerEdge = height / totalEdges;

    // Precompute vertex unit directions
    var vertexDirs is array = [];
    for (var vi = 0; vi < numSides; vi += 1)
    {
        const angle = startAngle + sign * vi * (360 / numSides) * degree;
        vertexDirs = append(vertexDirs, vector(cos(angle), sin(angle)));
    }

    // Compute all 3D vertex positions along the helix
    var allVertices is array = [];
    for (var i = 0; i <= totalEdges; i += 1)
    {
        const hFrac = i / totalEdges;
        const currentRadius = startCircumradius + (endCircumradius - startCircumradius) * hFrac;
        const vi = i % numSides;
        const dir = vertexDirs[vi];
        const localPt = vector(dir[0] * currentRadius, dir[1] * currentRadius, heightPerEdge * i);
        allVertices = append(allVertices, toWorld(localCoordSys, localPt));
    }

    // Compute effective corner radius (clamped to inradius)
    const maxCR = startCircumradius * cos(PI / numSides * radian);
    const effectiveCR = min(cornerRadius, maxCR);

    if (effectiveCR > 0 * millimeter)
    {
        // Tangent distance along each edge from the vertex to the tangent point
        const halfInterior = (PI / 2 - PI / numSides) * radian;
        const tangentDist = effectiveCR * tan(halfInterior);

        // Weight for the rational quadratic B-spline: cos(half of the arc's sweep angle)
        // The arc sweeps through the exterior angle = 2*PI/N, so half = PI/N
        const arcWeight = cos(PI / numSides * radian);

        var segmentIndex is number = 0;

        for (var i = 0; i < totalEdges; i += 1)
        {
            const v0 = allVertices[i];
            const v1 = allVertices[i + 1];
            const edgeVec = v1 - v0;
            const edgeLen = norm(edgeVec);
            const edgeDir = edgeVec / edgeLen;

            // Tangent points on this edge
            const tOut = v0 + edgeDir * tangentDist;
            const tIn = v1 - edgeDir * tangentDist;

            // Arc at vertex i (between previous edge's tIn and this edge's tOut)
            if (i > 0)
            {
                const vPrev = allVertices[i - 1];
                const prevEdgeVec = v0 - vPrev;
                const prevEdgeDir = prevEdgeVec / norm(prevEdgeVec);
                const prevTIn = v0 - prevEdgeDir * tangentDist;

                // Rational quadratic B-spline: 3 control points [prevTIn, v0, tOut]
                // with weights [1, cos(PI/N), 1] produces an exact circular arc
                opCreateBSplineCurve(context, id + ("arc" ~ segmentIndex), {
                        "bSplineCurve" : bSplineCurve({
                                "degree" : 2,
                                "isPeriodic" : false,
                                "controlPoints" : [prevTIn, v0, tOut],
                                "weights" : [1, arcWeight, 1]
                        })
                });
                segmentIndex += 1;
            }

            // Straight line segment between tangent points
            if (norm(tIn - tOut) > 1e-9 * meter)
            {
                opFitSpline(context, id + ("edge" ~ segmentIndex), {
                        "points" : [tOut, tIn]
                });
                segmentIndex += 1;
            }
        }

        // Final arc at the last vertex
        if (totalEdges > 1)
        {
            const lastIdx = totalEdges;
            const vLast = allVertices[lastIdx];
            const vPrev = allVertices[lastIdx - 1];
            const prevEdgeVec = vLast - vPrev;
            const prevEdgeDir = prevEdgeVec / norm(prevEdgeVec);
            const prevTIn = vLast - prevEdgeDir * tangentDist;

            // Check if there's a next edge to form an arc with
            if (totalEdges >= numSides)
            {
                // Compute the would-be next edge direction to create the final arc
                const nextVI = (lastIdx + 1) % numSides;
                const hFrac = lastIdx / totalEdges;
                const currentRadius = startCircumradius + (endCircumradius - startCircumradius) * hFrac;
                const nextDir = vertexDirs[nextVI];
                const nextLocalPt = vector(nextDir[0] * currentRadius, nextDir[1] * currentRadius, heightPerEdge * (lastIdx + 1));
                const nextWorld = toWorld(localCoordSys, nextLocalPt);
                const nextEdgeVec = nextWorld - vLast;
                const nextEdgeDir = nextEdgeVec / norm(nextEdgeVec);
                const tOut = vLast + nextEdgeDir * tangentDist;

                opCreateBSplineCurve(context, id + ("arc" ~ segmentIndex), {
                        "bSplineCurve" : bSplineCurve({
                                "degree" : 2,
                                "isPeriodic" : false,
                                "controlPoints" : [prevTIn, vLast, tOut],
                                "weights" : [1, arcWeight, 1]
                        })
                });
            }
        }
    }
    else
    {
        // No corner rounding: straight line segments between consecutive vertices
        for (var i = 0; i < totalEdges; i += 1)
        {
            opFitSpline(context, id + ("edge" ~ i), {
                    "points" : [allVertices[i], allVertices[i + 1]]
            });
        }
    }
}

// ============ Construction Profiles ============

function drawPolygonProfile(context is Context, sketchId is Id, localCoordSys is CoordSystem,
    heightOffset is ValueWithUnits, circumradius is ValueWithUnits, numSides is number,
    startAngle is ValueWithUnits, handedness is Direction)
{
    const sign = (handedness == Direction.CW) ? -1 : 1;

    const profileOrigin = toWorld(localCoordSys, vector(0 * meter, 0 * meter, heightOffset));
    const profilePlane = plane(profileOrigin, localCoordSys.zAxis, localCoordSys.xAxis);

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
