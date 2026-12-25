using System.Text.Json;
using Tracewarden.Core.Comparison;
using Tracewarden.Core.Model;

namespace Tracewarden.Core.Reporting;

public sealed class HtmlReport
{
    public const string DataSlot = """<script id="tracewarden-data" type="application/json"></script>""";

    private readonly string _head;
    private readonly string _tail;

    public HtmlReport(string template)
    {
        var position = template.IndexOf(DataSlot, StringComparison.Ordinal);
        if (position < 0)
        {
            throw new ArgumentException("The report template has no data slot.", nameof(template));
        }

        _head = template[..position];
        _tail = template[(position + DataSlot.Length)..];
    }

    public string Render(Snapshot snapshot) => Render(new { Kind = "snapshot", Snapshot = snapshot });

    public string Render(SnapshotDiff diff) => Render(new { Kind = "diff", Diff = diff });

    private string Render(object payload)
    {
        var json = JsonSerializer.Serialize(payload, SnapshotSerializer.CompactOptions);
        return $"{_head}{DataSlot.Replace("></", $">{json}</", StringComparison.Ordinal)}{_tail}";
    }
}
