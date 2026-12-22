// Places services on servers so that CPU and memory use match what each server has, while services
// that talk to each other a lot stay together.
using Metis;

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
