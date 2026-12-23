// Splits a grid into equal parts that share as few edges as possible, and compares the two METIS
// partitioning methods with simply cutting the vertex list into equal slices. Draws all three as an SVG
// image.
//
//   dotnet run [output.svg]
using System.Text;
using Metis;

const int Width = 32;
const int Height = 12;
const int PartCount = 6; // Draw has a colour for up to 6 parts.
string output = args.Length > 0 ? args[0] : "grid.svg";

// Each cell is a vertex, joined to the cells to its right and below it. Listing an edge once is enough.
var edges = new List<(int From, int To)>();
for (int y = 0; y < Height; y++)
{
    for (int x = 0; x < Width; x++)
    {
        int cell = y * Width + x;
        if (x + 1 < Width)
        {
            edges.Add((cell, cell + 1));
        }

        if (y + 1 < Height)
        {
            edges.Add((cell, cell + Width));
        }
    }
}

MetisGraph graph = MetisGraph.FromEdges(Width * Height, edges);
Console.WriteLine($"Grid of {Width} x {Height}: {graph.VertexCount} vertices, {graph.EdgeCount} edges, {PartCount} parts");

// The obvious split, without METIS: equal slices of the vertex list.
int[] slices = Enumerable.Range(0, graph.VertexCount).Select(v => v * PartCount / graph.VertexCount).ToArray();
Print("Slices of the vertex list", slices, graph.ComputeEdgeCut(slices));

// Try 10 partitions and keep the best. The seed makes the result the same on every run.
var options = new PartitionOptions { Attempts = 10, Seed = 1 };

// Recursive bisection splits the graph in two, then splits the halves. It keeps the parts almost equal.
GraphPartition recursive = graph.PartitionRecursive(PartCount, options);
Print("PartitionRecursive", recursive.Parts, recursive.EdgeCut);

// K-way partitioning makes all parts at once. It is faster for many parts, and lets part sizes
// differ by 3% unless UFactor says otherwise.
GraphPartition kway = graph.PartitionKway(PartCount, options);
Print("PartitionKway", kway.Parts, kway.EdgeCut);

File.WriteAllText(output, Draw());
Console.WriteLine();
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

static void Print(string title, ReadOnlySpan<int> parts, long edgeCut)
{
    var sizes = new int[PartCount];
    foreach (int part in parts)
    {
        sizes[part]++;
    }

    Console.WriteLine();
    Console.WriteLine($"{title}: {edgeCut} edges cut, part sizes {string.Join(", ", sizes)}");
    for (int y = 0; y < Height; y++)
    {
        Console.Write("  ");
        for (int x = 0; x < Width; x++)
        {
            Console.Write((char)('A' + parts[y * Width + x]));
        }

        Console.WriteLine();
    }
}

string Draw()
{
    const int Step = 20; // from one cell to the next
    const int PanelHeight = Height * Step + 70;
    string[] colors = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17"];

    var svg = new StringBuilder();
    svg.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {Width * Step + 40} {3 * PanelHeight + 10}' font-family='sans-serif' font-size='20'>");
    svg.AppendLine($"<rect width='{Width * Step + 40}' height='{3 * PanelHeight + 10}' fill='#ffffff'/>");
    DrawPanel(0, "Slices of the vertex list", slices);
    DrawPanel(1, "PartitionRecursive", recursive.ToArray());
    DrawPanel(2, "PartitionKway", kway.ToArray());
    svg.AppendLine("</svg>");
    return svg.ToString();

    void DrawPanel(int panel, string title, int[] parts)
    {
        svg.AppendLine($"<g transform='translate(20,{panel * PanelHeight + 50})'>");
        svg.AppendLine($"<text x='2' y='-14' fill='#191919'>{title}: {graph.ComputeEdgeCut(parts)} edges cut</text>");

        // The cut edges are black. All other edges have the colour of their part.
        DrawEdges(edges.Where(edge => parts[edge.From] != parts[edge.To]), "#191919", 5);
        for (int part = 0; part < PartCount; part++)
        {
            DrawEdges(edges.Where(edge => parts[edge.From] == part && parts[edge.To] == part), colors[part], 3);
            svg.AppendLine($"<g fill='{colors[part]}'>");
            foreach (int cell in Enumerable.Range(0, parts.Length).Where(cell => parts[cell] == part))
            {
                svg.AppendLine($"<circle cx='{X(cell)}' cy='{Y(cell)}' r='6'/>");
            }

            svg.AppendLine("</g>");
        }

        svg.AppendLine("</g>");
    }

    void DrawEdges(IEnumerable<(int From, int To)> group, string color, int width)
    {
        svg.Append($"<path stroke='{color}' stroke-width='{width}' d='");
        foreach (var (from, to) in group)
        {
            svg.Append($"M{X(from)},{Y(from)}L{X(to)},{Y(to)}");
        }

        svg.AppendLine("'/>");
    }

    static int X(int cell) => cell % Width * Step + Step / 2;
    static int Y(int cell) => cell / Width * Step + Step / 2;
}
