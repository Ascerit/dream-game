using System.Text.Json;
using System.Globalization;
using Chronicle;
using Experiment;

int seed = 42;
if (args.Length > 1 || (args.Length == 1 && args[0] != "bench" &&
    (!int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out seed) || seed < 1)))
{
    Console.Error.WriteLine("Usage: runner [positive_seed|bench]");
    return 2;
}

var output = Directory.CreateDirectory(Path.Combine("results", "diplomacy")).FullName;
if (args is ["bench"])
{
    Benchmark.Run(output);
    return 0;
}

var sim = Simulation.Create(30, seed);
var world = sim.State;
var diplomacy = world.Diplomacy!;
var frames = new List<object>();
var directory = Directory.CreateDirectory(Path.Combine(output, seed.ToString(CultureInfo.InvariantCulture))).FullName;
while (true)
{
    frames.Add(new
    {
        year = world.Year,
        owners = world.Provinces.Select(p => p.Owner).ToArray(),
        people = world.Provinces.Sum(p => p.People),
        houses = world.Realms.Select((r, i) => new[] { r.Gold, r.Strain, r.Ruler, (int)Diplomacy.Priority(world, i) }).ToArray(),
        wars = world.Wars.Select(p => new[] { p.A, p.B, p.Start }).ToArray(),
        trade = world.Pacts.Where(p => p.Trade).Select(p => new[] { p.A, p.B }).ToArray(),
        alliances = world.Pacts.Where(p => p.Alliance == true).Select(p => new[] { p.A, p.B, p.Until }).ToArray(),
        coalitions = diplomacy.Coalitions.ToArray(),
        opinions = diplomacy.Opinions.ToArray(),
        seal = world.SealHouse
    });
    if (world.Year is 0 or 50 or 100)
    {
        File.WriteAllBytes(Path.Combine(directory, $"year-{world.Year:000}.json"), Archive.Encode(world));
        Console.WriteLine($"Year {world.Year}: {world.Provinces.Select(p => p.Owner).Distinct().Count()} realms, {world.Wars.Count} wars, {world.Journal.Count} records.");
    }
    if (world.Year == Simulation.MaxYears) break;
    sim.Advance();
}
string payload = JsonSerializer.Serialize(new
{
    seed, world.Width, frames, world.Journal,
    capitals = world.Realms.Select(r => r.Capital), lines = world.Realms.Select(r => r.Line)
}, new JsonSerializerOptions(Archive.Json) { IgnoreReadOnlyProperties = false });
string template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "atlas.html"));
string path = Path.Combine(directory, "atlas.html");
File.WriteAllText(path, template.Replace("/*WORLD*/", payload));
Console.WriteLine(path);
return 0;
