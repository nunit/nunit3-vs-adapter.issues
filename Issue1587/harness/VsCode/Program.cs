// Runs the repro through vstest.console the way an IDE does (TranslationLayer), and cancels or aborts it
// once the test has started. VS Code (C# Dev Kit) cancels with CancelTestRun.
// Usage: VsCodeCancel <test dll> <cancel|abort> [vstest.console.dll]
using System.Diagnostics;
using Microsoft.TestPlatform.VsTestConsole.TranslationLayer;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Client;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Logging;

const string Log = @"C:\Temp\nunit-cancel.log";
var (dll, mode) = (Path.GetFullPath(args[0]), args[1]);
var console = args.Length > 2 ? args[2] : NewestSdkVsTestConsole();
Console.WriteLine($"--- vstest.console: {console}");

File.Delete(Log);
var wrapper = new VsTestConsoleWrapper(console, new ConsoleParameters());
wrapper.StartSession();
var handler = new Handler();
var run = Task.Run(() => wrapper.RunTests(new[] { dll },
    "<RunSettings><NUnit><Verbosity>5</Verbosity></NUnit></RunSettings>", handler));
while (!(File.Exists(Log) && File.ReadAllText(Log).Contains("Test started")))
    await Task.Delay(200);
await Task.Delay(3000);
Console.WriteLine($"--- {mode} at {DateTime.Now:HH:mm:ss.fff}");
if (mode == "abort") wrapper.AbortTestRun(); else wrapper.CancelTestRun();
Console.WriteLine(await Task.WhenAny(run, Task.Delay(60000)) == run ? "--- run ended" : "--- TIMEOUT");
Console.WriteLine($"--- complete: cancelled={handler.Cancelled} aborted={handler.Aborted}");
wrapper.EndSession();
Console.WriteLine("--- log:");
Console.WriteLine(File.Exists(Log) ? File.ReadAllText(Log) : "(no log)");

static string NewestSdkVsTestConsole()
{
    var psi = new ProcessStartInfo("dotnet", "--list-sdks") { RedirectStandardOutput = true };
    var last = Process.Start(psi)!.StandardOutput.ReadToEnd().Trim().Split('\n')[^1].Trim();
    var version = last[..last.IndexOf(' ')];
    var sdkDir = last[(last.IndexOf('[') + 1)..last.IndexOf(']')];
    return Path.Combine(sdkDir, version, "vstest.console.dll");
}

class Handler : ITestRunEventsHandler
{
    public bool Cancelled, Aborted;

    public void HandleLogMessage(TestMessageLevel level, string? message)
    {
        if (message is not null && (message.Contains("Cancel") || message.Contains("StopRun")))
            Console.WriteLine($"[{level}] {message}");
    }

    public void HandleRawMessage(string rawMessage) { }

    public void HandleTestRunComplete(TestRunCompleteEventArgs e, TestRunChangedEventArgs? last, ICollection<AttachmentSet>? a, ICollection<string>? x)
        => (Cancelled, Aborted) = (e.IsCanceled, e.IsAborted);

    public void HandleTestRunStatsChange(TestRunChangedEventArgs? e) { }

    public int LaunchProcessWithDebuggerAttached(TestProcessStartInfo t) => -1;
}
