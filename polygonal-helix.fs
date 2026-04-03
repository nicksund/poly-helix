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
