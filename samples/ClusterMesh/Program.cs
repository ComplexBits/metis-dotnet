// Prepares a detailed mesh so that a renderer can draw near parts finely and far parts coarsely, with no
// gaps where the two meet. This is the idea behind Nanite in Unreal Engine 5:
//
//   1. METIS splits the triangles into clusters of at most 128.
//   2. METIS gathers neighbouring clusters into groups.
//   3. Simplify, below, halves the triangles of each group, but leaves its outer border as it is.
//   4. METIS splits each simplified group into clusters again. Repeat from 2 until one cluster is left.
//
// So METIS decides which triangles belong together, and the sample's own code makes the mesh coarser.
//
//   dotnet run [output.svg]
using System.Globalization;
using System.Numerics;
using System.Text;
using Metis;

const int TrianglesPerCluster = 128;
const int TrianglesPerGroup = 8 * TrianglesPerCluster;
string output = args.Length > 0 ? args[0] : "clusters.svg";

var (points, rock) = Rock(subdivisions: 5);

// Level 0 has all the detail. Every further level covers the whole mesh with about half the triangles.
var levels = new List<List<Cluster>>
{
    SplitTriangles(rock).Select(triangles => new Cluster(triangles, BoundsOf(triangles))).ToList(),
};

Console.WriteLine("level  triangles  clusters  groups   error");
while (true)
{
    List<Cluster> level = levels[^1];
    int[][] groups = Split([.. level.Select(cluster => cluster.Triangles)], TrianglesPerGroup);
    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"{levels.Count - 1,5}  {CountTriangles(level),9}  {level.Count,8}  {groups.Length,6}  {level.Max(cluster => cluster.Own.Error),6:0.0000}"));

    // Stop at one cluster, or when nothing can be merged any more, as in a mesh of many small pieces.
    if (level.Count == 1 || (levels.Count > 1 && CountTriangles(level) == CountTriangles(levels[^2])))
    {
        break;
    }

    levels.Add(Coarsen(level, groups));
}

// Choose clusters for a camera close to the left side of the rock.
List<Cluster> mixed = Choose(camera: new Vector3(-1.6f, 0, 0.5f), maxError: 0.03f);
Console.WriteLine($"Mixed: {CountTriangles(mixed)} triangles, from level 0 up: {string.Join(", ", levels.Select(level => CountTriangles(level.Intersect(mixed))))}");

int openSides = CountOpenSides(mixed);
Console.WriteLine($"Open sides where the levels meet: {openSides}");

File.WriteAllText(output, Draw());
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");
return openSides == 0 ? 0 : 1;

// Splits items, which are sets of triangles, into parts of at most maxTriangles triangles. Returns the
// numbers of the items in each part.
static int[][] Split(Triangle[][] items, int maxTriangles)
{
    // Two triangles that share a side go along it in opposite directions.
    var itemOfSide = new Dictionary<(int From, int To), int>();
    for (int item = 0; item < items.Length; item++)
    {
        foreach (var side in items[item].SelectMany(triangle => triangle.Sides))
        {
            itemOfSide[side] = item;
        }
    }

    var sharedSides = new Dictionary<(int, int), int>();
    foreach (var ((from, to), item) in itemOfSide)
    {
        if (itemOfSide.TryGetValue((to, from), out int other) && item < other)
        {
            sharedSides[(item, other)] = sharedSides.GetValueOrDefault((item, other)) + 1;
        }
    }

    // Every item is a vertex that weighs as much as its number of triangles, and every edge weighs as much
    // as the number of sides that the two items share. METIS then makes parts of equal size, and cuts
    // along as few sides as it can, so the borders are short.
    int[] weights = [.. items.Select(item => item.Length)];
    MetisGraph graph = MetisGraph.FromEdges(
        items.Length,
        sharedSides.Select(shared => (shared.Key.Item1, shared.Key.Item2, shared.Value)),
        weights);

    // Equal is not exact, so a part can be slightly too big. Ask for more parts until all of them fit.
    for (int partCount = (weights.Sum() + maxTriangles - 1) / maxTriangles; ; partCount++)
    {
        int[][] parts = graph.PartitionRecursive(partCount, new PartitionOptions { Seed = 1 }).GetVerticesByPart();
        if (parts.All(part => part.Sum(item => weights[item]) <= maxTriangles))
        {
            return [.. parts.Where(part => part.Length > 0)];
        }
    }
}

static IEnumerable<Triangle[]> SplitTriangles(Triangle[] triangles) =>
    Split([.. triangles.Select(triangle => new[] { triangle })], TrianglesPerCluster)
        .Select(part => part.Select(t => triangles[t]).ToArray());

// Makes the next level: simplifies every group and splits the result into new clusters.
List<Cluster> Coarsen(List<Cluster> level, int[][] groups)
{
    // Points on a border between groups must stay, because the other group uses them too. The next level
    // is grouped anew, so most of them are inside a group by then and can go.
    var groupOfPoint = new Dictionary<int, int>();
    var border = new HashSet<int>();
    for (int g = 0; g < groups.Length; g++)
    {
        foreach (int point in groups[g].SelectMany(c => level[c].Triangles).SelectMany(triangle => triangle.Corners))
        {
            if (!groupOfPoint.TryAdd(point, g) && groupOfPoint[point] != g)
            {
                border.Add(point);
            }
        }
    }

    var coarser = new List<Cluster>();
    foreach (int[] group in groups)
    {
        Cluster[] members = [.. group.Select(c => level[c])];
        Triangle[] merged = [.. members.SelectMany(cluster => cluster.Triangles)];
        var (simplified, error) = Simplify(merged, border, targetCount: merged.Length / 2);

        // The clusters before and after share the same bounds, so a renderer always switches between them
        // for the whole group at once. That is why no gaps appear.
        Bounds bounds = Around([.. members.Select(cluster => cluster.Own)], error);
        foreach (Cluster member in members)
        {
            member.Coarser = bounds;
        }

        coarser.AddRange(SplitTriangles(simplified).Select(triangles => new Cluster(triangles, bounds)));
    }

    return coarser;
}

// Merges points into their neighbours, cheapest first, until few enough triangles are left. No point
// moves, so all levels use the same list of points. The error is how far a point ends up from the planes
// of the triangles that it stands for.
(Triangle[] Triangles, float Error) Simplify(Triangle[] triangles, HashSet<int> border, int targetCount)
{
    var left = Enumerable.Range(0, triangles.Length).ToHashSet();
    triangles = [.. triangles];
    var trianglesAt = left
        .SelectMany(t => triangles[t].Corners.Select(point => (point, t)))
        .GroupBy(pair => pair.point, pair => pair.t)
        .ToDictionary(group => group.Key, group => group.ToHashSet());
    var planesAt = trianglesAt.ToDictionary(at => at.Key, at => at.Value.Select(t => PlaneOf(triangles[t])).ToList());

    var queue = new PriorityQueue<(int From, int To), float>();
    foreach (int point in trianglesAt.Keys)
    {
        EnqueueMerges(point);
    }

    float error = 0;
    while (left.Count > targetCount && queue.TryDequeue(out var merge, out float cost))
    {
        // Skip outdated entries. When a cost changes, the merge is added again.
        var (from, to) = merge;
        int[] gone = [.. trianglesAt[from].Intersect(trianglesAt[to])];
        if (gone.Length == 0 || cost != Cost(from, to) || !KeepsShape(from, to, gone))
        {
            continue;
        }

        foreach (int t in gone)
        {
            left.Remove(t);
            foreach (int corner in triangles[t].Corners)
            {
                trianglesAt[corner].Remove(t);
            }
        }

        foreach (int t in trianglesAt[from])
        {
            triangles[t] = triangles[t].Replace(from, to);
            trianglesAt[to].Add(t);
        }

        trianglesAt[from].Clear();
        planesAt[to].AddRange(planesAt[from]);
        error = Math.Max(error, cost);
        EnqueueMerges(to);
        foreach (int neighbor in NeighborsOf(to))
        {
            Enqueue(neighbor, to);
        }
    }

    return ([.. left.Select(t => triangles[t])], error);

    void EnqueueMerges(int point)
    {
        foreach (int neighbor in NeighborsOf(point))
        {
            Enqueue(point, neighbor);
        }
    }

    void Enqueue(int from, int to)
    {
        if (!border.Contains(from))
        {
            queue.Enqueue((from, to), Cost(from, to));
        }
    }

    float Cost(int from, int to) => planesAt[from].Max(plane => Math.Abs(Plane.DotCoordinate(plane, points[to])));

    HashSet<int> NeighborsOf(int point) => trianglesAt[point].SelectMany(t => triangles[t].Corners).Where(p => p != point).ToHashSet();

    // Refuses a merge that would fold the surface: one that turns a triangle over, or glues two sheets.
    bool KeepsShape(int from, int to, int[] gone) =>
        NeighborsOf(from).Intersect(NeighborsOf(to)).Count() == gone.Length
        && trianglesAt[from].Except(gone).All(t =>
            Vector3.Dot(PlaneOf(triangles[t]).Normal, PlaneOf(triangles[t].Replace(from, to)).Normal) > 0.3f);
}

// Picks the clusters that look good enough from the camera, but whose coarser version does not. A
// renderer can test all clusters at the same time, because each one has everything the test needs.
List<Cluster> Choose(Vector3 camera, float maxError)
{
    return [.. levels.SelectMany(level => level).Where(cluster => LooksGood(cluster.Own) && !LooksGood(cluster.Coarser))];

    // The further away the camera is from the nearest point of the box, the larger the error can be.
    bool LooksGood(Bounds? bounds) =>
        bounds is { } b && b.Error <= maxError * Vector3.Distance(camera, Vector3.Clamp(camera, b.Min, b.Max));
}

// Bounds that contain all the inner ones, so a coarser cluster never looks better than a finer one.
static Bounds Around(Bounds[] inner, float addedError) => new(
    inner.Select(bounds => bounds.Min).Aggregate(Vector3.Min),
    inner.Select(bounds => bounds.Max).Aggregate(Vector3.Max),
    inner.Max(bounds => bounds.Error) + addedError);

Bounds BoundsOf(Triangle[] triangles) =>
    Around([.. triangles.SelectMany(triangle => triangle.Corners).Select(point => new Bounds(points[point], points[point], Error: 0))], 0);

Plane PlaneOf(Triangle triangle) => Plane.CreateFromVertices(points[triangle.A], points[triangle.B], points[triangle.C]);

static int CountTriangles(IEnumerable<Cluster> clusters) => clusters.Sum(cluster => cluster.Triangles.Length);

// In a mesh without gaps, every side of a triangle has a neighbour that goes along it the other way.
static int CountOpenSides(IEnumerable<Cluster> clusters)
{
    var balance = new Dictionary<(int, int), int>();
    foreach (var (from, to) in clusters.SelectMany(cluster => cluster.Triangles).SelectMany(triangle => triangle.Sides))
    {
        var side = (Math.Min(from, to), Math.Max(from, to));
        balance[side] = balance.GetValueOrDefault(side) + (from < to ? 1 : -1);
    }

    return balance.Values.Sum(Math.Abs);
}

// A ball with bumps and craters: an icosahedron with every triangle split into four, several times.
static (Vector3[] Points, Triangle[] Triangles) Rock(int subdivisions)
{
    float g = (1 + MathF.Sqrt(5)) / 2;
    List<Vector3> points =
    [
        new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
        new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1),
    ];
    Triangle[] triangles =
    [
        new(0, 11, 5), new(0, 5, 1), new(0, 1, 7), new(0, 7, 10), new(0, 10, 11), new(1, 5, 9), new(5, 11, 4),
        new(11, 10, 2), new(10, 7, 6), new(7, 1, 8), new(3, 9, 4), new(3, 4, 2), new(3, 2, 6), new(3, 6, 8),
        new(3, 8, 9), new(4, 9, 5), new(2, 4, 11), new(6, 2, 10), new(8, 6, 7), new(9, 8, 1),
    ];

    for (int i = 0; i < subdivisions; i++)
    {
        var middles = new Dictionary<(int, int), int>();
        triangles = [.. triangles.SelectMany(triangle =>
        {
            var (a, b, c) = triangle;
            int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
            return new Triangle[] { new(a, ab, ca), new(ab, b, bc), new(ca, bc, c), new(ab, bc, ca) };
        })];

        int Middle(int a, int b)
        {
            var side = (Math.Min(a, b), Math.Max(a, b));
            if (!middles.TryGetValue(side, out int middle))
            {
                middles[side] = middle = points.Count;
                points.Add(Vector3.Normalize(points[a]) + Vector3.Normalize(points[b]));
            }

            return middle;
        }
    }

    var random = new Random(4);
    var craters = Enumerable.Range(0, 40)
        .Select(_ => (Center: Vector3.Normalize(new(Next(), Next(), Next())), Radius: 0.12f + 0.3f * MathF.Pow(random.NextSingle(), 3)))
        .ToArray();
    return ([.. points.Select(Shape)], triangles);

    float Next() => 2 * random.NextSingle() - 1;

    Vector3 Shape(Vector3 point)
    {
        Vector3 p = Vector3.Normalize(point);
        float height = 1 + 0.05f * MathF.Sin(3 * p.X + 1) * MathF.Sin(4 * p.Y) + 0.03f * MathF.Sin(7 * p.Z + 2 * p.X);
        foreach (var (center, radius) in craters)
        {
            // A bowl with a raised rim, which fades out at twice the radius.
            float d = Vector3.Distance(p, center) / radius;
            height += radius * (d < 1 ? 0.35f * d * d - 0.25f : 0.1f * MathF.Max(0, 2 - d));
        }

        return p * height * new Vector3(1.5f, 1, 1);
    }
}

string Draw()
{
    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 2560 1840' font-family='sans-serif' font-size='44' text-anchor='middle'>");
    svg.AppendLine("<rect width='2560' height='1840' fill='#ffffff'/>");
    DrawMesh(levels[0], "Level 0", 640, 420);
    DrawMesh(levels[2], "Level 2", 1920, 420);
    DrawMesh(levels[4], "Level 4", 640, 1340);
    DrawMesh(mixed, "Mixed, for a camera at the left end", 1920, 1340);
    svg.AppendLine("</svg>");
    return svg.ToString();

    void DrawMesh(List<Cluster> clusters, string title, int x, int y)
    {
        // Every cluster has its own hue. Leave out the triangles that face away, and draw the clusters
        // that are furthest away first.
        svg.AppendLine("<g stroke='#ffffff' stroke-linejoin='round'>");
        foreach (var (cluster, number) in clusters.Select((cluster, number) => (cluster, number)).OrderBy(item => Depth(item.cluster)))
        {
            foreach (var shade in cluster.Triangles.Where(triangle => PlaneOf(triangle).Normal.Z > 0).GroupBy(Brightness))
            {
                svg.Append($"<path fill='hsl({number * 137 % 360},60%,{shade.Key}%)' d='");
                foreach (Triangle triangle in shade)
                {
                    var (a, b, c) = (Position(triangle.A), Position(triangle.B), Position(triangle.C));

                    // SVG needs a hyphen as the minus sign, whatever the language of the computer.
                    svg.Append(CultureInfo.InvariantCulture, $"M{a.X},{a.Y}l{b.X - a.X},{b.Y - a.Y},{c.X - b.X},{c.Y - b.Y}z");
                }

                svg.AppendLine("'/>");
            }
        }

        svg.AppendLine("</g>");
        svg.AppendLine($"<text x='{x}' y='{y + 450}'>{title}: {CountTriangles(clusters)} triangles</text>");

        (int X, int Y) Position(int point) => ((int)(x + 370 * points[point].X), (int)(y - 370 * points[point].Y));
    }

    float Depth(Cluster cluster) => cluster.Triangles.Average(triangle => points[triangle.A].Z);

    int Brightness(Triangle triangle) =>
        30 + 5 * (int)(8 * Math.Max(0, Vector3.Dot(PlaneOf(triangle).Normal, Vector3.Normalize(new(-1, 1.2f, 1.2f)))));
}

readonly record struct Triangle(int A, int B, int C)
{
    public int[] Corners => [A, B, C];

    public (int From, int To)[] Sides => [(A, B), (B, C), (C, A)];

    public Triangle Replace(int from, int to) => new(A == from ? to : A, B == from ? to : B, C == from ? to : C);
}

// The box around a part of the mesh, and how far that part is from the original surface.
readonly record struct Bounds(Vector3 Min, Vector3 Max, float Error);

sealed class Cluster(Triangle[] triangles, Bounds own)
{
    public Triangle[] Triangles { get; } = triangles;

    public Bounds Own { get; } = own;

    // The bounds of the coarser clusters that can replace this one. The coarsest cluster has none.
    public Bounds? Coarser { get; set; }
}
