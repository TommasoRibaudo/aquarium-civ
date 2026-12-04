using System;
using System.Diagnostics;
using System.IO;

namespace ExpeditionLab
{
    /// <summary>
    /// Runs the expedition balance lab (#451) and writes the curves.
    ///   dotnet run -c Release                   → docs/design/spikes/img/expedition-*.svg + img/expedition-data/*.csv
    ///   dotnet run -c Release -- --boxes 100    → fewer boxes per profile (quick tuning rounds)
    ///   dotnet run -c Release -- --out DIR      → elsewhere
    ///   dotnet run -c Release -- --only upgrades → only research 34's upgrade comparison
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string repo = FindRepo();
            string img = Path.Combine(repo, "docs/design/spikes/img");
            int boxes = 400;
            bool upgradesOnly = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--out" && i + 1 < args.Length) img = Path.GetFullPath(args[++i]);
                if (args[i] == "--boxes" && i + 1 < args.Length) boxes = int.Parse(args[++i]);
                if (args[i] == "--only" && i + 1 < args.Length && args[++i] == "upgrades") upgradesOnly = true;
            }
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            var sw = Stopwatch.StartNew();
            if (upgradesOnly) Report.UpgradesOnly(img, Path.Combine(img, "expedition-data"), boxes);
            else Report.All(img, Path.Combine(img, "expedition-data"), boxes);
            Console.WriteLine($"done in {sw.Elapsed.TotalSeconds:0.0} s → {img}");
            return 0;
        }

        static string FindRepo()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "docs"))) d = d.Parent;
            return d?.FullName ?? Directory.GetCurrentDirectory();
        }
    }
}
