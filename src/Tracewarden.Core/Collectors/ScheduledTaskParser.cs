using System.Xml;
using System.Xml.Linq;

namespace Tracewarden.Core.Collectors;

public sealed record TaskAction(string? Command, string? Arguments, string? WorkingDirectory, string? ComClassId);

public sealed record TaskDefinition(
    IReadOnlyList<TaskAction> Actions,
    IReadOnlyList<string> Triggers,
    string? Principal,
    bool HighestPrivileges,
    bool Hidden,
    string? Author);

public static class ScheduledTaskParser
{
    private static readonly XmlReaderSettings SafeSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 8 * 1024 * 1024,
    };

    public static bool TryParse(string xml, out TaskDefinition definition, out string error)
    {
        definition = new TaskDefinition([], [], null, false, false, null);
        error = string.Empty;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml.TrimStart('\uFEFF')), SafeSettings);
            var root = XDocument.Load(reader).Root;
            if (root is null || root.Name.LocalName != "Task")
            {
                error = "The document is not a task definition.";
                return false;
            }

            definition = Read(root);
            return true;
        }
        catch (XmlException exception)
        {
            error = exception.Message;
            return false;
        }
    }

    private static TaskDefinition Read(XElement root)
    {
        var principal = Child(Child(root, "Principals"), "Principal");
        var settings = Child(root, "Settings");
        return new TaskDefinition(
            ChildElements(root, "Actions").Select(ReadAction).OfType<TaskAction>().ToList(),
            ChildElements(root, "Triggers").Select(DescribeTrigger).Distinct().ToList(),
            Text(principal, "UserId") ?? Text(principal, "GroupId"),
            string.Equals(Text(principal, "RunLevel"), "HighestAvailable", StringComparison.OrdinalIgnoreCase),
            string.Equals(Text(settings, "Hidden"), "true", StringComparison.OrdinalIgnoreCase),
            Text(Child(root, "RegistrationInfo"), "Author"));
    }

    private static TaskAction? ReadAction(XElement action) => action.Name.LocalName switch
    {
        "Exec" => new TaskAction(Text(action, "Command"), Text(action, "Arguments"), Text(action, "WorkingDirectory"), null),
        "ComHandler" => new TaskAction(null, Text(action, "Data"), null, Text(action, "ClassId")),
        _ => null,
    };

    private static string DescribeTrigger(XElement trigger)
    {
        var enabled = !string.Equals(Text(trigger, "Enabled"), "false", StringComparison.OrdinalIgnoreCase);
        var description = trigger.Name.LocalName switch
        {
            "LogonTrigger" => "At sign-in",
            "BootTrigger" => "At startup",
            "TimeTrigger" => "At a set time",
            "CalendarTrigger" => "On a schedule",
            "IdleTrigger" => "When idle",
            "EventTrigger" => "On an event",
            "RegistrationTrigger" => "When registered",
            "SessionStateChangeTrigger" => "On session change",
            "WnfStateChangeTrigger" => "On a system state change",
            var other => other,
        };
        return enabled ? description : $"{description} (off)";
    }

    private static XElement? Child(XElement? parent, string name) =>
        parent?.Elements().FirstOrDefault(element => element.Name.LocalName == name);

    private static IEnumerable<XElement> ChildElements(XElement parent, string name) => Child(parent, name)?.Elements() ?? [];

    private static string? Text(XElement? parent, string name)
    {
        var value = Child(parent, name)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
