using System.Runtime.InteropServices;
using MemCleaner.Platform.Native;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Setup.Native;

public sealed class ScheduledTasksTests : IDisposable
{
    private const string Command = @"C:\Windows\System32\rundll32.exe";
    private const string OtherCommand = @"C:\Windows\System32\cmd.exe";

    private const string DisabledTask = $"""
                                         <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                                             <Settings>
                                                 <Enabled>false</Enabled>
                                             </Settings>
                                             <Actions>
                                                 <Exec>
                                                     <Command>{Command}</Command>
                                                 </Exec>
                                             </Actions>
                                         </Task>
                                         """;

    private const string TaskWithoutActions = """
                                              <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                                                  <Settings>
                                                      <Enabled>false</Enabled>
                                                  </Settings>
                                                  <Actions>
                                                      <ComHandler>
                                                          <ClassId>{00000000-0000-0000-0000-000000000000}</ClassId>
                                                      </ComHandler>
                                                  </Actions>
                                              </Task>
                                              """;

    private readonly string _name = $"{App.Name} test {Guid.NewGuid():N}";

    private readonly ScheduledTasks _tasks = new();

    public ScheduledTasksTests()
    {
        Assert.True(new Com().Initialize().Succeeded);
    }

    public void Dispose()
    {
        _ = _tasks.Delete(_name);
        Assert.False(_tasks.TryReadCommand(_name, out _));
    }

    [Fact]
    public void TryReadCommand_MissingTask_ReturnsFalse()
    {
        Assert.False(_tasks.TryReadCommand(_name, out var command));
        Assert.Null(command);
    }

    [Fact]
    public void Delete_MissingTask_ReturnsFalse()
    {
        Assert.False(_tasks.Delete(_name));
    }

    [Fact]
    public void Register_ThenTryReadCommand_ReturnsTheProgram()
    {
        _tasks.Register(_name, DisabledTask);

        Assert.True(_tasks.TryReadCommand(_name, out var command));
        Assert.Equal(Command, command);
    }

    [Fact]
    public void TryReadCommand_TaskThatDoesNotStartAProgram_IsFoundWithoutACommand()
    {
        _tasks.Register(_name, TaskWithoutActions);

        Assert.True(_tasks.TryReadCommand(_name, out var command));
        Assert.Null(command);
    }

    [Fact]
    public void Register_Twice_UpdatesTheTask()
    {
        _tasks.Register(_name, DisabledTask);
        _tasks.Register(_name, DisabledTask.Replace(Command, OtherCommand));

        Assert.True(_tasks.TryReadCommand(_name, out var command));
        Assert.Equal(OtherCommand, command);
    }

    [Fact]
    public void Register_InvalidDefinition_Throws()
    {
        var error = Assert.Throws<COMException>(() => _tasks.Register(_name, "<Task/>"));

        Assert.False(string.IsNullOrEmpty(error.Message));
        Assert.False(_tasks.TryReadCommand(_name, out _));
    }

    [Fact]
    public void Delete_RegisteredTask_RemovesIt()
    {
        _tasks.Register(_name, DisabledTask);

        Assert.True(_tasks.Delete(_name));
        Assert.False(_tasks.TryReadCommand(_name, out _));
    }
}
