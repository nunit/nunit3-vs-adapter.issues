# Issue 1587

Repro for [issue 1587](https://github.com/nunit/nunit3-vs-adapter/issues/1587): Cancel in Visual Studio Test Explorer
does not run `finally`, `TearDown` or `OneTimeTearDown`. The test code is from the issue.

1. Run `LongRunningTest`. It never ends by itself.
2. Cancel the run once `C:\Temp\nunit-cancel.log` has `Test started`.
3. Check the log. A cooperative cancel adds the `finally`, `TearDown` and `OneTimeTearDown` lines.

`.runsettings` sets NUnit `Verbosity` 5. The adapter then writes `Cancel requested at ...` to the Tests output pane
when the host asks it to cancel.
