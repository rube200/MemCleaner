namespace MemCleaner.Tray;

internal interface ITrayWindowListener
{
    void OnCleanRequested();

    void OnRemoteCleanRequested();

    void OnRefreshRequested();

    void OnCleanFinished();

    void OnMenuRequested(int x, int y);
}
