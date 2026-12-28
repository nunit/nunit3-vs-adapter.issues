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
5. Python 3 with pywin32, for `harness/VisualStudio/vs_cancel.py`: `pip install pywin32`
6. The folder `C:\Temp`. The test writes `C:\Temp\nunit-cancel.log`.

## Harness

Run everything from this folder. Build first with `dotnet build`. Each command prints the log.

| Path                                 | Stands in for               | How                                                                                                          |
|--------------------------------------|-----------------------------|--------------------------------------------------------------------------------------------------------------|
| `harness/VisualStudio/vs_cancel.py`  | Visual Studio Test Explorer | After `te-dump start`: `te-dump run`, then `TestExplorer.CancelTests` through DTE, then prints the Tests pane |
| `harness/VsCode/`                    | VS Code (C# Dev Kit)        | Its own vstest.console client (TranslationLayer), then `CancelTestRun` or `AbortTestRun`. VS Code itself is not used |
| `harness/ctrlc.py`                   | Command line                | `dotnet test` / `dotnet vstest` / MTP, then a real Ctrl+C                                                    |
| `harness/Mtp/`                       | Command line, MTP           | The same test on Microsoft.Testing.Platform, run through `ctrlc.py`                                          |

Visual Studio Test Explorer. Delete `.vs`, `bin` and `obj` first. te-dump has no cancel command, so `vs_cancel.py` runs
the tests with `te-dump run` and sends `TestExplorer.CancelTests`, the command behind the Cancel button. It also prints
the Tests output pane.

```cmd
te-dump start
python harness/VisualStudio/vs_cancel.py <pid from te-dump start>
te-dump close --pid <pid>
```

VS Code (C# Dev Kit). `cancel` sends `CancelTestRun`, which C# Dev Kit sends for its Cancel button. `abort` sends
`AbortTestRun`.

```cmd
dotnet run --project harness/VsCode -- bin/Debug/net10.0/Issue1587.dll cancel
dotnet run --project harness/VsCode -- bin/Debug/net10.0/Issue1587.dll abort
```

Command line, Ctrl+C.

```cmd
python harness/ctrlc.py . dotnet test --no-build
python harness/ctrlc.py . dotnet vstest bin/Debug/net10.0/Issue1587.dll
python harness/ctrlc.py harness/Mtp dotnet test
```

## Results

Microsoft.NET.Test.Sdk 18.13.0, NUnit3TestAdapter 6.4.0, NUnit 5.1.0-beta.1, net10.0, Visual Studio 18.12.2.

| Host                                | Teardowns ran | Notes                                                                     |
|-------------------------------------|---------------|---------------------------------------------------------------------------|
| Visual Studio Test Explorer, Cancel | No            | Tests pane: `Test run aborted`. No `Cancel requested` from the adapter    |
| VsCode `cancel`                     | Yes           | The adapter's cooperative stop ends the run within about 120 ms           |
| VsCode `abort`                      | No            | testhost is killed, the same result as Visual Studio                       |
| `dotnet test` (VSTest), Ctrl+C      | No            | testhost dies on Ctrl+C                                                   |
| `dotnet vstest`, Ctrl+C             | No            | Same                                                                      |
| `dotnet test` (MTP), Ctrl+C         | Yes           | The SDK then reports `A test session start event was received without a corresponding test session end` |
