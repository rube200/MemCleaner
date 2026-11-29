namespace MemCleaner.Reporting;

internal readonly record struct Notification(string Title, string Text, NOTIFY_ICON_INFOTIP_FLAGS Flags);
