// Splits a 3D mesh of tetrahedra, a gear, into parts for parallel computing. Compares the two ways in which
// METIS can split a mesh, and draws the parts pulled away from each other as an SVG image.
//
//   dotnet run [output.svg]
using System.Globalization;
using System.Numerics;
using System.Text;
using Metis;

const int PartCount = 8; // Draw has a colour for up to 8 parts.
string output = args.Length > 0 ? args[0] : "gear.svg";

var (points, tetrahedra) = Gear(teeth: 10, outward: 5, upward: 16);
MetisMesh mesh = MetisMesh.FromElements(points.Length, tetrahedra);
var options = new PartitionOptions { Contiguous = true, Attempts = 10, Seed = 1 };

// Gives every part about as many tetrahedra. Good for work that is done for every tetrahedron, such as
// computing the forces in it. Two tetrahedra are neighbours when they share a face, which has three points.
MeshPartition dual = mesh.PartitionDual(PartCount, commonNodes: 3, options);

// Gives every part about as many points. Good for work that is done for every point, such as solving equations
// with a row for each of them. Two points are neighbours when they are in the same tetrahedron.
MeshPartition nodal = mesh.PartitionNodal(PartCount, options);

// The graphs that METIS made from the mesh. PartitionDual cuts few edges of the first one, which are the faces
// between tetrahedra, and PartitionNodal cuts few edges of the second one, which are the lines between points.
MetisGraph faces = mesh.ToDualGraph(commonNodes: 3), lines = mesh.ToNodalGraph();
Console.WriteLine($"Mesh: {mesh.NodeCount} points, {mesh.ElementCount} tetrahedra, {faces.EdgeCount} shared faces, {lines.EdgeCount} lines");
Console.WriteLine($"{$"{PartCount} parts",-14}  tetrahedra per part  points per part  faces cut  lines cut");
Print("PartitionDual", dual);
Print("PartitionNodal", nodal);

File.WriteAllText(output, Draw(dual));
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

void Print(string name, MeshPartition partition)
{
    string tetrahedraPerPart = Range(partition.GetElementsByPart()), pointsPerPart = Range(partition.GetNodesByPart());
    long facesCut = faces.ComputeEdgeCut(partition.ElementParts), linesCut = lines.ComputeEdgeCut(partition.NodeParts);
    Console.WriteLine($"{name,-14}  {tetrahedraPerPart,19}  {pointsPerPart,15}  {facesCut,9}  {linesCut,9}");
}

static string Range(int[][] parts) => $"{parts.Min(part => part.Length)} to {parts.Max(part => part.Length)}";

// A gear with slanted teeth and a round hole, made of small boxes that are split into six tetrahedra each.
static (Vector3[] Points, int[][] Tetrahedra) Gear(int teeth, int outward, int upward)
{
    int around = 8 * teeth;
    var points = new List<Vector3>();
    var tetrahedra = new List<int[]>();
    for (int up = 0; up <= upward; up++)
    {
        for (int ring = 0; ring <= outward; ring++)
        {
            for (int step = 0; step < around; step++)
            {
                // Move along a straight line from the hole (radius 0.35) to the edge of the gear.
                float turn = MathF.Tau * step / around, height = (float)up / upward;
                float edge = 0.78f + 0.22f * Math.Clamp(0.5f + 1.5f * MathF.Cos(teeth * turn), 0, 1);
                float radius = 0.35f + (edge - 0.35f) * ring / outward;
                float angle = turn + 0.5f * height;
                points.Add(new(radius * MathF.Cos(angle), radius * MathF.Sin(angle), 1.3f * (height - 0.5f)));
            }
        }
    }

    // Each tetrahedron goes from one corner of the box to the opposite one, along three sides of the box. The
    // six orders of those sides fill the box, and the tetrahedra of neighbouring boxes fit together.
    (int Step, int Ring, int Up) s = (1, 0, 0), r = (0, 1, 0), u = (0, 0, 1);
    (int Step, int Ring, int Up)[][] orders = [[s, r, u], [s, u, r], [r, s, u], [r, u, s], [u, s, r], [u, r, s]];
    for (int up = 0; up < upward; up++)
    {
        for (int ring = 0; ring < outward; ring++)
        {
            for (int step = 0; step < around; step++)
            {
                foreach (var order in orders)
                {
                    var corner = (Step: step, Ring: ring, Up: up);
                    var tetrahedron = new List<int> { PointAt(corner) };
                    foreach (var side in order)
                    {
                        corner = (corner.Step + side.Step, corner.Ring + side.Ring, corner.Up + side.Up);
                        tetrahedron.Add(PointAt(corner));
                    }

                    tetrahedra.Add([.. tetrahedron]);
                }
            }
        }
    }

    return ([.. points], [.. tetrahedra]);

    int PointAt((int Step, int Ring, int Up) corner) =>
        (corner.Up * (outward + 1) + corner.Ring) * around + corner.Step % around;
}

string Draw(MeshPartition partition)
{
    // Red, green and blue, to make a colour darker where a face is turned away from the light.
    Vector3[] colors =
    [
        new(37, 125, 224), new(244, 114, 48), new(0, 184, 148), new(242, 166, 0), new(238, 127, 172), new(0, 138, 23),
        new(106, 76, 226), new(236, 70, 71),
    ];
    Vector3 between = new(60, 60, 60);

    // The camera looks down at the gear from the front.
    Vector3 right = Vector3.UnitX, toCamera = Vector3.Normalize(new(0, -1, 0.8f)), up = Vector3.Cross(toCamera, right);
    Vector3 toLight = Vector3.Normalize(new(-0.7f, -0.6f, 1.2f));

    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 1440 800'>");
    svg.AppendLine("<rect width='1440' height='800' fill='#ffffff'/>");
    svg.AppendLine("<g stroke='#ffffff' stroke-width='0.5' stroke-linejoin='round'>");
    DrawParts(centerX: 300, gap: 0);
    DrawParts(centerX: 1010, gap: 0.95f);
    svg.AppendLine("</g>");
    svg.AppendLine("</svg>");
    return svg.ToString();

    void DrawParts(int centerX, float gap)
    {
        // Pull every part away from the middle of the gear.
        Vector3[] shifts = [.. partition.GetElementsByPart().Select(part => gap * Middle(part.SelectMany(t => tetrahedra[t])))];

        var triangles = new List<(float Depth, string Svg)>();
        for (int t = 0; t < tetrahedra.Length; t++)
        {
            int part = partition.ElementParts[t];
            foreach (int opposite in tetrahedra[t])
            {
                // A face between two tetrahedra of the same part is hidden inside it.
                int[] face = [.. tetrahedra[t].Where(point => point != opposite)];
                int neighbor = NeighborAt(t, face);
                bool isHidden = neighbor >= 0 && (gap == 0 || partition.ElementParts[neighbor] == part);

                // The side of the face that is turned away from the tetrahedron.
                Vector3 a = points[face[0]], b = points[face[1]], c = points[face[2]];
                Vector3 normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                normal *= Vector3.Dot(normal, points[opposite] - a) > 0 ? -1 : 1;
                if (isHidden || Vector3.Dot(normal, toCamera) <= 0)
                {
                    continue;
                }

                // The outside of the gear has the colour of the part, and faces between parts are dark.
                Vector3 color = (neighbor < 0 ? colors[part] : between) * (0.6f + 0.4f * Math.Max(0, Vector3.Dot(normal, toLight)));
                var (p, q, r) = (Position(a + shifts[part]), Position(b + shifts[part]), Position(c + shifts[part]));
                triangles.Add((
                    Vector3.Dot(Middle(face) + shifts[part], toCamera),
                    string.Create(CultureInfo.InvariantCulture, $"<path fill='#{(int)color.X:x2}{(int)color.Y:x2}{(int)color.Z:x2}' d='M{p.X},{p.Y}l{q.X - p.X},{q.Y - p.Y},{r.X - q.X},{r.Y - q.Y}z'/>")));
            }
        }

        // Draw the triangles that are furthest away first, so that nearer ones cover them.
        foreach (var triangle in triangles.OrderBy(triangle => triangle.Depth))
        {
            svg.AppendLine(triangle.Svg);
        }

        (int X, int Y) Position(Vector3 point) =>
            ((int)(centerX + 250 * Vector3.Dot(point, right)), (int)(400 - 250 * Vector3.Dot(point, up)));
    }

    // The tetrahedron on the other side of a face, or -1 on the outside of the gear.
    int NeighborAt(int t, int[] face)
    {
        foreach (int neighbor in faces.GetNeighbors(t))
        {
            if (!face.Except(tetrahedra[neighbor]).Any())
            {
                return neighbor;
            }
        }

        return -1;
    }

    Vector3 Middle(IEnumerable<int> corners) => corners.Aggregate(Vector3.Zero, (sum, point) => sum + points[point]) / corners.Count();
}
