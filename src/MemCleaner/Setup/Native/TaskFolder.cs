using Windows.Win32.System.TaskScheduler;
using MemCleaner.Platform.Native;

namespace MemCleaner.Setup.Native;

internal readonly unsafe ref struct TaskFolder(ITaskFolder* folder, SysFreeStringSafeHandle taskName) : IDisposable
{
    private const string RootFolder = @"\";
    private const int NoFlags = 0;
    private const int FirstAction = 1;
    private const int NotFound = unchecked((int)0x80070002);

    public static TaskFolder OpenRoot(string taskName)
    {
        TaskScheduler.CreateInstance<ITaskService>(out var created).ThrowOnFailure();
        using var service = new ComRef<ITaskService>(created);
        using var path = PInvoke.SysAllocString(RootFolder);
        service.Pointer->Connect(default, default, default, default);

        ITaskFolder* root;
        service.Pointer->GetFolder(path, &root);
        return new TaskFolder(root, PInvoke.SysAllocString(taskName));
    }

    public bool TryReadCommand(out string? command)
    {
        command = null;
        IRegisteredTask* registered;
        if (!Found(folder->GetTask(taskName, &registered)))
            return false;

        using var task = new ComRef<IRegisteredTask>(registered);
        using var definition = new ComRef<ITaskDefinition>(task.Pointer->Definition);
        using var actions = new ComRef<IActionCollection>(definition.Pointer->Actions);
        if (actions.Pointer->Count < FirstAction)
            return true;

        IAction* first;
        actions.Pointer->get_Item(FirstAction, &first);
        using var action = new ComRef<IAction>(first);
        if (action.Pointer->QueryInterface<IExecAction>(out var exec).Failed)
            return true;

        using var execAction = new ComRef<IExecAction>(exec);
        var path = execAction.Pointer->Path;
        try
        {
            command = path.ToString();
        }
        finally
        {
            Marshal.FreeBSTR(path);
        }

        return true;
    }

    public void Register(string definitionXml)
    {
        using var definition = PInvoke.SysAllocString(definitionXml);
        IRegisteredTask* registered;
        folder->RegisterTask(taskName, definition, (int)TASK_CREATION.TASK_CREATE_OR_UPDATE, default, default,
            TASK_LOGON_TYPE.TASK_LOGON_INTERACTIVE_TOKEN, default, &registered);
        using var task = new ComRef<IRegisteredTask>(registered);
    }

    public bool Delete()
    {
        return Found(folder->DeleteTask(taskName, NoFlags));
    }

    public void Dispose()
    {
        taskName.Dispose();
        new ComRef<ITaskFolder>(folder).Dispose();
    }

    private static bool Found(HRESULT result)
    {
        if (result.Value == NotFound)
            return false;

        result.ThrowOnFailure();
        return true;
    }
}
