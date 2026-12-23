// Places services on servers so that CPU and memory use match what each server has, while services
// that talk to each other a lot stay together. Draws the result as an SVG image.
//
//   dotnet run [output.svg]
using System.Text;
using Metis;

string output = args.Length > 0 ? args[0] : "servers.svg";

// CPU in tenths of a core, memory in units of 100 MB.
(string Name, int Cpu, int Memory)[] services =
[
    ("gateway", 20, 10),
    ("web", 30, 20),
    ("auth", 10, 10),
    ("users", 10, 20),
    ("catalog", 20, 40),
    ("search", 40, 60),
    ("images", 30, 20),
    ("cart", 10, 20),
    ("orders", 20, 20),
    ("payments", 10, 10),
    ("invoices", 10, 10),
    ("shipping", 10, 10),
    ("tracking", 20, 10),
    ("email", 10, 10),
    ("events", 30, 50),
    ("reports", 40, 60),
];

// Requests per second between pairs of services.
(string From, string To, int Traffic)[] calls =
[
    ("gateway", "web", 900), ("gateway", "auth", 400), ("auth", "users", 350), ("web", "users", 150),
    ("web", "catalog", 500), ("web", "search", 300), ("web", "cart", 200), ("search", "catalog", 600),
    ("catalog", "images", 700), ("web", "images", 250), ("cart", "orders", 80), ("cart", "catalog", 120),
    ("orders", "payments", 90), ("orders", "invoices", 60), ("orders", "shipping", 70),
    ("shipping", "tracking", 200), ("tracking", "email", 40), ("orders", "email", 60),
    ("payments", "invoices", 50), ("orders", "events", 90), ("tracking", "events", 150),
    ("events", "reports", 400), ("invoices", "reports", 30),
];

// The first server has as much CPU and memory as the other two together.
(string Name, float Share)[] servers = [("large", 0.50f), ("small-1", 0.25f), ("small-2", 0.25f)];

// Every service is a vertex with two weights, so METIS balances CPU and memory at the same time.
// Traffic is the edge weight, so METIS avoids separating services that exchange a lot of it.
var builder = new MetisGraphBuilder(constraintCount: 2);
var vertices = new Dictionary<string, int>();
foreach (var (name, cpu, memory) in services)
{
    vertices[name] = builder.AddVertex([cpu, memory]);
}

foreach (var (from, to, traffic) in calls)
{
    builder.AddEdge(vertices[from], vertices[to], traffic);
}

MetisGraph graph = builder.Build();

// METIS first cuts the services into two halves, one for the large server and one for the two small ones.
// Which half goes where does not change the cost of that first cut, so it is up to chance, but one of the
// halves is much cheaper to split again. Attempts does not help, because it only repeats each cut on its
// own. So partition from scratch with several seeds, and keep the placement with the least traffic between
// servers. Here that one also fits the servers best. With your own data, compare the balance too.
GraphPartition placement = Enumerable.Range(1, 20)
    .Select(seed => graph.PartitionRecursive(servers.Length, new PartitionOptions
    {
        // One target per server and weight: the CPU share and then the memory share of each server.
        TargetPartWeights = [.. servers.SelectMany(server => new[] { server.Share, server.Share })],

        // Aim to keep each server within 10% of its CPU and memory shares. With this few services an
        // exact fit is rarely possible, and METIS may exceed the tolerance.
        ImbalanceTolerances = [1.10f, 1.10f],
        Seed = seed,
    }))
    .MinBy(candidate => candidate.EdgeCut)!;

int totalCpu = services.Sum(service => service.Cpu);
int totalMemory = services.Sum(service => service.Memory);
int[][] servicesByServer = placement.GetVerticesByPart();
for (int s = 0; s < servers.Length; s++)
{
    int[] placed = servicesByServer[s];
    double cpu = (double)placed.Sum(v => services[v].Cpu) / totalCpu;
    double memory = (double)placed.Sum(v => services[v].Memory) / totalMemory;
    Console.WriteLine($"{servers[s].Name,-8} target {servers[s].Share:P0}, CPU {cpu:P0}, memory {memory:P0}");
    Console.WriteLine($"         {string.Join(", ", placed.Select(v => services[v].Name))}");
}

// For comparison, deal the services out in turn, with every other one going to the large server.
int[] inTurn = [.. Enumerable.Range(0, services.Length).Select(v => (v % 4) switch { 0 or 2 => 0, 1 => 1, _ => 2 })];
long totalTraffic = calls.Sum(call => (long)call.Traffic);
Console.WriteLine();
Console.WriteLine($"Traffic between servers: {placement.EdgeCut} of {totalTraffic} requests per second");
Console.WriteLine($"Dealing services out in turn: {graph.ComputeEdgeCut(inTurn)} of {totalTraffic} requests per second");

File.WriteAllText(output, Draw());
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

string Draw()
{
    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 1400 750' font-family='sans-serif' font-size='18' fill='#191919'>");
    svg.AppendLine("<rect width='1400' height='750' fill='#ffffff'/>");
    DrawPlacement(20, "Dealt out in turn", inTurn);
    DrawPlacement(720, "Placed by METIS", placement.ToArray());
    svg.AppendLine("</svg>");
    return svg.ToString();

    void DrawPlacement(int left, string title, int[] serverOf)
    {
        // The large server has the left half, and the two small ones share the right half. The text is
        // above or below the services, where no lines between servers cross it.
        (int X, int Y, int Height, int TextY, int CenterY)[] boxes = [(0, 0, 620, 30, 335), (340, 0, 300, 30, 170), (340, 320, 300, 578, 445)];
        string[] colors = ["#257de0", "#f47230", "#00b894"];

        svg.AppendLine($"<g transform='translate({left},110)'>");
        svg.AppendLine($"<text y='-70' font-size='28'>{title}</text>");
        svg.AppendLine($"<text y='-36' font-size='22'>{graph.ComputeEdgeCut(serverOf)} of {totalTraffic} requests per second between servers</text>");

        // Put the services of each server on an ellipse in its box.
        var places = new (int X, int Y)[services.Length];
        for (int s = 0; s < servers.Length; s++)
        {
            var (x, y, height, textY, centerY) = boxes[s];
            int[] placed = [.. Enumerable.Range(0, services.Length).Where(v => serverOf[v] == s)];
            for (int i = 0; i < placed.Length; i++)
            {
                double angle = 2 * Math.PI * (i + 0.25) / placed.Length;
                places[placed[i]] = ((int)(x + 160 + 105 * Math.Sin(angle)), (int)(centerY - (height / 2 - 65) * Math.Cos(angle)));
            }

            double cpu = Math.Round(100.0 * placed.Sum(v => services[v].Cpu) / totalCpu);
            double memory = Math.Round(100.0 * placed.Sum(v => services[v].Memory) / totalMemory);
            svg.AppendLine($"<rect x='{x}' y='{y}' width='320' height='{height}' rx='12' fill='{colors[s]}' fill-opacity='0.12'/>");
            svg.AppendLine($"<text x='{x + 16}' y='{textY}' font-weight='bold'>{servers[s].Name}, target {100 * servers[s].Share}%</text>");
            svg.AppendLine($"<text x='{x + 16}' y='{textY + 24}'>CPU {cpu}%, memory {memory}%</text>");
        }

        // The more requests, the thicker the line. The lines between servers are black, and on top.
        foreach (var (from, to, traffic) in calls.OrderBy(call => serverOf[vertices[call.From]] != serverOf[vertices[call.To]]))
        {
            int a = vertices[from], b = vertices[to];
            string color = serverOf[a] == serverOf[b] ? colors[serverOf[a]] : "#191919";
            svg.AppendLine($"<path stroke='{color}' stroke-width='{2 + traffic / 90}' d='M{places[a].X},{places[a].Y}L{places[b].X},{places[b].Y}'/>");
        }

        for (int v = 0; v < services.Length; v++)
        {
            var (x, y) = places[v];
            svg.AppendLine($"<circle cx='{x}' cy='{y}' r='11' fill='{colors[serverOf[v]]}' stroke='#ffffff' stroke-width='2'/>");
            svg.AppendLine($"<text x='{x}' y='{y + 30}' text-anchor='middle' stroke='#ffffff' stroke-width='4' paint-order='stroke'>{services[v].Name}</text>");
        }

        svg.AppendLine("</g>");
    }
}
