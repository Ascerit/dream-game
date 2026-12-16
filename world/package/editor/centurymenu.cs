using System.Diagnostics;
using System.Linq;
using UnityEditor;

namespace Chronicle.Editor
{
    internal static class CenturyMenu
    {
        [MenuItem("Tools/Chronicle/Simulate 100 years")]
        private static void Run()
        {
            var simulation = Simulation.Create(30, 42);
            var timer = new Stopwatch();
            var world = simulation.State;
            for (int step = 0; step < 2; step++)
            {
                timer.Start();
                for (int year = 0; year < 50; year++) simulation.Advance();
                timer.Stop();
                int countries = world.Provinces.Select(p => p.Owner).Distinct().Count();
                UnityEngine.Debug.Log($"Мир {world.Seed}, год {world.Year}. Стран — {countries}, " +
                    $"жителей — {world.Provinces.Sum(p => p.People)}, событий — {world.Journal.Count}. " +
                    $"Расчёт с начала кампании — {timer.Elapsed.TotalMilliseconds:F2} мс.");
            }
        }
    }
}
