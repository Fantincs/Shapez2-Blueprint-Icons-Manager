using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlueprintManager.History;
using BlueprintManager.Icons;
using BlueprintManager.Library;

internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        Check("new item goes first", () =>
        {
            var h = new RecentIconHistory(3);
            h.Add("icon:A"); h.Add("icon:B");
            return Seq(h) == "icon:B,icon:A";
        });
        Check("reused item moves to front without duplicate", () =>
        {
            var h = new RecentIconHistory(3);
            h.Add("icon:A"); h.Add("icon:B"); h.Add("icon:A");
            return Seq(h) == "icon:A,icon:B";
        });
        Check("capacity drops the oldest", () =>
        {
            var h = new RecentIconHistory(2);
            h.Add("icon:A"); h.Add("shape:CuCuCuCu"); h.Add("icon:C");
            return Seq(h) == "icon:C,shape:CuCuCuCu";
        });
        Check("empty slots are never recorded", () =>
        {
            var h = new RecentIconHistory(3);
            h.Add(null); h.Add(""); h.Add("icon:Empty");
            return h.Items.Count == 0;
        });
        Check("pasted set: first slot ends in front, empties skipped", () =>
        {
            var h = new RecentIconHistory(5);
            h.Add("icon:Z");
            h.AddAll(new[] { "icon:A", null, "icon:Empty", "shape:RuRuRuRu" });
            return Seq(h) == "icon:A,shape:RuRuRuRu,icon:Z";
        });
        Check("Changed fires only on real changes", () =>
        {
            var h = new RecentIconHistory(3);
            int changes = 0;
            h.Changed += () => changes++;
            h.Add("icon:A"); h.Add("icon:A"); h.Add("icon:Empty"); h.AddAll(new string[] { null });
            return changes == 1;
        });
        Check("loading saved items drops invalid entries, duplicates and overflow", () =>
        {
            var h = new RecentIconHistory(2, new List<string> { "icon:A", null, "icon:A", "icon:Empty", "icon:B", "icon:C" });
            return Seq(h) == "icon:A,icon:B";
        });

        Check("removing unusable entries frees their slots and saves once", () =>
        {
            var h = new RecentIconHistory(3, new[] { "icon:Gone", "icon:A", "shape:ZZZZ" });
            int changes = 0;
            h.Changed += () => changes++;
            h.RemoveAll(new[] { "icon:Gone", "shape:ZZZZ" });
            h.RemoveAll(new string[0]);
            return Seq(h) == "icon:A" && changes == 1;
        });

        Check("categories: one id per rule lands in the expected tab", () =>
            IconCategories.Classify("Number7") == "symbols" && IconCategories.Classify("ArrowUp") == "symbols"
            && IconCategories.Classify("Rocket_tier3B") == "rockets" && IconCategories.Classify("ConverterShape_RGB") == "exotic"
            && IconCategories.Classify("layout.Layout_TrainLauncher") == "trains" && IconCategories.Classify("RailPathGroup") == "trains"
            && IconCategories.Classify("layout.Foundation_2x3") == "platforms" && IconCategories.Classify("building.PumpDefaultVariant") == "transport"
            && IconCategories.Classify("building.VirtualStackerDefaultVariant") == "signals" && IconCategories.Classify("building.Splitter1To2Variant") == "transport"
            && IconCategories.Classify("building.CutterHalfVariant") == "buildings" && IconCategories.Classify("Folder") == "misc" && IconCategories.Classify("ConverterCategory") == "rockets"
            && IconCategories.Classify("ConverterVortex") == "exotic");
        Check("categories: unknown ids go to misc, Empty is on every tab", () =>
            IconCategories.Classify("SomeModIcon") == "misc"
            && IconCategories.IsShown("Empty", "trains") && IconCategories.IsShown("Rocket_tier0A", "all")
            && !IconCategories.IsShown("Rocket_tier0A", "trains"));
        Check("categories: every tab except 'all' has a tab icon and a matching rule key", () =>
            IconCategories.Tabs.Where(c => !c.IsAll).All(c => IconCategories.Classify(c.TabIconId) == c.Key));

        Check("library selection: ticking is ignored outside the mode, leaving the mode forgets ticks", () =>
        {
            var s = new LibrarySelection<string>();
            s.Toggle("a");
            bool ignored = s.Count == 0;
            s.SetActive(true); s.Toggle("a"); s.Toggle("b");
            bool ticked = s.Count == 2 && s.Contains("a");
            s.SetActive(false);
            return ignored && ticked && s.Count == 0 && !s.Contains("a");
        });
        Check("library selection: toggling twice unticks; Changed fires once per real change", () =>
        {
            var s = new LibrarySelection<string>();
            int changes = 0;
            s.Changed += () => changes++;
            s.SetActive(true); s.SetActive(true); s.Toggle("a"); s.Toggle("a"); s.Clear();
            return s.Count == 0 && changes == 3;
        });
        Check("library selection: companions follow ticking order, skip dragged and target", () =>
        {
            var s = new LibrarySelection<string>();
            s.SetActive(true);
            s.Toggle("c"); s.Toggle("a"); s.Toggle("folder"); s.Toggle("b");
            return string.Join(",", s.CompanionsOf("a", "folder")) == "c,b"
                && s.CompanionsOf("unticked", "folder").Count == 0;
        });

        // Optional: counts on a real export of the game icon ids (icon-study.json), when it exists.
        string persistent = Environment.GetEnvironmentVariable("SPZ2_PERSISTENT");
        string study = persistent == null ? null : Path.Combine(persistent, "BlueprintManager", "icon-study.json");
        if (study != null && File.Exists(study))
        {
            Check("categories: real export (225 ids) matches the study counts", () =>
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(study));
                var counts = doc.RootElement.GetProperty("Icons").EnumerateArray()
                    .Select(e => IconCategories.Classify(e.GetProperty("Id").GetString()) ?? "empty")
                    .GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
                string got = string.Join(",", counts.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
                Console.WriteLine($"      {got}");
                return got == "buildings=22,empty=1,exotic=14,misc=13,platforms=30,rockets=20,signals=35,symbols=18,trains=42,transport=30";
            });
        }
        else
        {
            Console.WriteLine("SKIP  categories: real export not found");
        }

        // The game refuses to start on a translation with an unclosed tag: placeholders must be self-closing (<count/>).
        Check("translations: same keys in every language, placeholders self-closing", () =>
        {
            string file = Path.Combine(AppContext.BaseDirectory, "translations.json");
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            string reference = null;
            bool ok = true;
            foreach (var language in doc.RootElement.EnumerateObject())
            {
                string keys = string.Join(",", language.Value.EnumerateObject().Select(p => p.Name).OrderBy(k => k, StringComparer.Ordinal));
                reference ??= keys;
                if (keys != reference)
                {
                    Console.WriteLine($"      {language.Name}: keys differ");
                    ok = false;
                }

                foreach (var entry in language.Value.EnumerateObject())
                {
                    string text = entry.Value.GetString() ?? "";
                    if (System.Text.RegularExpressions.Regex.IsMatch(text, "<(?![a-z][a-z0-9-]*/>)"))
                    {
                        Console.WriteLine($"      {language.Name} {entry.Name}: tag that is not <name/>");
                        ok = false;
                    }
                }
            }

            return ok && doc.RootElement.EnumerateObject().Count() == 13;
        });

        Console.WriteLine(_failures == 0 ? "All checks passed." : $"{_failures} check(s) FAILED.");
        return _failures == 0 ? 0 : 1;
    }

    private static string Seq(RecentIconHistory h) => string.Join(",", h.Items);

    private static void Check(string name, Func<bool> test)
    {
        bool ok = test();
        if (!ok) _failures++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    }
}
