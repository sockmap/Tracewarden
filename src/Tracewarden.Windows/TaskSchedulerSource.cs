using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using Tracewarden.Core.Model;
using Tracewarden.Core.Sources;

namespace Tracewarden.Windows;

public sealed class TaskSchedulerSource : IScheduledTaskSource
{
    private const int IncludeHiddenTasks = 1;
    private const string ServiceName = "Task Scheduler";

    public TaskListing ReadTasks()
    {
        var tasks = new List<RegisteredTask>();
        var gaps = new List<SourceGap>();
        try
        {
            var type = Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!;
            dynamic service = Activator.CreateInstance(type)!;
            service.Connect();
            ReadFolder(service.GetFolder(@"\"), tasks, gaps);
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            gaps.Add(CreateGap(ServiceName, exception));
        }

        return new TaskListing(tasks, gaps);
    }

    private static void ReadFolder(dynamic folder, List<RegisteredTask> tasks, List<SourceGap> gaps)
    {
        string path = folder.Path;
        try
        {
            foreach (dynamic task in folder.GetTasks(IncludeHiddenTasks))
            {
                ReadTask(task, path, tasks, gaps);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            gaps.Add(CreateGap(path, exception));
        }

        try
        {
            foreach (dynamic child in folder.GetFolders(0))
            {
                ReadFolder(child, tasks, gaps);
            }
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            gaps.Add(CreateGap($"{path} (subfolders)", exception));
        }
    }

    private static void ReadTask(dynamic task, string folder, List<RegisteredTask> tasks, List<SourceGap> gaps)
    {
        var location = folder;
        try
        {
            location = (string)task.Path;
            tasks.Add(new RegisteredTask(location, (string)task.Xml, (bool)task.Enabled));
        }
        catch (Exception exception) when (IsReadFailure(exception))
        {
            gaps.Add(CreateGap(location, exception));
        }
    }

    private static bool IsReadFailure(Exception exception) =>
        exception is COMException or UnauthorizedAccessException or IOException or RuntimeBinderException;

    private static SourceGap CreateGap(string location, Exception exception)
    {
        var reason = exception is UnauthorizedAccessException ? GapReason.AccessDenied : GapReason.Failed;
        return new SourceGap(location, reason, exception.Message.Trim());
    }
}
