using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace VungCachLy.E2E
{
    public sealed class SimResult
    {
        public string domain { get; set; }
        public string id { get; set; }
        public string status { get; set; }
        public string message { get; set; }
        public string evidence { get; set; }
    }

    public sealed class SimReport
    {
        public List<SimResult> results { get; set; }
        public int passed { get; set; }
        public int failed { get; set; }
        public int warned { get; set; }
    }

    public sealed class SimCollector
    {
        public const string Domain = "D7_E2ESim";
        public readonly List<SimResult> Results = new List<SimResult>();

        public void Pass(string id, string message, string evidence = "")
        {
            Results.Add(new SimResult { domain = Domain, id = id, status = "PASS", message = message, evidence = evidence ?? "" });
        }

        public void Fail(string id, string message, string evidence = "")
        {
            Results.Add(new SimResult { domain = Domain, id = id, status = "FAIL", message = message, evidence = evidence ?? "" });
        }

        public void Warn(string id, string message, string evidence = "")
        {
            Results.Add(new SimResult { domain = Domain, id = id, status = "WARN", message = message, evidence = evidence ?? "" });
        }

        public void Check(bool cond, string id, string passMsg, string failMsg, string evidence = "")
        {
            if (cond) Pass(id, passMsg, evidence);
            else Fail(id, failMsg, evidence);
        }

        public SimReport BuildReport()
        {
            int p = 0, f = 0, w = 0;
            foreach (var r in Results)
            {
                if (r.status == "PASS") p++;
                else if (r.status == "FAIL") f++;
                else if (r.status == "WARN") w++;
            }
            return new SimReport { results = Results, passed = p, failed = f, warned = w };
        }
    }

    internal static class Program
    {
        static int Main(string[] args)
        {
            string jsonPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--json" && i + 1 < args.Length)
                {
                    jsonPath = args[i + 1];
                    i++;
                }
            }

            var col = new SimCollector();
            RunSafe(col, "sim.core_suite", delegate { ScenariosCore.RunAll(col); });
            RunSafe(col, "sim.contracts_suite", delegate { ScenariosContracts.RunAll(col); });

            var report = col.BuildReport();
            if (!string.IsNullOrEmpty(jsonPath))
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var opts = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, opts));
            }

            foreach (var r in report.results)
            {
                Console.WriteLine(r.status.PadRight(4) + " " + r.id + ": " + r.message);
                if (!string.IsNullOrEmpty(r.evidence) && r.status != "PASS")
                    Console.WriteLine("     -> " + r.evidence);
            }
            Console.WriteLine("TOTAL: " + report.passed + " PASSED, " + report.failed + " FAILED, " + report.warned + " WARNED");
            return report.failed > 0 ? 1 : 0;
        }

        static void RunSafe(SimCollector col, string id, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                col.Fail(id, "Unhandled exception inside simulation suite: " + ex.GetType().Name, ex.Message);
            }
        }
    }
}
