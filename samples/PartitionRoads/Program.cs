// Splits a real road network from OpenStreetMap into cells for a route planner, so that few roads lead
// from one cell to another, and draws the cells as an SVG map.
//
//   dotnet run [map.osm or map.osm.gz] [output.svg]
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Metis;

const int CellCount = 8; // Draw has a colour for up to 8 cells.
string input = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "budapest.osm.gz");
string output = args.Length > 1 ? args[1] : "roads.svg";

var (positions, ways) = ReadOsm(input);

// OSM stores a road as a line of points. A route only needs the points where roads meet or end, so
// those are the vertices, and each piece of road between two of them is an edge.
var uses = new Dictionary<long, int>();
foreach (Way way in ways)
{
    // Count the ends twice, so that they always become vertices.
    foreach (long point in way.Points.Append(way.Points[0]).Append(way.Points[^1]))
    {
        uses[point] = uses.GetValueOrDefault(point) + 1;
    }
}

long[] junctions = [.. uses.Where(use => use.Value > 1).Select(use => use.Key)];
var vertexOf = junctions.Index().ToDictionary(junction => junction.Item, junction => junction.Index);
var roads = new List<Road>();
foreach (Way way in ways)
{
    int start = 0;
    for (int end = 1; end < way.Points.Count; end++)
    {
        if (vertexOf.TryGetValue(way.Points[end], out int to))
        {
            roads.Add(new Road(vertexOf[way.Points[start]], to, way, start, end));
            start = end;
        }
    }
}

// Keeping each cell in one piece needs a connected graph, but some roads on the map are only joined
// outside its edge. Keep the largest connected piece.
int[] kept = FindLargestPiece(BuildGraph(junctions.Length, roads));
var newVertexOf = kept.Index().ToDictionary(vertex => vertex.Item, vertex => vertex.Index);
roads = [.. roads
    .Where(road => newVertexOf.ContainsKey(road.From))
    .Select(road => road with { From = newVertexOf[road.From], To = newVertexOf[road.To] })];
(double X, double Y)[] places = [.. kept.Select(vertex => positions[junctions[vertex]])];
MetisGraph graph = BuildGraph(places.Length, roads);

GraphPartition partition = graph.PartitionKway(CellCount, new PartitionOptions
{
    Contiguous = true,

    // Let the largest cell be 20% bigger than the average. A route planner does not need equal cells,
    // and the slack lets the borders follow gaps in the network, such as rivers and railways.
    UFactor = 200,
    Attempts = 20,
    Seed = 1,
});

Console.WriteLine($"{Path.GetFileName(input)}: {graph.VertexCount} junctions, {roads.Count} roads");
Console.WriteLine($"Left out {junctions.Length - kept.Length} junctions that are not connected to the rest");
Console.WriteLine();
Console.WriteLine($"{CellCount} cells         roads between cells  junctions on a border  largest cell");
Print("Straight lines", CutStraight(places));
Print("METIS", partition.Parts);

File.WriteAllText(output, Draw());
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

// Reads the public roads for cars, and the position of every point, from an OSM XML file.
static (Dictionary<long, (double X, double Y)> Positions, List<Way> Ways) ReadOsm(string path)
{
    string[] mainRoads = ["motorway", "motorway_link", "trunk", "trunk_link", "primary", "primary_link", "secondary", "secondary_link"];
    string[] otherRoads = ["tertiary", "tertiary_link", "unclassified", "residential", "living_street"];

    var positions = new Dictionary<long, (double X, double Y)>();
    var ways = new List<Way>();
    var points = new List<long>();
    var tags = new Dictionary<string, string>();

    using Stream file = File.OpenRead(path);
    using Stream content = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
    using var xml = XmlReader.Create(content);
    while (xml.Read())
    {
        if (xml.NodeType == XmlNodeType.Element)
        {
            switch (xml.Name)
            {
                case "node":
                    // The Mercator projection, which web maps use too.
                    double latitude = double.DegreesToRadians(ReadNumber("lat"));
                    positions[ReadId("id")] = (double.DegreesToRadians(ReadNumber("lon")), Math.Asinh(Math.Tan(latitude)));
                    break;
                case "way":
                    points = [];
                    tags.Clear();
                    break;
                case "nd":
                    points.Add(ReadId("ref"));
                    break;
                case "tag":
                    tags[xml.GetAttribute("k")!] = xml.GetAttribute("v")!;
                    break;
            }
        }
        else if (xml.NodeType == XmlNodeType.EndElement && xml.Name == "way")
        {
            // OSM files list the points before the ways. A file can lack the points outside its area.
            points.RemoveAll(point => !positions.ContainsKey(point));
            string kind = tags.GetValueOrDefault("highway", "");
            bool isMain = mainRoads.Contains(kind);
            bool isClosed = tags.GetValueOrDefault("motor_vehicle", tags.GetValueOrDefault("access", "")) is "no" or "private";
            if (points.Count > 1 && (isMain || otherRoads.Contains(kind)) && !isClosed)
            {
                ways.Add(new Way(points, isMain));
            }
        }
    }

    return (positions, ways);

    long ReadId(string attribute) => long.Parse(xml.GetAttribute(attribute)!, CultureInfo.InvariantCulture);
    double ReadNumber(string attribute) => double.Parse(xml.GetAttribute(attribute)!, CultureInfo.InvariantCulture);
}

// METIS graphs have no directions, so one-way streets count like any other. The edge weight is the number
// of roads that join the same two junctions. A road that returns to where it started is not an edge.
static MetisGraph BuildGraph(int junctionCount, IEnumerable<Road> roads) => MetisGraph.FromEdges(
    junctionCount,
    roads.Where(road => road.From != road.To)
        .CountBy(road => (From: Math.Min(road.From, road.To), To: Math.Max(road.From, road.To)))
        .Select(pair => (pair.Key.From, pair.Key.To, pair.Value)));

static int[] FindLargestPiece(MetisGraph graph)
{
    List<int> largest = [];
    var seen = new bool[graph.VertexCount];
    for (int first = 0; first < graph.VertexCount; first++)
    {
        if (seen[first])
        {
            continue;
        }

        // The list grows while the loop walks over it.
        List<int> piece = [first];
        seen[first] = true;
        for (int i = 0; i < piece.Count; i++)
        {
            foreach (int neighbor in graph.GetNeighbors(piece[i]))
            {
                if (!seen[neighbor])
                {
                    seen[neighbor] = true;
                    piece.Add(neighbor);
                }
            }
        }

        if (piece.Count > largest.Count)
        {
            largest = piece;
        }
    }

    return [.. largest];
}

// The obvious split, without METIS: cut the map in half across its longer side, then cut the halves in
// the same way, until there are enough cells.
static int[] CutStraight((double X, double Y)[] places)
{
    var cells = new int[places.Length];
    Cut(Enumerable.Range(0, places.Length).ToArray(), 0, CellCount);
    return cells;

    void Cut(int[] junctions, int firstCell, int cellCount)
    {
        if (cellCount == 1)
        {
            foreach (int junction in junctions)
            {
                cells[junction] = firstCell;
            }

            return;
        }

        double width = junctions.Max(j => places[j].X) - junctions.Min(j => places[j].X);
        double height = junctions.Max(j => places[j].Y) - junctions.Min(j => places[j].Y);
        int[] sorted = [.. junctions.OrderBy(j => width > height ? places[j].X : places[j].Y)];
        int half = cellCount / 2;
        int middle = (int)((long)sorted.Length * half / cellCount);
        Cut(sorted[..middle], firstCell, half);
        Cut(sorted[middle..], firstCell + half, cellCount - half);
    }
}

void Print(string title, ReadOnlySpan<int> cells)
{
    var sizes = new int[CellCount];
    foreach (int cell in cells)
    {
        sizes[cell]++;
    }

    // A route planner stores shortcuts between the border junctions of each cell, so fewer is better.
    int borderJunctions = 0;
    for (int junction = 0; junction < cells.Length; junction++)
    {
        foreach (int neighbor in graph.GetNeighbors(junction))
        {
            if (cells[neighbor] != cells[junction])
            {
                borderJunctions++;
                break;
            }
        }
    }

    Console.WriteLine($"{title,-14}  {graph.ComputeEdgeCut(cells),19}  {borderJunctions,21}  {sizes.Max(),12}");
}

string Draw()
{
    const int Width = 4000;
    string[] colors = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"];

    var drawn = roads.SelectMany(PointsOf).ToList();
    double left = drawn.Min(point => point.X), top = drawn.Max(point => point.Y);
    double scale = Width / (drawn.Max(point => point.X) - left);
    int height = (int)((top - drawn.Min(point => point.Y)) * scale);

    var svg = new StringBuilder();
    svg.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='-60 -60 {Width + 120} {height + 220}'>");
    svg.AppendLine($"<rect x='-60' y='-60' width='{Width + 120}' height='{height + 220}' fill='#ffffff'/>");
    svg.AppendLine("<g fill='none' stroke-linecap='round' stroke-linejoin='round'>");
    foreach (var group in roads
        .Where(road => partition[road.From] == partition[road.To])
        .GroupBy(road => (road.Way.IsMain, Cell: partition[road.From]))
        .OrderBy(group => group.Key))
    {
        DrawRoads(group, colors[group.Key.Cell], group.Key.IsMain ? 10 : 4);
    }

    // Draw the roads between cells on top, as thicker lines.
    DrawRoads(roads.Where(road => partition[road.From] != partition[road.To]), "#191919", 18);
    svg.AppendLine("</g>");

    // Every public map made from OpenStreetMap data needs this credit.
    svg.AppendLine($"<text x='{Width}' y='{height + 110}' text-anchor='end' font-family='sans-serif' font-size='64' fill='#666666'>© OpenStreetMap contributors, openstreetmap.org/copyright</text>");
    svg.AppendLine("</svg>");
    return svg.ToString();

    IEnumerable<(double X, double Y)> PointsOf(Road road) =>
        road.Way.Points.Take(road.Start..(road.End + 1)).Select(point => positions[point]);

    void DrawRoads(IEnumerable<Road> group, string color, int width)
    {
        // Each step is relative to the last point, which halves the size of the file.
        var last = (X: 0, Y: 0);
        svg.Append($"<path stroke='{color}' stroke-width='{width}' d='");
        foreach (Road road in group)
        {
            char command = 'm';
            foreach (var (x, y) in PointsOf(road))
            {
                var next = (X: (int)((x - left) * scale), Y: (int)((top - y) * scale));
                svg.Append(CultureInfo.InvariantCulture, $"{command}{next.X - last.X},{next.Y - last.Y}");
                last = next;
                command = 'l';
            }
        }

        svg.AppendLine("'/>");
    }
}

record Way(List<long> Points, bool IsMain);

// The piece of a way between two junctions, which are its points Start and End.
record Road(int From, int To, Way Way, int Start, int End);
