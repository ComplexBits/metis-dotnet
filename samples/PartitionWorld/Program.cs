// Splits the world into 8 regions with a billion people each, and draws them as an SVG map. An int cannot
// hold that many people, so METIS needs its 64-bit version, which takes long.
//
//   dotnet run [output.svg]
using System.Globalization;
using System.Text;
using Metis;

const int RegionCount = 8; // Draw has a colour for up to 8 regions.
const int Columns = 360; // The map has a cell for every degree of longitude and latitude.
const int Rows = 180;
string output = args.Length > 0 ? args[0] : "world.svg";

// The people in every cell, row by row from the north pole, and from 180 degrees west in each row.
long[] people = ReadPopulation(Path.Combine(AppContext.BaseDirectory, "population.csv"));
long total = people.Sum();
Console.WriteLine($"Most people in one cell: {people.Max(),13:N0}");
Console.WriteLine($"All people:              {total,13:N0}");
Console.WriteLine($"Largest int:             {int.MaxValue,13:N0}");

// Every cell is a vertex that weighs as much as its people, and is joined to the cells to its east and
// south. The builder takes long weights. MetisGraph adds them up, and calls the 64-bit version of METIS when
// the total is too large for the 32-bit one, so there is nothing to switch on.
var builder = new MetisGraphBuilder(Rows * Columns);
for (int cell = 0; cell < people.Length; cell++)
{
    builder.SetVertexWeight(cell, people[cell]);
    int row = cell / Columns;

    // The world is round, so the last column is next to the first one.
    int east = row * Columns + (cell + 1) % Columns;
    builder.AddEdge(cell, east, BorderCost(cell, east, 111));

    // One degree is 111 km, but from west to east it gets shorter towards the poles.
    int south = cell + Columns;
    if (south < people.Length)
    {
        double latitude = 89 - row;
        builder.AddEdge(cell, south, BorderCost(cell, south, 111 * Math.Cos(double.DegreesToRadians(latitude))));
    }
}

MetisGraph graph = builder.Build();
GraphPartition regions = graph.PartitionKway(RegionCount, new PartitionOptions
{
    Contiguous = true,
    UFactor = 50, // A region can have 5% more people than the average.
    Attempts = 20,
    Seed = 1,
});

long[] sizes = CountPeople(regions.Parts);
Console.WriteLine();
for (int region = 0; region < RegionCount; region++)
{
    Console.WriteLine($"Region {region + 1}: {sizes[region],13:N0} people");
}

// MetisNative takes the arrays of METIS directly. There the type of the arrays decides which version runs: int
// for the 32-bit one, and long for the 64-bit one. All its integer arrays must have the same type.
Console.WriteLine();
try
{
    int[] weights = [.. people.Select(count => (int)count)]; // Each count fits, but not their total.
    MetisNative.PartGraphKway([.. graph.Xadj], [.. graph.Adjacency], RegionCount, new int[people.Length], out int _, vwgt: weights);
}
catch (ArgumentException e)
{
    Console.WriteLine($"MetisNative with int arrays:  {e.Message}");
}

long[] xadj = [.. graph.Xadj], adjncy = [.. graph.Adjacency], edgeWeights = [.. graph.EdgeWeights];
var part = new long[people.Length];
var options = new long[MetisNative.NOptions];
MetisNative.SetDefaultOptions(options);
options[(int)MetisOption.Contig] = 1;
options[(int)MetisOption.UFactor] = 50;
options[(int)MetisOption.NCuts] = 20; // Attempts
options[(int)MetisOption.Seed] = 1;
MetisStatus status = MetisNative.PartGraphKway(xadj, adjncy, RegionCount, part, out long _, vwgt: people, adjwgt: edgeWeights, options: options);
bool isSame = regions.ToArray().Select(region => (long)region).SequenceEqual(part);
Console.WriteLine($"MetisNative with long arrays: {status}, {(isSame ? "the same regions" : "other regions")}");

File.WriteAllText(output, Draw());
Console.WriteLine();
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

// METIS keeps the total cost of the borders low. Between two cells with people, the cost is the length in km.
// At sea and where nobody lives, a border is almost free.
long BorderCost(int a, int b, double length) => people[a] > 0 && people[b] > 0 ? Math.Max(5, (long)length) : 5;

static long[] ReadPopulation(string path)
{
    // Every line has the south-west corner of a cell and its people. Cells without people are left out.
    var people = new long[Rows * Columns];
    foreach (string line in File.ReadLines(path).Skip(1))
    {
        long[] fields = [.. line.Split(',').Select(field => long.Parse(field, CultureInfo.InvariantCulture))];
        people[(89 - fields[0]) * Columns + fields[1] + 180] = fields[2];
    }

    return people;
}

long[] CountPeople(ReadOnlySpan<int> parts)
{
    var counts = new long[RegionCount];
    for (int cell = 0; cell < parts.Length; cell++)
    {
        counts[parts[cell]] += people[cell];
    }

    return counts;
}

string Draw()
{
    const int Scale = 4;
    const int Width = Columns * Scale;
    const int FirstRow = 6, LastRow = 145; // Leaves out Antarctica, and the sea around the north pole.
    const int BarTop = (LastRow - FirstRow + 1) * Scale + 90;
    string[] colors = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"];

    var svg = new StringBuilder();
    svg.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='-20 -20 {Width + 40} {BarTop + 170}' font-family='sans-serif' font-size='22' fill='#191919'>");
    svg.AppendLine($"<rect x='-20' y='-20' width='{Width + 40}' height='{BarTop + 170}' fill='#ffffff'/>");

    // The more people, the stronger the colour.
    var cells = Enumerable.Range(FirstRow * Columns, (LastRow - FirstRow + 1) * Columns).Where(cell => people[cell] > 0);
    foreach (var group in cells.GroupBy(cell => (Region: regions[cell], Shade: people[cell] switch { < 10_000 => 0.35, < 1_000_000 => 0.65, _ => 1 })))
    {
        svg.Append(CultureInfo.InvariantCulture, $"<path fill='{colors[group.Key.Region]}' fill-opacity='{group.Key.Shade}' d='");
        foreach (int cell in group)
        {
            svg.Append($"M{X(cell)},{Y(cell)}h{Scale}v{Scale}h-{Scale}z");
        }

        svg.AppendLine("'/>");
    }

    // The borders between regions are black.
    svg.Append("<path stroke='#191919' stroke-width='3' stroke-linecap='round' d='");
    foreach (int cell in cells)
    {
        int east = cell + 1, south = cell + Columns;
        if (east % Columns != 0 && people[east] > 0 && regions[east] != regions[cell])
        {
            svg.Append($"M{X(east)},{Y(east)}v{Scale}");
        }

        if (people[south] > 0 && regions[south] != regions[cell])
        {
            svg.Append($"M{X(south)},{Y(south)}h{Scale}");
        }
    }

    svg.AppendLine("'/>");

    // Below the map, a bar has all people in a row, with a mark where an int ends.
    long before = 0;
    for (int region = 0; region < RegionCount; region++)
    {
        double left = (double)before / total * Width, width = (double)sizes[region] / total * Width;
        svg.AppendLine(CultureInfo.InvariantCulture, $"<rect x='{left:F1}' y='{BarTop}' width='{width:F1}' height='50' fill='{colors[region]}' stroke='#ffffff' stroke-width='2'/>");
        svg.AppendLine(CultureInfo.InvariantCulture, $"<text x='{left + width / 2:F1}' y='{BarTop - 14}' text-anchor='middle'>{sizes[region] / 1e6:N0} million</text>");
        before += sizes[region];
    }

    double end = (double)int.MaxValue / total * Width;
    svg.AppendLine(CultureInfo.InvariantCulture, $"<text x='{Width}' y='{BarTop + 88}' text-anchor='end'>All people: {total:N0}</text>");
    svg.AppendLine(CultureInfo.InvariantCulture, $"<path stroke='#191919' stroke-width='5' d='M{end:F1},{BarTop}v62'/>");
    svg.AppendLine(CultureInfo.InvariantCulture, $"<text x='{end:F1}' y='{BarTop + 88}' text-anchor='middle'>An int ends here, at {int.MaxValue:N0}</text>");

    // The license of the data asks for this credit.
    svg.AppendLine($"<text x='{Width}' y='{BarTop + 134}' text-anchor='end' font-size='18' fill='#666666'>Population: Kontur, CC BY 4.0</text>");
    svg.AppendLine("</svg>");
    return svg.ToString();

    static int X(int cell) => cell % Columns * Scale;
    static int Y(int cell) => (cell / Columns - FirstRow) * Scale;
}
