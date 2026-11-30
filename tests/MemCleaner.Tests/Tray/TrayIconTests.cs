using System.Linq;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Tray;

public sealed class TrayIconTests
{
    private static readonly HWND Owner = (HWND)(nint)0x42;

    private static readonly NOTIFY_ICON_MESSAGE[] AddWithVersion =
        [NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_SETVERSION];

    private static readonly Notification Balloon =
        new("Freed 1.0 GB in 1.0 s", "RAM 50% → 40%", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO);

    private readonly TrayIcon _icon;
    private readonly IconFactoryMock _icons = new();
    private readonly ReportingMock _reporting = new();
    private readonly NotifyIconShellMock _shell = new();

    public TrayIconTests()
    {
        _icon = new TrayIcon(_reporting.Reporter, _shell, _icons);
        _icon.Attach(Owner);
    }

    [Fact]
    public void Update_First_AddsTheIconAndTurnsOnModernCallbacks()
    {
        _icon.Update(50, "tip");

        Assert.Equal(AddWithVersion, _shell.Messages);
        var (percent, owner, picture) = Assert.Single(_icons.Created);
        Assert.Equal((50, Owner), (percent, owner));
        var add = _shell.Calls[0];
        Assert.Equal((Owner, picture, "tip"), (add.Owner, add.Icon, add.Tip));
        Assert.Equal(PInvoke.NOTIFYICON_VERSION_4, _shell.Calls[1].Version);
        Assert.True(_icon.ModernCallbacks);
    }

    [Fact]
    public void Update_WhenModernCallbacksAreRefused_UsesClassicOnes()
    {
        _shell.Fail(NOTIFY_ICON_MESSAGE.NIM_SETVERSION);

        _icon.Update(50, "tip");

        Assert.False(_icon.ModernCallbacks);
    }

    [Fact]
    public void Update_SameReading_SendsNothing()
    {
        _icon.Update(50, "tip");

        _icon.Update(50, "tip");

        Assert.Equal(AddWithVersion, _shell.Messages);
        _ = Assert.Single(_icons.Created);
    }

    [Fact]
    public void Update_NewTooltip_ModifiesWithoutRedrawing()
    {
        _icon.Update(50, "tip");

        _icon.Update(50, "new tip");

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_MODIFY, _shell.Calls[^1].Message);
        Assert.Equal("new tip", _shell.Calls[^1].Tip);
        _ = Assert.Single(_icons.Created);
    }

    [Fact]
    public void Update_NewPercent_RedrawsAndDestroysTheOldPicture()
    {
        _icon.Update(50, "tip");
        var old = _icons.Created[0].Icon;

        _icon.Update(60, "tip");

        Assert.Equal(old, Assert.Single(_icons.Destroyed));
        Assert.Equal(_icons.Created[1].Icon, _shell.Calls[^1].Icon);
        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_MODIFY, _shell.Calls[^1].Message);
    }

    [Fact]
    public void Update_WhenModifyFails_AddsTheIconAgain()
    {
        _icon.Update(50, "tip");
        _shell.Fail(NOTIFY_ICON_MESSAGE.NIM_MODIFY);

        _icon.Update(50, "new tip");

        NOTIFY_ICON_MESSAGE[] expected =
        [
            NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_SETVERSION, NOTIFY_ICON_MESSAGE.NIM_MODIFY,
            NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_SETVERSION
        ];
        Assert.Equal(expected, _shell.Messages);
    }

    [Fact]
    public void Update_WhenTheIconIsAlreadyThere_ModifiesItWithoutAskingForCallbacks()
    {
        _shell.Fail(NOTIFY_ICON_MESSAGE.NIM_ADD);

        _icon.Update(50, "tip");

        NOTIFY_ICON_MESSAGE[] expected = [NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_MODIFY];
        Assert.Equal(expected, _shell.Messages);
        Assert.False(_icon.ModernCallbacks);
    }

    [Fact]
    public void Update_WhenTheShellRefusesBoth_TriesAddingAgainNextTime()
    {
        _shell.Fail(NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_MODIFY);
        _icon.Update(50, "tip");
        _shell.Recover();

        _icon.Update(50, "tip");

        NOTIFY_ICON_MESSAGE[] expected =
        [
            NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_MODIFY, NOTIFY_ICON_MESSAGE.NIM_ADD,
            NOTIFY_ICON_MESSAGE.NIM_SETVERSION
        ];
        Assert.Equal(expected, _shell.Messages);
    }

    [Fact]
    public void Update_WhenTheNewPictureCannotBeDrawn_KeepsTheOldOne()
    {
        _icon.Update(50, "tip");
        _icons.Fails = true;

        _icon.Update(60, "tip");

        Assert.Equal(AddWithVersion, _shell.Messages);
        Assert.Empty(_icons.Destroyed);
    }

    [Fact]
    public void Update_WhenNoPictureCanBeDrawn_StillAddsTheIcon()
    {
        _icons.Fails = true;

        _icon.Update(50, "tip");

        Assert.Equal(AddWithVersion, _shell.Messages);
        Assert.True(_shell.Calls[0].Icon.IsNull);
    }

    [Fact]
    public void InvalidatePicture_RedrawsTheSamePercent()
    {
        _icon.Update(50, "tip");

        _icon.InvalidatePicture();
        _icon.Update(50, "tip");

        Assert.Equal(2, _icons.Created.Count);
        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_MODIFY, _shell.Calls[^1].Message);
    }

    [Fact]
    public void ExplorerRestarted_AddsAndRedrawsTheIconAgain()
    {
        _icon.Update(50, "tip");

        _icon.ExplorerRestarted();
        _icon.Update(50, "tip");

        Assert.Equal(2, _icons.Created.Count);
        Assert.Equal(AddWithVersion, _shell.Messages.Skip(2));
    }

    [Fact]
    public void Show_BeforeTheIconIsAdded_WaitsUntilItIs()
    {
        _icon.Show(Balloon);
        Assert.Empty(_shell.Calls);

        _icon.Update(50, "tip");

        AssertBalloonSent(_shell.Calls[^1]);
        Assert.Equal(3, _shell.Calls.Count);
    }

    [Fact]
    public void Show_WhenTheIconIsThere_ShowsRightAway()
    {
        _icon.Update(50, "tip");

        _icon.Show(Balloon);

        AssertBalloonSent(_shell.Calls[^1]);
    }

    [Fact]
    public void Show_WhenTheShellRefuses_ShowsItOnceTheIconIsBack()
    {
        _icon.Update(50, "tip");
        _shell.Fail(NOTIFY_ICON_MESSAGE.NIM_MODIFY);
        _icon.Show(Balloon);
        _shell.Recover();

        _icon.Update(50, "tip");

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_ADD, _shell.Calls[^3].Message);
        AssertBalloonSent(_shell.Calls[^1]);
    }

    [Fact]
    public void Attach_SendsProblemReportsToTheTray()
    {
        _icon.Update(50, "tip");

        _reporting.Reporter.Report("Title", "message", Severity.Warning);

        Assert.Empty(_reporting.Notifier.Shown);
        Assert.Equal(("Title", "message"), (_shell.Calls[^1].InfoTitle, _shell.Calls[^1].Info));
    }

    [Fact]
    public void Remove_DeletesTheIconAndSendsReportsStandaloneAgain()
    {
        _icon.Update(50, "tip");

        _icon.Remove();
        _reporting.Reporter.Report("Title", "message", Severity.Warning);

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_DELETE, _shell.Calls[^1].Message);
        Assert.Equal(_icons.Created[0].Icon, Assert.Single(_icons.Destroyed));
        Assert.Equal(0, _icons.Releases);
        Assert.Equal("message", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Remove_WithoutAPicture_DestroysNothing()
    {
        _icon.Remove();

        Assert.Empty(_icons.Destroyed);
        Assert.Equal(0, _icons.Releases);
    }

    [Fact]
    public void Close_RemovesTheIconAndFreesTheDrawingCache()
    {
        _icon.Update(50, "tip");

        _icon.Close();

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_DELETE, _shell.Calls[^1].Message);
        Assert.Equal(_icons.Created[0].Icon, Assert.Single(_icons.Destroyed));
        Assert.Equal(1, _icons.Releases);
    }

    [Fact]
    public void Remove_ThenUpdate_AddsAndRedrawsTheIcon()
    {
        _icon.Update(50, "tip");
        _icon.Remove();

        _icon.Update(50, "tip");

        Assert.Equal(2, _icons.Created.Count);
        Assert.Equal(AddWithVersion, _shell.Messages.Skip(3));
    }

    private static void AssertBalloonSent(NotifyIconShellMock.Sent sent)
    {
        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_MODIFY, sent.Message);
        Assert.Equal(NOTIFY_ICON_DATA_FLAGS.NIF_INFO, sent.Flags);
        Assert.Equal((Balloon.Title, Balloon.Text), (sent.InfoTitle, sent.Info));
    }
}
