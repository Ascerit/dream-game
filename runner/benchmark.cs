using Chronicle;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

namespace Experiment;

internal static class Benchmark
{
    private static readonly int[] Seeds = { 42, 137, 281, 503, 911, 1234, 2026, 4099, 7919, 12345 };

    internal static void Run(string output)
    {
        // Warm up the runtime, serializer and all three world sizes before timing.
        foreach (int count in new[] { 4, 12, 30 })
            _ = Measure(count, 97);

        var rows = new List<string>
        {
            "countries,seed,year,active,largest_provinces,war_starts,peace_events,trade_starts,successions,annexations,restorations,vetoes,events,elapsed_ms,allocated_bytes,save_bytes,load_ms,sha256"
        };
        foreach (int count in new[] { 4, 12, 30 })
            foreach (int seed in Seeds)
                rows.AddRange(Measure(count, seed));
        File.WriteAllLines(Path.Combine(output, "runs.csv"), rows);
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"30 campaigns, 30 replays and 30 restored continuations OK. Peak working set {process.PeakWorkingSet64 / 1048576.0:F1} MiB.");
        CheckDistribution(output);
    }

    // Both versions start with the same geography, people, resources and generator position.
    private static void CheckDistribution(string output)
    {
        var starts = File.ReadAllLines("reports/diplomacy/starts.csv");
        var baseline = File.ReadAllLines("reports/century/stress.csv");
        if (starts.Length != 1001 || baseline.Length != 3001) throw new InvalidDataException("Incomplete reference files.");
        const string fields = "active,largest_provinces,war_starts,third_fronts,vetoes,annexations,restorations," +
            "repeat_wars,realm_years,peaceful_realm_years,trade_starts";
        var rows = new List<string>
        {
            "seed,year,old_" + fields.Replace(",", ",old_") + ",new_" + fields.Replace(",", ",new_") +
            ",alliances,coalitions,allied_aid,coalition_aid,compensations,mediations"
        };
        int belowTarget = 0;
        for (int seed = 1; seed <= 1000; seed++)
        {
            var control = Simulation.CreateBaseline(30, seed);
            var initial = Archive.Encode(control.State);
            if (starts[seed] != $"{seed},{Convert.ToHexString(SHA256.HashData(initial))}")
                throw new InvalidDataException($"Initial state changed for seed {seed}.");
            var trial = Simulation.Create(30, seed);
            var oldStats = new CampaignStats(control.State);
            var newStats = new CampaignStats(trial.State);
            for (int year = 1; year <= Simulation.MaxYears; year++)
            {
                control.Advance();
                trial.Advance();
                oldStats.Record();
                newStats.Record();
                if (year is not (50 or 75 or 100)) continue;
                string prefix = $"{seed},{year},{oldStats.OriginalFields()}";
                if (baseline[rows.Count] != prefix)
                    throw new InvalidDataException($"Control diverged for seed {seed}, year {year}.");
                if (newStats.Active < 20 && year == 100) belowTarget++;
                rows.Add($"{prefix},{oldStats.Extras()},{newStats.OriginalFields()},{newStats.Extras()}," +
                    newStats.DiplomaticEvents());
            }
        }
        File.WriteAllLines(Path.Combine(output, "comparison.csv"), rows);
        Console.WriteLine($"1000 initial hashes and 3000 baseline rows matched. Below 20 realms by year 100: {belowTarget}.");
    }

    private sealed class CampaignStats(World state)
    {
        private readonly int[] land = new int[state.Realms.Length];
        private int realmYears, peacefulYears;
        internal int Active => land.Count(n => n > 0);

        internal void Record()
        {
            Array.Clear(land);
            foreach (var province in state.Provinces) land[province.Owner]++;
            int active = Active;
            realmYears += active;
            uint fighters = 0;
            foreach (var war in state.Wars) fighters |= (1u << war.A) | (1u << war.B);
            peacefulYears += active - System.Numerics.BitOperations.PopCount(fighters);
        }

        private int Count(EventKind kind) => state.Journal.Count(e => e.Kind == kind);
        private IEnumerable<Entry> Starts => state.Journal.Where(e => e.Kind is EventKind.Expansion or EventKind.Claim);

        internal string OriginalFields()
        {
            int third = Starts.Count(e => e.Value >= 2);
            if (third > 0) throw new InvalidOperationException($"Unexpected third declaration, seed {state.Seed}.");
            return string.Join(",", Active, land.Max(), Starts.Count(), third, Count(EventKind.CouncilVeto));
        }

        internal string Extras()
        {
            int distinct = Starts.Select(e => (Math.Min(e.A, e.B), Math.Max(e.A, e.B))).Distinct().Count();
            return string.Join(",", Count(EventKind.Annexation), Count(EventKind.Independence),
                Starts.Count() - distinct, realmYears, peacefulYears, Count(EventKind.Trade));
        }

        internal string DiplomaticEvents() => string.Join(",", Count(EventKind.Alliance), Count(EventKind.Coalition),
            Count(EventKind.AlliedAid), Count(EventKind.CoalitionAid), Count(EventKind.Compensation), Count(EventKind.Mediation));
    }

    private static string[] Measure(int count, int seed)
    {
        var simulation = Simulation.Create(count, seed);
        var state = simulation.State;
        var rows = new string[2];
        long allocated = 0;
        var timer = new Stopwatch();
        Simulation? restored = null;
        for (int step = 0; step < 2; step++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            for (int i = 0; i < 50; i++) simulation.Advance();
            timer.Stop();
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            byte[] data = Archive.Encode(state);
            var load = Stopwatch.StartNew();
            var loaded = Archive.Resume(data);
            load.Stop();
            CheckSame(data, loaded, "load");
            if (step == 0) restored = loaded;

            var groups = state.Provinces.GroupBy(x => x.Owner).Select(g => g.Count()).ToArray();
            int Events(EventKind kind) => state.Journal.Count(x => x.Kind == kind);
            rows[step] = string.Join(",", count, seed, state.Year, groups.Length, groups.Max(),
                Events(EventKind.Claim) + Events(EventKind.Expansion), Events(EventKind.Peace),
                Events(EventKind.Trade), Events(EventKind.Succession), Events(EventKind.Annexation),
                Events(EventKind.Independence), Events(EventKind.CouncilVeto), state.Journal.Count,
                timer.Elapsed.TotalMilliseconds.ToString("F4", CultureInfo.InvariantCulture), allocated,
                data.Length, load.Elapsed.TotalMilliseconds.ToString("F4", CultureInfo.InvariantCulture),
                Convert.ToHexString(SHA256.HashData(data)));
        }

        var replay = Simulation.Create(count, seed);
        while (replay.State.Year < 100) replay.Advance();
        while (restored!.State.Year < 100) restored.Advance();
        var final = Archive.Encode(state);
        CheckSame(final, replay, "repeat");
        CheckSame(final, restored, "continuation");
        return rows;
    }

    private static void CheckSame(byte[] expected, Simulation simulation, string phase)
    {
        if (!expected.AsSpan().SequenceEqual(Archive.Encode(simulation.State)))
            throw new InvalidDataException($"State diverged during {phase} for seed {simulation.State.Seed}.");
    }
}
