# Issue 1587

Repro for [issue 1587](https://github.com/nunit/nunit3-vs-adapter/issues/1587): Cancel in Visual Studio Test Explorer
does not run `finally`, `TearDown` or `OneTimeTearDown`. The test code is from the issue. Reported to Microsoft in
[microsoft/testfx issue 13208](https://github.com/microsoft/testfx/issues/13208).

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

The same in Visual Studio with MTP: open the MTP project instead. To see what Visual Studio sends to the test app, turn
on the MTP diagnostic log before Visual Studio starts; the test app inherits the setting.

```cmd
set TESTINGPLATFORM_DIAGNOSTIC=1
set TESTINGPLATFORM_DIAGNOSTIC_OUTPUT_DIRECTORY=C:\Temp\mtpdiag
te-dump start harness/Mtp/Mtp.csproj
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
| Visual Studio Test Explorer, Cancel | No            | Sends `TestExecution.Abort`; testhost exits without calling the adapter  |
| Visual Studio Test Explorer, MTP    | No            | First Cancel: nothing, the test runs on. Second Cancel: test app killed  |
| VsCode `cancel`                     | Yes           | The adapter's cooperative stop ends the run within about 120 ms           |
| VsCode `abort`                      | No            | testhost is killed, the same result as Visual Studio                       |
| `dotnet test` (VSTest), Ctrl+C      | No            | testhost dies on Ctrl+C                                                   |
| `dotnet vstest`, Ctrl+C             | No            | Same                                                                      |
| `dotnet test` (MTP), Ctrl+C         | Yes           | The SDK then reports `A test session start event was received without a corresponding test session end` |

### Visual Studio with MTP

| Visual Studio 18.12.2, Cancel | First Cancel                                              | Second Cancel                     | Teardowns |
|-------------------------------|-----------------------------------------------------------|-----------------------------------|-----------|
| VSTest (this project)         | `Test run aborted` at once, testhost gone                 | -                                 | No        |
| MTP, adapter 6.4.0            | Nothing; test keeps running, Cancel still enabled (2 min) | `Test run aborted`, test app gone | No        |
| MTP, adapter 6.5.0-alpha.0.15 | Same                                                      | Same                              | No        |

The MTP diagnostic log of the test app shows why:

1. Visual Studio starts the test app in server mode (`--server --client-port ...`). The client is
   `Microsoft Visual Studio Testing Platform Client` 1.0.1.
2. The run starts with `Received testing/runTests request`.
3. At the first Cancel, the log has `Server requested to shutdown`. There is no cancel request.
4. The run's cancellation token is not cancelled after that. The adapter links that token to `executor.Cancel()`, so
   the adapter never hears of the cancel, and the test runs on.
5. At the second Cancel, Visual Studio kills the test app.

### Visual Studio with VSTest

The vstest diagnostic log shows what Test Explorer sends. Start Visual Studio with `VSTEST_DIAG` set (vstest 17.2 and
later); `vstest.console` and `testhost` inherit it:

```cmd
set VSTEST_DIAG=C:\Temp\vstestdiag\log.txt
te-dump start
python harness/VisualStudio/vs_cancel.py <pid from te-dump start>
te-dump close --pid <pid>
```

The log of `vstest.console` (`log.txt`) at the Cancel:

```text
21:49:08.745 DesignModeClient.ProcessRequests: Processing Message: {"MessageType":"TestExecution.Abort"}
21:49:08.746 TestRequestManager.AbortTestRun: Sending abort request.
21:49:08.937 TestRunRequest:TestRunComplete: Starting. IsAborted:True IsCanceled:False.
```

The log of `testhost` (`log.host.*.txt`):

```text
21:49:08.750 TestRequestHandler.OnMessageReceived: received message: {"MessageType":"TestExecution.Abort"}
21:49:08.751 BaseRunTests.Abort: Calling RaiseTestRunComplete
21:49:08.798 Testhost process exiting.
```

1. Test Explorer sends `TestExecution.Abort`, not `TestExecution.Cancel`. That is `AbortTestRun`, not `CancelTestRun`.
2. On an abort, `testhost` does not call the adapter's `ITestExecutor.Cancel()`. It reports the run as complete and exits
   48 ms later, so NUnit gets no chance to stop the test or run the teardowns.
3. VS Code sends `TestExecution.Cancel` (`CancelTestRun`). Then `testhost` calls `ITestExecutor.Cancel()`, the adapter
   stops NUnit cooperatively, and the teardowns run (see `harness/VsCode`).

### Summary for Visual Studio

Visual Studio's Cancel never asks for a cooperative cancel:

1. VSTest: it sends `TestExecution.Abort`, and `testhost` exits without calling the adapter.
2. MTP: it asks the server to shut down, and the server does not cancel the running tests. A second Cancel kills the
   test app.

Adapter 6.5 makes no difference. The adapter can only act on a cancel that reaches it.

Reported to Microsoft in [microsoft/testfx issue 13208](https://github.com/microsoft/testfx/issues/13208).

## GitHub Actions

`.github/workflows/issue1587-cancel.yml` (run it by hand, `workflow_dispatch`) builds the repro, starts the test, and
cancels its own run 5 seconds after the test has started. The `Report` step (`if: always()`) prints the log.
Inputs: `os` (`ubuntu-latest`, `windows-latest`), `runner` (`vstest`, `mtp`) and, on Linux only, `launch` (`plain`,
`exec`, `group`), which says how `dotnet test` is started (`harness/github-test.sh`).

On cancel, GitHub sends SIGINT (Ctrl+C on Windows) to the step's top-level process only, waits 7.5 seconds, sends
SIGTERM, waits 2.5 seconds and kills the process tree. Steps with `if: always()` still run.

### Results

NUnit3TestAdapter 6.4.0:

| Runner           | VSTest: teardowns ran | MTP: teardowns ran | Notes                                                                                   |
|------------------|-----------------------|--------------------|-----------------------------------------------------------------------------------------|
| Linux, `plain`   | No                    | No                 | bash gets the SIGINT and does not pass it on; dotnet is killed after about 10 seconds   |
| Linux, `exec`    | No                    | No                 | `dotnet test` gets it (MTP: `Canceling the test session...`), but the test app does not |
| Linux, `group`   | No                    | Yes                | The whole process group gets SIGINT, as in a terminal                                   |
| Windows (pwsh)   | No                    | Yes                | Ctrl+C reaches every process on the console                                             |

MTP with 6.4.0 also reports `A test session start event was received without a corresponding test session end`. That is
issue 1580, fixed by PR 1568 in 6.5.

### VSTest or MTP

The command is `dotnet test` in both cases. What runs behind it is set by the files around the test project:

1. `global.json` in the folder where `dotnet test` runs, or a parent folder (SDK 10 or later):

   ```json
   { "test": { "runner": "Microsoft.Testing.Platform" } }
   ```

2. The test project:

   ```xml
   <OutputType>Exe</OutputType>
   <EnableNUnitRunner>true</EnableNUnitRunner>
   ```

Without them, `dotnet test` runs VSTest. In the workflow, the MTP case runs in `harness/Mtp`, which has this
`global.json`, and `Mtp.csproj` has `EnableNUnitRunner`. The VSTest case runs in this folder, which has no `global.json`.

### The three ways to start dotnet test on Linux

The question is which process gets GitHub's SIGINT. Process trees with MTP:

```text
plain:  runner -> bash -> dotnet test -> test app      SIGINT -> bash only
exec:   runner -> dotnet test -> test app              SIGINT -> dotnet test only
group:  runner -> bash -> [dotnet test -> test app]    SIGINT -> bash -> kill -INT to the whole [group]
```

With VSTest, the test app is `vstest.console -> testhost`.

1. `plain`: bash gets the SIGINT and does not pass it on. `dotnet test` and the test app run on until GitHub kills the
   process tree about 10 seconds later. No teardowns.
2. `exec`: `exec` replaces bash with `dotnet test`, so `dotnet test` gets the SIGINT. With MTP it prints
   `Canceling the test session...`, but the test app does not stop. No teardowns.
3. `group`: the same as a terminal does on Ctrl+C. The SIGINT goes to the whole process group, so the MTP test app gets it
   too, stops cooperatively and NUnit cancels `TestContext.CurrentContext.CancellationToken`. The teardowns run, with MTP
   only.

Inline in a workflow:

```yaml
# plain: what most workflows do. No teardowns on cancel.
- name: Test
  run: dotnet test --no-build

# exec: dotnet test replaces the step's bash and gets the SIGINT. Still no teardowns with MTP.
- name: Test
  run: exec dotnet test --no-build

# group: teardowns run on cancel, but only when dotnet test runs MTP (see VSTest or MTP above).
# With VSTest, the testhost dies on SIGINT and no teardowns run.
- name: Test
  working-directory: tests   # the folder with the MTP global.json
  run: |
    set -m                                   # job control: the background job gets its own process group
    dotnet test --no-build &
    pid=$!
    trap 'kill -INT -- -$pid' INT TERM       # on cancel, send SIGINT to the whole group
    wait $pid                                # returns early when the trap runs
    wait $pid                                # waits for the real end, and returns its exit code
```

Details of `group`:

1. `set -m` is needed. Without it, a background job in a non-interactive bash shares the process group of bash and ignores
   SIGINT.
2. `-$pid`, with the minus sign, is the process group, not one process: `dotnet test` and the test app.
3. The trap also catches the SIGTERM that GitHub sends 7.5 seconds after the SIGINT, and sends SIGINT once more.
4. The second `wait` is needed, because the first one returns as soon as the trap has run.

On Windows none of this is needed: `run: dotnet test --no-build` is enough, because Ctrl+C reaches every process on the
console.

### Why VSTest does not run the teardowns

| Linux, `group` | Gets the SIGINT                                | What it does with it                                  | Teardowns |
|----------------|------------------------------------------------|-------------------------------------------------------|-----------|
| MTP            | `dotnet test` and the test app                 | The test app cancels cooperatively, NUnit's token fires | Yes     |
| VSTest         | `dotnet test`, `vstest.console` and `testhost` | `vstest.console` aborts, `testhost` dies              | No        |

1. VSTest has no cooperative cancel on a signal. On Ctrl+C or SIGINT, `vstest.console` aborts and `testhost` ends at once.
   This is the same on Windows, and with `dotnet vstest`.
2. VSTest cancels cooperatively only on the TranslationLayer message `CancelTestRun`, which IDEs such as VS Code send (see
   `harness/VsCode`). `dotnet test` gives a CI step no way to send it.
3. A SIGINT to `dotnet test` only (`exec`) does not help: VSTest ended within 2 seconds, without teardowns.

So a CI run that can be cancelled with teardowns needs MTP, and on Linux also `group`. With VSTest, put cleanup that must
happen in a separate `if: always()` step.

### Not tested

1. Adapter 6.5 on CI.
2. A cancel from `timeout-minutes` or MTP `--timeout`.
3. The exit code of `group` on a run that is not cancelled.
4. A SIGINT to `testhost` only.
5. Visual Studio 18.13.x.
