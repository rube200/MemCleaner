namespace MemCleaner.Reporting;

internal sealed class RepeatFilter(TimeProvider time)
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(5);

    private int _heldBack;
    private string? _lastKey;
    private string? _lastMessage;
    private long _lastReported;

    public bool ShouldReport(string key, string message, out string note)
    {
        if (key == _lastKey && time.GetElapsedTime(_lastReported) < Quiet)
        {
            _heldBack++;
            note = "";
            return false;
        }

        note = _heldBack == 0 ? ""
            : key == _lastKey ? $"\n(It also happened {Times(_heldBack)} since the last report.)"
            : $"\n(Before this, \"{_lastMessage}\" happened {Times(_heldBack)}.)";

        _lastKey = key;
        _lastMessage = message;
        _lastReported = time.GetTimestamp();
        _heldBack = 0;
        return true;
    }

    private static string Times(int count)
    {
        return count == 1 ? "1 more time" : $"{count} more times";
    }
}
