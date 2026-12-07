using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

// 2026-12-07: six events added with the story rewrite were missing from the server's
// lists, so every batch that held one was rejected and the questionnaire could not open.
public class TelemetryEventNameTests
{
    private static string RepoPath(string relative) =>
        Path.Combine(Directory.GetParent(Application.dataPath).FullName, relative);

    private static HashSet<string> TrackedNames()
    {
        var names = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "\\bTrack\\(\\s*\"([a-z_]+)\""))
            {
                names.Add(match.Groups[1].Value);
            }
        }
        return names;
    }

    [Test]
    public void EveryTrackedEvent_ShouldBeAcceptedByTheIngestFunction()
    {
        string source = File.ReadAllText(RepoPath("supabase/functions/game-ingest-v2/index.ts"));
        Match list = Regex.Match(source, "allowedEvents = new Set\\(\\[(.*?)\\]\\)", RegexOptions.Singleline);
        Assert.IsTrue(list.Success, "allowedEvents list not found in game-ingest-v2.");
        var allowed = new HashSet<string>(Regex.Matches(list.Groups[1].Value, "\"([a-z_]+)\"").Cast<Match>().Select(m => m.Groups[1].Value));

        var tracked = TrackedNames();
        Assert.IsNotEmpty(tracked);
        CollectionAssert.IsEmpty(tracked.Where(name => !allowed.Contains(name)).OrderBy(name => name).ToList(),
            "game-ingest-v2 rejects a whole batch for one unknown event name.");
    }

    [Test]
    public void EveryTrackedEvent_ShouldPassTheLatestDatabaseCheck()
    {
        string migration = Directory.GetFiles(RepoPath("supabase/migrations"), "*.sql")
            .OrderBy(path => path, System.StringComparer.Ordinal)
            .Last(path => File.ReadAllText(path).Contains("add constraint telemetry_events_name_allowed"));
        Match check = Regex.Match(File.ReadAllText(migration),
            "add constraint telemetry_events_name_allowed check \\((.*?)\\);", RegexOptions.Singleline);
        Assert.IsTrue(check.Success, "telemetry_events_name_allowed not found in " + migration);
        var allowed = new HashSet<string>(Regex.Matches(check.Groups[1].Value, "'([a-z_]+)'").Cast<Match>().Select(m => m.Groups[1].Value));

        CollectionAssert.IsEmpty(TrackedNames().Where(name => !allowed.Contains(name)).OrderBy(name => name).ToList(),
            "telemetry_events_name_allowed in " + Path.GetFileName(migration) + " would reject these events.");
    }
}
