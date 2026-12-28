# Issue 1587

Repro for [issue 1587](https://github.com/nunit/nunit3-vs-adapter/issues/1587): Cancel in Visual Studio Test Explorer
does not run `finally`, `TearDown` or `OneTimeTearDown`. The test code is from the issue.

## Manual repro

1. Run `LongRunningTest`. It never ends by itself.
2. Cancel the run once `C:\Temp\nunit-cancel.log` has `Test started`.
3. Check the log. A cooperative cancel adds the `finally`, `TearDown` and `OneTimeTearDown` lines.

`.runsettings` sets NUnit `Verbosity` 5. The adapter then writes `Cancel requested at ...` to the Tests output pane
when the host asks it to cancel.

## Requirements for the harness

1. Windows. The harness sends console Ctrl+C events and drives Visual Studio through DTE.
2. .NET 10 SDK or later.
3. Visual Studio 2026 (18.x), for the Test Explorer run.
4. `te-dump`, which starts Visual Studio and runs Test Explorer:
   `dotnet tool install -g NUnit.Tools.TestExplorerDump`
5. Python 3 with pywin32, for `vs_cancel.py`: `pip install pywin32`
6. The folder `C:\Temp`. The test writes `C:\Temp\nunit-cancel.log`.

## Harness

Run everything from this folder. Build first with `dotnet build`.

| Command                                                            | What it does                                                               |
|--------------------------------------------------------------------|----------------------------------------------------------------------------|
| `dotnet run --project harness/IdeCancel -- bin/Debug/net10.0/Issue1587.dll cancel` | Runs through vstest.console like an IDE, then `CancelTestRun` (what VS Code does) |
| `dotnet run --project harness/IdeCancel -- bin/Debug/net10.0/Issue1587.dll abort`  | Same, then `AbortTestRun`                                                  |
| `python harness/ctrlc.py . dotnet test --no-build`                 | `dotnet test` (VSTest), then Ctrl+C                                         |
| `python harness/ctrlc.py . dotnet vstest bin/Debug/net10.0/Issue1587.dll` | `dotnet vstest`, then Ctrl+C                                         |
| `python harness/ctrlc.py harness/Mtp dotnet test`                  | The same test on Microsoft.Testing.Platform, then Ctrl+C                    |
| `te-dump start`, then `python harness/vs_cancel.py <pid>`          | Visual Studio Test Explorer: Run All, then Cancel (`TestExplorer.CancelTests`) |

Each command prints the log. `vs_cancel.py` also prints the Tests output pane. Close Visual Studio afterwards with
`te-dump close --pid <pid>`. Delete `.vs`, `bin` and `obj` before `te-dump start`.

## Results

Microsoft.NET.Test.Sdk 18.13.0, NUnit3TestAdapter 6.4.0, NUnit 5.1.0-beta.1, net10.0, Visual Studio 18.12.2.

| Host                                | Teardowns ran | Notes                                                                     |
|-------------------------------------|---------------|---------------------------------------------------------------------------|
| Visual Studio Test Explorer, Cancel | No            | Tests pane: `Test run aborted`. No `Cancel requested` from the adapter    |
| IdeCancel `cancel`                  | Yes           | The adapter's cooperative stop ends the run within about 120 ms           |
| IdeCancel `abort`                   | No            | testhost is killed, the same result as Visual Studio                       |
| `dotnet test` (VSTest), Ctrl+C      | No            | testhost dies on Ctrl+C                                                   |
| `dotnet vstest`, Ctrl+C             | No            | Same                                                                      |
| `dotnet test` (MTP), Ctrl+C         | Yes           | The SDK then reports `A test session start event was received without a corresponding test session end` |
