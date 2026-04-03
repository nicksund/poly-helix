FeatureScript 2260;
import(path : "onshape/std/common.fs", version : "2260.0");

annotation { "Feature Type Name" : "Triangular Helix" }
export const triangularHelix = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Side Length" }
        isLength(definition.sideLength, { (millimeter) : [10, 50, 500] } as LengthBoundSpec);

        annotation { "Name" : "Height" }
        isLength(definition.height, { (millimeter) : [10, 100, 1000] } as LengthBoundSpec);

        annotation { "Name" : "Number of Turns" }
        isInteger(definition.turns, { (unitless) : [1, 3, 50] } as IntegerBoundSpec);

        annotation { "Name" : "Points Per Turn" }
        isInteger(definition.pointsPerTurn, { (unitless) : [30, 90, 360] } as IntegerBoundSpec);

        annotation { "Name" : "Corner Radius" }
        isLength(definition.cornerRadius, { (millimeter) : [0, 5, 100] } as LengthBoundSpec);
    }
    {
        var sideLength = definition.sideLength;
        var height = definition.height;
        var turns = definition.turns;
        var ppt = definition.pointsPerTurn;
        var cr = definition.cornerRadius;

        // Circumradius of equilateral triangle
        var R = sideLength / sqrt(3);

        // Clamp corner radius to maximum (fillets touching)
        var maxCR = sideLength / (2 * sqrt(3));
        if (cr > maxCR)
        {
            cr = maxCR;
        }

        // Triangle vertices (equilateral, centered at origin, top vertex up)
        var vx = [R * cos(90 * degree), R * cos(210 * degree), R * cos(330 * degree)];
        var vy = [R * sin(90 * degree), R * sin(210 * degree), R * sin(330 * degree)];

        var totalPoints = turns * ppt;
        var points = [];

        if (cr > 0 * millimeter)
        {
            // ============================================================
            // ROUNDED CORNERS — circular fillet arcs at each vertex
            // ============================================================

            // For an equilateral triangle (interior angle 60°):
            //   tangentDist = cr / tan(30°) = cr * sqrt(3)
            //   Arc center is along the angle bisector (toward centroid)
            //   Arc sweep = 120° (exterior angle) counterclockwise
            var tangentDist = cr * sqrt(3);

            // Precompute tangent points, arc centers, arc start angles per vertex
            var tinX = [];
            var tinY = [];
            var toutX = [];
            var toutY = [];
            var ctrX = [];
            var ctrY = [];
            var arcStartAngle = [];

            for (var vi = 0; vi < 3; vi += 1)
            {
                var prev = (vi + 2) % 3;
                var next = (vi + 1) % 3;

                // Unit direction from vertex vi toward previous vertex
                var dpx = vx[prev] - vx[vi];
                var dpy = vy[prev] - vy[vi];
                var dLen = sqrt(dpx * dpx + dpy * dpy);
                var upx = dpx / dLen;
                var upy = dpy / dLen;

                // Unit direction from vertex vi toward next vertex
                var dnx = vx[next] - vx[vi];
                var dny = vy[next] - vy[vi];
                dLen = sqrt(dnx * dnx + dny * dny);
                var unx = dnx / dLen;
                var uny = dny / dLen;

                // Tangent point on the incoming edge (from prev toward vi)
                var tix = vx[vi] + upx * tangentDist;
                var tiy = vy[vi] + upy * tangentDist;

                // Tangent point on the outgoing edge (from vi toward next)
                var tox = vx[vi] + unx * tangentDist;
                var toy = vy[vi] + uny * tangentDist;

                // Arc center: vertex pulled toward centroid (origin)
                var cx = vx[vi] * (1 - 2 * cr / R);
                var cy = vy[vi] * (1 - 2 * cr / R);

                tinX = append(tinX, tix);
                tinY = append(tinY, tiy);
                toutX = append(toutX, tox);
                toutY = append(toutY, toy);
                ctrX = append(ctrX, cx);
                ctrY = append(ctrY, cy);

                // Start angle: direction from arc center to incoming tangent point
                arcStartAngle = append(arcStartAngle, atan2(tiy - cy, tix - cx));
            }

            // Segment lengths for one turn
            // Path order: straight0, arc@V1, straight1, arc@V2, straight2, arc@V0
            var straightLen = sideLength - 2 * tangentDist;
            var arcLen = cr * 2 * PI / 3; // radius * 120° in radians
            var totalLen = 3 * straightLen + 3 * arcLen;

            // Cumulative segment boundaries (7 values for 6 segments)
            var cumLen = [
                0 * millimeter,
                straightLen,
                straightLen + arcLen,
                2 * straightLen + arcLen,
                2 * straightLen + 2 * arcLen,
                3 * straightLen + 2 * arcLen,
                totalLen
            ];

            for (var i = 0; i <= totalPoints; i += 1)
            {
                var t = i * 1.0 / ppt;
                var frac = t - floor(t);
                if (i == totalPoints)
                {
                    frac = 0;
                }

                var dist = frac * totalLen;

                // Determine which of the 6 segments this point falls in
                var seg = 5;
                if (dist < cumLen[1])
                {
                    seg = 0;
                }
                else if (dist < cumLen[2])
                {
                    seg = 1;
                }
                else if (dist < cumLen[3])
                {
                    seg = 2;
                }
                else if (dist < cumLen[4])
                {
                    seg = 3;
                }
                else if (dist < cumLen[5])
                {
                    seg = 4;
                }

                var segLen = cumLen[seg + 1] - cumLen[seg];
                var localT = 0;
                if (segLen > 0 * millimeter)
                {
                    localT = (dist - cumLen[seg]) / segLen;
                }

                var px = 0 * millimeter;
                var py = 0 * millimeter;

                if (seg == 0 || seg == 2 || seg == 4)
                {
                    // Straight segment along a triangle edge
                    var edgeIdx = 0;
                    if (seg == 2)
                    {
                        edgeIdx = 1;
                    }
                    else if (seg == 4)
                    {
                        edgeIdx = 2;
                    }
                    var nextVert = (edgeIdx + 1) % 3;

                    // Interpolate from T_out of start vertex to T_in of end vertex
                    px = toutX[edgeIdx] + (tinX[nextVert] - toutX[edgeIdx]) * localT;
                    py = toutY[edgeIdx] + (tinY[nextVert] - toutY[edgeIdx]) * localT;
                }
                else
                {
                    // Circular arc at a vertex
                    var vertIdx = 0;
                    if (seg == 1)
                    {
                        vertIdx = 1;
                    }
                    else if (seg == 3)
                    {
                        vertIdx = 2;
                    }
                    // seg == 5 → vertIdx = 0

                    var angle = arcStartAngle[vertIdx] + localT * 120 * degree;
                    px = ctrX[vertIdx] + cr * cos(angle);
                    py = ctrY[vertIdx] + cr * sin(angle);
                }

                var pz = i * height / totalPoints;
                points = append(points, vector(px, py, pz));
            }

            // Create smooth spline through rounded points
            opFitSpline(context, id + "spline", {
                    "points" : points
            });
        }
        else
        {
            // ============================================================
            // SHARP CORNERS — degree-1 B-spline (true polyline, no rounding)
            // ============================================================

            // Only the triangle vertices are needed (3 per turn + 1 closing point)
            var totalCorners = turns * 3;
            var cornerPoints = [];
            for (var i = 0; i <= totalCorners; i += 1)
            {
                var vi = i % 3;
                var pz = i * height / totalCorners;
                cornerPoints = append(cornerPoints, vector(vx[vi], vy[vi], pz));
            }

            // Create straight line segments between consecutive corners
            for (var i = 0; i < totalCorners; i += 1)
            {
                opFitSpline(context, id + ("edge" ~ i), {
                        "points" : [cornerPoints[i], cornerPoints[i + 1]]
                });
            }
        }
    });
