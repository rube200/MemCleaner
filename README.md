# MemCleaner

A tiny Windows tray app that shows how much RAM is in use and frees memory on demand — handy right before
starting something RAM- or cache-hungry, like a large game or a build.

It's a single native exe (no .NET runtime needed) that stays light while it sits in the tray.

## Installing

Download `MemCleaner.exe` from the [latest release](../../releases/latest), put it in a folder under
`C:\Program Files`, and run it. It asks for administrator rights (UAC), which cleaning memory needs.

It runs on 64-bit Windows 10 version 1607 or later, and Windows 11.

To update, right-click the tray icon → **Exit**, replace `MemCleaner.exe` with the new one and run it again. Start
with Windows keeps working as long as the exe stays in the same place.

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
administrator, it only works when the exe is in Program Files or Program Files (x86), where other programs can't
replace it. It needs an administrator account: a standard account gets a UAC prompt at every logon instead.

While it sits in the tray it runs in Windows' efficiency mode, and it stops refreshing the icon while the PC is
locked. To close it, right-click the icon → **Exit**.

## Uninstalling

Run `MemCleaner.exe --uninstall`; it asks for administrator rights (UAC) first. It closes the running tray app,
removes its startup task and deletes the exe, plus its `MemCleaner` folder if nothing else is in it. If Windows won't
let it delete the exe right away, the exe is deleted the next time you restart Windows instead, and the notification
tells you so. The error log in `%LocalAppData%\MemCleaner` is kept; delete that folder too if you don't need it.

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

Problems show as a notification and are written to `%LocalAppData%\MemCleaner\error.log` and the Windows Event Log
(source **MemCleaner**).

## Building

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download). The native exe also needs Visual Studio's
**Desktop development with C++** workload.

Check the style, run the tests, then build the exe into `publish`:

```shell
dotnet format MemCleaner.slnx --verify-no-changes --severity warn
dotnet test --solution MemCleaner.slnx -c Release
dotnet publish src/MemCleaner/MemCleaner.csproj -c Release -r win-x64 -o publish
```

Most tests use mocks, but some run against Windows itself: they work in temp folders, open a hidden window, register
disabled `MemCleaner test …` tasks in Task Scheduler, and clean up after themselves. Tests that would schedule a real
delete at restart, clean memory or register the Event Log source are skipped when run as administrator. The
`CompositionRoot` tests run the app's real wiring with only the Windows calls faked, so starting, clicking to clean
and uninstalling are tested end to end without touching the tray. Exit MemCleaner first if it's running from
`src\MemCleaner\bin\Release`, or the build can't replace the exe.

GitHub Actions checks the style, runs the tests and builds the exe for pushes and pull requests to `master`, skipping
changes that only touch Markdown files or `LICENSE`, and a version tag (`v1.2.3` or `1.2.3`) publishes a release. An
annotated tag's message (`git tag -a 1.2.3 -m "..."`) becomes the top of the release notes. Release exes carry a build
attestation, which you can check with `gh attestation verify MemCleaner.exe --repo rube200/MemCleaner`.

## License

[MIT](LICENSE)
