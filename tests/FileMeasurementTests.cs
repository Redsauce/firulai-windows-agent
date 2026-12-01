using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;

[assembly: AssemblyProduct("Unrelated sample product")]
[assembly: AssemblyCompany("Sample publisher")]
[assembly: AssemblyFileVersion("2.3.4.5")]

namespace RsAgent
{
    internal static class FileMeasurementTests
    {
        private static int checks;
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            checks++;
        }

        public static void Main()
        {
            var content = new byte[] { 0, 255, 26, 13, 10, 42 };
            var budget = new InventoryCollector.FileMeasurementBudget(100, 1, 10000);
            var measured = budget.Measure(new MemoryStream(content), DateTime.UtcNow);
            using (var sha = SHA256.Create())
                Check(measured["file_sha256"] == BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant(), "Observe exact bytes.");
            Check(measured["file_size_bytes"] == "6", "Observe full size.");
            Check(measured.Count == 4 && !measured.ContainsKey("verified"), "Observation supplies no verification verdict.");
            Check(budget.Measure(new MemoryStream(content), DateTime.UtcNow).Count == 0, "File quota is shared.");
            Check(new InventoryCollector.FileMeasurementBudget(2, 1, 10000).Measure(new MemoryStream(content), DateTime.UtcNow).Count == 0, "Oversized file stays unknown.");
            Check(new InventoryCollector.FileMeasurementBudget(100, 1, 0).Measure(new MemoryStream(content), DateTime.UtcNow).Count == 0, "Expired time budget stays unknown.");

            var root = Path.Combine(Path.GetTempPath(), "measurement-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var file = Path.Combine(root, "sample.dll");
            try
            {
                File.Copy(Assembly.GetExecutingAssembly().Location, file);
                var method = typeof(InventoryCollector).GetMethod("CollectApplicationLibrariesWithBudget", BindingFlags.NonPublic | BindingFlags.Static);
                var shared = new InventoryCollector.FileMeasurementBudget(96 * 1024 * 1024, 1, 10000);
                var observations = new List<Dictionary<string, string>>((IEnumerable<Dictionary<string, string>>)method.Invoke(null, new object[] { root, shared }));
                Check(observations.Count == 1, "Actual installed-file observation is emitted.");
                Check(observations[0]["product_name"] == "Unrelated sample product", "Version resource metadata survives.");
                using (var sha = SHA256.Create())
                    Check(observations[0]["file_sha256"] == BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-", "").ToLowerInvariant(), "Real file fingerprint matches.");
                var second = new List<Dictionary<string, string>>((IEnumerable<Dictionary<string, string>>)method.Invoke(null, new object[] { root, shared }));
                Check(second.Count == 1 && !second[0].ContainsKey("file_sha256"), "Exhausted budget preserves legacy metadata.");
                using (var writer = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var locked = new List<Dictionary<string, string>>((IEnumerable<Dictionary<string, string>>)method.Invoke(null, new object[] { root, new InventoryCollector.FileMeasurementBudget() }));
                    Check(locked.Count == 0, "Locked file supplies no ambiguous observation.");
                }
            }
            finally
            {
                File.Delete(file);
                Directory.Delete(root);
            }
            Console.WriteLine(checks + " file measurement checks passed.");
        }
    }
}
