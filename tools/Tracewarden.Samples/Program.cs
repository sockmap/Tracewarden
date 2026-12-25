using Tracewarden.Core.Reporting;
using Tracewarden.Fixtures;

var folder = Directory.CreateDirectory(args.Length == 0 ? "samples" : args[0]).FullName;
File.WriteAllText(Path.Combine(folder, "baseline.json"), Normalize(SnapshotSerializer.Serialize(SampleScenario.Baseline())));
File.WriteAllText(Path.Combine(folder, "incident.json"), Normalize(SnapshotSerializer.Serialize(SampleScenario.Later())));

static string Normalize(string json) => json.ReplaceLineEndings("\n") + "\n";
