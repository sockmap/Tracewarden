using System.Xml.Linq;

namespace Tracewarden.Fixtures;

public static class TaskXml
{
    private static readonly XNamespace Namespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public static string Exec(string command, string? arguments = null, string user = "S-1-5-18", string trigger = "LogonTrigger", bool hidden = false)
    {
        var action = new XElement(Namespace + "Exec", new XElement(Namespace + "Command", command));
        if (arguments is not null)
        {
            action.Add(new XElement(Namespace + "Arguments", arguments));
        }

        return Document(user, trigger, hidden, action);
    }

    public static string ComHandler(string classId, string user = "S-1-5-18") =>
        Document(user, "CalendarTrigger", false, new XElement(Namespace + "ComHandler", new XElement(Namespace + "ClassId", classId)));

    private static string Document(string user, string trigger, bool hidden, params XElement[] actions)
    {
        var task = new XElement(
            Namespace + "Task",
            new XElement(Namespace + "Triggers", new XElement(Namespace + trigger, new XElement(Namespace + "Enabled", "true"))),
            new XElement(Namespace + "Principals", new XElement(Namespace + "Principal", new XElement(Namespace + "UserId", user))),
            new XElement(Namespace + "Settings", new XElement(Namespace + "Hidden", hidden ? "true" : "false")),
            new XElement(Namespace + "Actions", actions.Cast<object>().ToArray()));
        return $"<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n{task}";
    }
}
