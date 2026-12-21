// Splits a triangle mesh into parts for parallel computing, where each part goes to one process and
// neighbouring parts exchange data, and draws the result as an SVG image.
//
//   dotnet run [output.svg]
using System.Globalization;
using System.Text;
using Metis;

const int PartCount = 6;
string output = args.Length > 0 ? args[0] : "mesh.svg";

var (points, triangles) = PlateWithHole(around: 96, outward: 14);

// METIS partitions graphs, so build the dual graph of the mesh: every triangle is a vertex, and two
// triangles are joined when they share a side. A side belongs to at most two triangles.
var firstTriangle = new Dictionary<(int, int), int>();
var sharedSides = new List<(int From, int To, (int A, int B) Side)>();
for (int t = 0; t < triangles.Length; t++)
{
    for (int k = 0; k < 3; k++)
    {
        int a = triangles[t][k], b = triangles[t][(k + 1) % 3];
        var side = (Math.Min(a, b), Math.Max(a, b));
        if (!firstTriangle.TryAdd(side, t))
        {
            sharedSides.Add((firstTriangle[side], t, side));
        }
    }
}

MetisGraph graph = MetisGraph.FromEdges(triangles.Length, sharedSides.Select(shared => (shared.From, shared.To)));

GraphPartition partition = graph.PartitionKway(PartCount, new PartitionOptions
{
    // Minimize the data that the processes exchange, rather than the number of shared sides.
    Objective = PartitionObjective.CommunicationVolume,

    // Keep every part in one piece. This needs a connected mesh.
    Contiguous = true,
    Attempts = 10,
    Seed = 1,
});

Console.WriteLine($"Mesh: {points.Length} points, {triangles.Length} triangles, {graph.EdgeCount} shared sides");
Console.WriteLine($"Triangles per part: {string.Join(", ", partition.GetPartSizes())}");
Console.WriteLine($"Sides between parts: {partition.EdgeCut}");
Console.WriteLine($"Values exchanged per step: {partition.ObjectiveValue}");

File.WriteAllText(output, Draw());
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

// A square plate with a round hole, with smaller triangles near the hole, where a simulation needs
// the most detail.
static ((double X, double Y)[] Points, int[][] Triangles) PlateWithHole(int around, int outward)
{
    var points = new List<(double X, double Y)>();
    var triangles = new List<int[]>();
    for (int ring = 0; ring <= outward; ring++)
    {
        double t = Math.Pow((double)ring / outward, 1.6);
        for (int step = 0; step < around; step++)
        {
            // Move along a straight line from the hole (radius 0.3) to the edge of the square.
            double angle = 2 * Math.PI * step / around;
            double x = Math.Cos(angle), y = Math.Sin(angle);
            double toEdge = 1 / Math.Max(Math.Abs(x), Math.Abs(y));
            double radius = 0.3 + t * (toEdge - 0.3);
            points.Add((radius * x, radius * y));
        }
    }

    for (int ring = 0; ring < outward; ring++)
    {
        for (int step = 0; step < around; step++)
        {
            int next = (step + 1) % around;
            int a = ring * around + step, b = ring * around + next;
            int c = a + around, d = b + around;
            triangles.Add([a, b, d]);
            triangles.Add([a, d, c]);
        }
    }

    return ([.. points], [.. triangles]);
}

string Draw()
{
    string[] colors = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17"];
    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 640 640'>");
    svg.AppendLine("<rect width='640' height='640' fill='#ffffff'/>");

    int[][] trianglesByPart = partition.GetVerticesByPart();
    for (int part = 0; part < PartCount; part++)
    {
        svg.Append($"<path fill='{colors[part]}' stroke='#ffffff' stroke-width='0.5' stroke-linejoin='round' d='");
        foreach (int t in trianglesByPart[part])
        {
            svg.Append($"M{Position(triangles[t][0])}L{Position(triangles[t][1])}L{Position(triangles[t][2])}Z");
        }

        svg.AppendLine("'/>");
    }

    // Draw the sides between parts on top, as thicker lines.
    svg.Append("<path fill='none' stroke='#191919' stroke-width='2.5' stroke-linecap='round' d='");
    foreach (var (from, to, side) in sharedSides)
    {
        if (partition[from] != partition[to])
        {
            svg.Append($"M{Position(side.A)}L{Position(side.B)}");
        }
    }

    svg.AppendLine("'/>");
    svg.AppendLine("</svg>");
    return svg.ToString();
}

// SVG needs a decimal point, whatever the language of the computer.
string Position(int point) => string.Create(
    CultureInfo.InvariantCulture,
    $"{320 + 300 * points[point].X:0.#},{320 - 300 * points[point].Y:0.#}");
