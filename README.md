# MemCleaner

A tiny Windows tray app that shows how much RAM is in use and frees memory on demand — handy right before
starting something RAM- or cache-hungry, like a large game or a build.

It's a single native exe (no .NET runtime needed) that stays light while it sits in the tray.

## Installing

Download `MemCleaner.exe` from the [latest release](../../releases/latest), copy it to a folder under
`C:\Program Files`, and run it from there. Copy it, don't move it: a moved file can keep permissions that let other
programs change it. It asks for administrator rights (UAC), which cleaning memory needs.

If you want it to start with Windows, you can skip the copying: run it from anywhere, right-click the tray icon →
**Start with Windows**, and it [copies itself](#using-it) to Program Files.

It runs on 64-bit Windows 10 version 1607 or later, and Windows 11.

To update, right-click the tray icon → **Exit**, delete `MemCleaner.exe`, copy the new one there and run it again.
Start with Windows keeps working as long as the exe stays in the same place.

You can also just run the new `MemCleaner.exe` from anywhere. It closes an older version that is running and, if Start
with Windows is on, replaces the older copy that starts with Windows and tells you so.

## Using it

The tray icon shows the percentage of RAM in use: green below 60%, amber up to 79%, red from 80%. A grey **?** means
Windows hasn't reported memory use yet. Hover it for used / total memory, the file cache size and when you last
cleaned.

To clean, click the icon, press **Ctrl+Alt+M**, right-click it → **Clean memory**, or launch the exe again; a
launch within 10 seconds of the last clean is ignored. If another app already uses Ctrl+Alt+M, MemCleaner says so
when it starts. A notification then shows what was freed, for example:

> **Freed 4.6 GB in 1.4 s**  
> RAM 72% → 64%  
> From apps 1.2 GB · From file cache 3.4 GB

**Freed** is how much RAM is completely free afterwards that wasn't before. **From apps** is memory running programs
were holding but not using; they get it back when they need it. **From file cache** is recently used files Windows
kept in RAM; they're read from disk again next time. Windows already counts the file cache as available, so clearing
it doesn't lower the RAM percentage, only freeing app memory does.

If a step of the clean fails, the notification starts with **Partly cleaned** and adds a **Failed:** line naming the
steps that didn't work.

**Start with Windows** (right-click menu) starts the tray at logon without a UAC prompt. Because it then runs as
administrator, it only works when the exe is in Program Files or Program Files (x86) and only administrators can
change it and its folders. MemCleaner checks that when you turn it on and each time it starts. You also have to be
logged in with the administrator account MemCleaner runs as: if you typed another account's password in the UAC
prompt, it can't be turned on.

If you turn it on while MemCleaner runs from somewhere else, it copies itself to `C:\Program Files\MemCleaner` and
starts from there at the next logon. An older copy that is already there is replaced; a newer one is kept and used
instead. The one you started keeps running until you exit it, and you can delete it afterwards. While MemCleaner runs,
its exe is locked, so no other program can swap the file before it's copied. A `dotnet build` doesn't copy itself,
because its exe needs the `.dll` files next to it.

While it sits in the tray it runs in Windows' efficiency mode, and it stops refreshing the icon while the PC is
locked. To close it, right-click the icon → **Exit**.

## Uninstalling

Run `MemCleaner.exe --uninstall` with the copy in Program Files, because it deletes the exe you run it with. It asks
for administrator rights (UAC) first. It closes the running tray app, removes its startup task and deletes the exe,
plus its `MemCleaner` folder if nothing else is in it. If Windows won't let it delete the exe right
away, the exe is deleted the next time you restart Windows instead, and the notification tells you so. If you run it
with another copy, the notification says where the installed one still is. The error logs in
`%ProgramData%\MemCleaner` and `%LocalAppData%\MemCleaner` are kept; delete those folders too if you don't need them.

The registration of the **MemCleaner** source in the Windows Event Log is kept too, so that old entries stay readable. To
remove it, run this in PowerShell as administrator:

```powershell
Remove-Item 'HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\Application\MemCleaner'
```

## What a clean does

1. Trims every process's working set
2. Empties the system file cache
3. Writes modified pages to disk
4. Purges the standby list (cached file data)
5. Combines identical memory pages
6. Flushes the registry's in-memory changes

Freed cache has to be read from disk again later, so MemCleaner never cleans on its own — run it right before you
need the room.

## Problems

Problems show as a notification and are written to `%ProgramData%\MemCleaner\error.log` and the Windows Event Log
(source **MemCleaner**). Only administrators can change that folder. If it was created in another way or is a link, only
the Event Log is used, so another program can't make MemCleaner write somewhere else. Problems before MemCleaner has
administrator rights go to `%LocalAppData%\MemCleaner\error.log`.

## Building

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download). The native exe also needs Visual Studio's
**Desktop development with C++** workload.

Check the style, run the tests, then build the exe into `publish`:

```shell
dotnet format MemCleaner.slnx --verify-no-changes --severity warn
dotnet test --solution MemCleaner.slnx -c Release
dotnet publish src/MemCleaner/MemCleaner.csproj -c Release -r win-x64 -o publish
```

Add `--coverage --coverage-output-format cobertura` to the test command to measure which code the tests reach. The
report is saved in `TestResults`.

Most tests use mocks, but some run against Windows itself: they work in temp folders, open hidden windows, register
disabled `MemCleaner test …` tasks in Task Scheduler, and clean up after themselves. The tests that open windows
or menus use an invisible desktop of their own, so they can't reach yours or a running MemCleaner.

Tests that would schedule a real delete at restart, clean memory or register the Event Log source are skipped when run
as administrator. Without administrator rights, most tests of the exe's file permissions and the ones for a linked log
file, an administrator-only log folder and the size of the file cache are skipped, because only administrators can
create those files and folders or read that size.

The `CompositionRoot` tests run the app's real wiring with only the Windows calls faked, so starting, clicking to clean
and uninstalling are tested end to end without touching the tray. Exit MemCleaner first if it's running from
`src\MemCleaner\bin\Release`, or the build can't replace the exe.

GitHub Actions checks the style, runs the tests and builds the exe for pushes and pull requests to `master`, skipping
changes that only touch Markdown files or `LICENSE`, and a version tag (`v1.2.3` or `1.2.3`) publishes a release. An
annotated tag's message (`git tag -a 1.2.3 -m "..."`) becomes the top of the release notes. Release exes carry a build
attestation, which you can check with `gh attestation verify MemCleaner.exe --repo rube200/MemCleaner`.

## License

[MIT](LICENSE)
