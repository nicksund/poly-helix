# Polygonal Helix Feature Design

Refactor the existing Triangular Helix FeatureScript into a generalized Polygonal Helix that supports any regular N-gon cross-section, matching the standard OnShape helix UI as closely as possible.

## Context

The existing `triangular-helix.fs` generates a helical spline along a triangular cross-section path using hardcoded Z-axis orientation and simple parameters (side length, height, turns, points per turn, corner radius). This refactor:

1. Generalizes from triangle to any regular polygon (3+ sides)
2. Adopts the standard helix UI structure (axis type selection, path types, start/end conditions, manipulators, preselection logic)
3. Adds Surface mode that detects polygon shape from a prism's side face

## UI Parameters

Precondition structure matches standard helix ordering, with polygon additions. Parameters are listed in display order.

### Axis Type & Entity Selection

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| Helix axis type | Always | `AxisType` enum (horizontal) | `Surface \| Axis \| Circle` |
| Prism side face | Surface mode | Query (1 face) | Filter: `EntityType.FACE && GeometryType.PLANE`. Side face of a prism. |
| Helix axis | Axis mode | Query (1 entity) | Filter: `ALLOWS_AXIS`. Line, edge, or mate connector. |
| Circular edge | Circle mode | Query (1 edge) | Filter: `CIRCLE \| ARC` |
| Number of sides | Axis or Circle mode | Integer | Min 3, default 3. Hidden for Surface (auto-detected). |

### Path & Direction

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| Input type | Always | `PathType` enum | `Turns \| Pitch \| Turns and Pitch` |
| Opposite direction | Always | Boolean (flip toggle) | `UIHint.OPPOSITE_DIRECTION` |

### Start Condition

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| Start condition | Always | `StartType` enum | `Start angle \| Start point` |
| Opposite origin | Axis mode only | Boolean (flip toggle) | `UIHint.OPPOSITE_DIRECTION` |
| Start angle | Start angle selected | Angle | `ANGLE_360_ZERO_DEFAULT_BOUNDS` |
| Side length | Axis + Start angle | Length | Defines polygon size. Default 50mm. |
| Start point | Start point selected | Query (1 vertex) | `UIHint.PREVENT_CREATING_NEW_MATE_CONNECTORS` |

### End Condition

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| End condition | Not Turns+Pitch | `EndType` enum | `Height \| End point` |
| Height | Non-Surface + Height end | Length | `NONNEGATIVE_LENGTH_BOUNDS` |
| End side length (toggle) | Axis + Height end | Boolean | Enables tapering |
| End side length (value) | Toggle enabled | Length | Different polygon size at top |
| End point | End point selected | Query (1 vertex) | `UIHint.PREVENT_CREATING_NEW_MATE_CONNECTORS` |

### Revolutions & Pitch

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| Target revolutions | Turns or Turns+Pitch | Real | Bounds: `[1e-5, 4, 1000]` |
| Target pitch | Pitch or Turns+Pitch | Length | `NONNEGATIVE_LENGTH_BOUNDS` |

### Handedness & Polygon Parameters

| Parameter | When Shown | Type | Notes |
|---|---|---|---|
| Handedness | Always | `Direction` enum | `CW \| CCW` |
| Corner radius | Always | Length | Default 5mm. Clamped to inradius. |
| Points per turn | Always | Integer | Bounds: `[12, 90, 720]` |
| Show start and end profiles | Always | Boolean | Construction polygons |

### Defaults

```
axisType: AxisType.AXIS
pathType: PathType.TURNS
startType: StartType.START_ANGLE
endType: EndType.HEIGHT
handedness: Direction.CW
numSides: 3
oppositeDirection: false
oppositeOrigin: false
endSideLengthToggle: false
showStartEndProfiles: false
```

## Architecture

### Internal Data Structure

Both input modes converge on the same internal representation:

```
PolygonHelixData {
    localCoordSys       -- CoordSystem: origin at base, Z along axis
    numSides             -- number: polygon side count
    startCircumradius    -- ValueWithUnits: circumradius at base
    endCircumradius      -- ValueWithUnits: circumradius at top
    height               -- ValueWithUnits: total height along axis
    remainingTransform   -- Transform: for pattern support
}
```

### Data Flow

```
Surface mode                        Axis / Circle mode
     |                                   |
  Select side face                  Select axis/circle
     |                              + numSides, sideLength
  Walk adjacent faces                    |
  to find end faces              Compute mathematically:
  Extract: N, circumradius,      R = sideLength / (2*sin(pi/N))
  height, coord system                   |
     |                                   |
     +-------> PolygonHelixData <--------+
                    |
             Compute revolutions & height
             from pathType + endType
                    |
             Generate N-gon helix points
             (generalized edge traversal
              with corner rounding)
                    |
             opFitSpline -> 3D spline curve
                    |
             Optional: construction polygons
             at start/end via debug sketches
```

### Surface Mode: Prism Detection

The most complex data extraction path. Given a selected side face of a prism:

1. Get the face's edges. Identify "height edges" (two parallel edges connecting end faces) -- their direction is the prism axis.
2. Get the body owning the face. Find end faces: planar faces whose normals are parallel to the prism axis.
3. Extract polygon vertices from one end face's edge loop. Count vertices to get N.
4. Compute circumradius from vertex distances to the centroid of the end face.
5. For tapering: compare circumradii at both end faces. If they differ, the prism is tapered (frustum).
6. Build coordinate system: origin at the base end face centroid, Z along the prism axis, X canonically aligned.

Error if the selected face doesn't belong to a recognizable prism (non-planar side faces, no identifiable end faces, irregular polygon).

### Axis Mode

1. Extract axis from `evAxis`. Compute bounding box for axis length.
2. Position origin at one end, apply `oppositeOrigin` / `oppositeDirection` flips (same logic as standard helix).
3. Circumradius:
   - START_ANGLE: from side length parameter: `R = sideLength / (2 * sin(pi/N))`.
   - START_POINT: from the start point's distance to the axis: `R = norm(startPtLocal.xy)`. Side length is derived.
4. End circumradius: if `endSideLengthToggle`, compute from `endSideLength`; otherwise same as start.
5. Height from end condition (HEIGHT parameter, END_POINT vertex, or `revolutions * pitch` for TURNS_PITCH).
6. Canonically align coordinate system via `alignCanonically`.

### Circle Mode

1. Extract circle from `evCurveDefinition`. Verify `Circle` type.
2. Circumradius = circle radius. Both start and end circumradius equal (no tapering in circle mode).
3. Height from end condition.
4. Coordinate system from circle's `coordSystem`, apply `oppositeDirection`, canonically align.

## Point Generation Algorithm

Generalized from the existing triangular helix code. Supports any N-gon.

### Vertex Computation

For N sides, circumradius R, start angle A, and handedness sign S (+1 for CCW, -1 for CW):

```
vertexDir[i] = vector(cos(A + S * i * 360/N degrees), sin(A + S * i * 360/N degrees))
vertex[i] = vertexDir[i] * R
```

### Per-Point Computation

For each sample point `i` from 0 to `totalPoints`:

1. Revolution parameter: `t = revolutions * i / totalPoints`
2. Fraction within current turn: `frac = t - floor(t)` (special-case last point)
3. Height fraction: `hFrac = i / totalPoints`
4. Interpolated circumradius: `R = startR + (endR - startR) * hFrac`
5. Scale vertex directions by current R to get vertices at this height
6. Map `frac` to position on polygon perimeter (see edge traversal below)
7. Z coordinate: `height * hFrac`
8. Transform local (x, y, z) to world via `toWorld(localCoordSys, ...)`

### Edge Traversal with Corner Rounding

Maps a fraction `frac` in [0, 1) to a 2D position on the N-gon perimeter:

1. `edgeParam = frac * N` (N edges instead of hardcoded 3)
2. `edgeIndex = floor(edgeParam)`, `edgeFrac = edgeParam - edgeIndex`
3. Get vertices `v0 = vertices[edgeIndex]`, `v1 = vertices[(edgeIndex+1) % N]`

Corner rounding (if cornerRadius > 0):
- `cornerFrac = cornerRadius / sideLength`, clamped to 0.5
- If `edgeFrac < cornerFrac`: entering corner, cosine blend from previous edge
- If `edgeFrac > 1 - cornerFrac`: exiting corner, cosine blend to next edge
- Otherwise: linear interpolation along straight portion

### Formulas

- Side length from circumradius: `s = 2 * R * sin(pi/N)`
- Circumradius from side length: `R = s / (2 * sin(pi/N))`
- Max corner radius (inradius): `R * cos(pi/N)`

## Manipulators

- **Height manipulator**: Linear manipulator along axis. Shown for Axis/Circle modes with HEIGHT end condition (not TURNS_PITCH). Same behavior as standard helix.
- **Direction manipulator**: Flip manipulator at midpoint of helix. Shown for Surface mode. Same behavior as standard helix.

## Editing Logic (Preselection)

When the feature dialog opens with pre-selected entities:

- Planar face selected -> Surface mode, assign to face selector
- Circle/arc edge selected -> Circle mode, assign to edge selector
- Line edge selected -> Axis mode, assign to axis selector
- Mate connector selected -> Axis mode, assign to axis selector

Same logic as standard helix's `helixEditingLogic`, adapted for our face filter.

## Construction Profiles

When "Show start and end profiles" is enabled and the feature is a top-level ID:

1. Create temporary sketch on plane perpendicular to axis at start/end height
2. Draw N line segments forming the polygon as construction lines
3. Show as debug entities (magenta, matching standard helix)
4. Abort the sketch feature (non-persistent, display only)

## Error Handling

- Surface mode: "Select a side face of a prism" if face isn't part of a recognizable prism
- Surface mode: "Irregular polygon detected" if side lengths vary significantly
- Axis/Circle mode: standard errors for invalid selections (reuse `ErrorStringEnum.HELIX_INPUT_AXIS`, `HELIX_INPUT_CIRCLE`)
- Zero circumradius at both ends: "Both ends have zero size"
- Corner radius auto-clamped per point (no error, just clamped to inradius at current height)

## What We Skip from Standard Helix

Not applicable or low value for this feature:

- `PRE_V1998` legacy code path
- `adjustAngle` version-specific angle normalization
- `enforceDirectionTowardsConeApex` (we handle tapering with simple linear interpolation)
- Computed revolutions rounding / flip rounding for END_POINT (complex rounding UI for fractional turns)
- `verifyNoSheetMetalFlatQuery` (not relevant for prism faces)

## File Structure

Single file: `polygonal-helix.fs` replacing `triangular-helix.fs`.

Approximate structure:
1. Imports and constants (~30 lines)
2. Feature definition with precondition (~120 lines)
3. `doPolygonalHelix` main body (~50 lines)
4. Axis data extraction: `getSurfaceData`, `getAxisData`, `getCircleData` (~150 lines)
5. Parameter computation: `computeRevolutions`, `getStartAngle` (~30 lines)
6. Point generation: `generateHelixPoints`, `getPolygonPosition` (~100 lines)
7. Construction profiles: `drawPolygonProfile` (~30 lines)
8. Manipulator change function (~20 lines)
9. Editing logic function (~30 lines)

Total: ~560 lines estimated.
