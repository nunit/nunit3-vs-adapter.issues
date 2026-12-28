"""Run the test in Visual Studio Test Explorer, press Cancel once it has started, print the log and the Tests pane.

Start Visual Studio first with `te-dump start` in the Issue1587 folder; it prints the pid.
Usage (from the Issue1587 folder):
    python harness/VisualStudio/vs_cancel.py <pid>
"""
import os
import subprocess
import sys
import time

import pythoncom
import win32com.client

LOG = r"C:\Temp\nunit-cancel.log"
OUTPUT_WINDOW = "{34E76E81-EE4A-11D0-AE2E-00A0C90FFFC3}"


def get_dte(pid):
    rot = pythoncom.GetRunningObjectTable()
    ctx = pythoncom.CreateBindCtx(0)
    for moniker in rot:
        name = moniker.GetDisplayName(ctx, None)
        if name.startswith("!VisualStudio.DTE") and name.endswith(":" + pid):
            return win32com.client.Dispatch(rot.GetObject(moniker).QueryInterface(pythoncom.IID_IDispatch))
    sys.exit("No Visual Studio with pid " + pid)


def tests_pane(dte):
    for pane in dte.Windows.Item(OUTPUT_WINDOW).Object.OutputWindowPanes:
        if pane.Name == "Tests":
            selection = pane.TextDocument.Selection
            selection.SelectAll()
            return selection.Text
    return "(no Tests pane)"


pid = sys.argv[1]
dte = get_dte(pid)
if os.path.exists(LOG):
    os.remove(LOG)
run = subprocess.Popen(["te-dump", "run", "--pid", pid], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
deadline = time.time() + 120
while time.time() < deadline and not (os.path.exists(LOG) and "Test started" in open(LOG).read()):
    time.sleep(0.5)
time.sleep(3)
print("--- cancel at", time.strftime("%H:%M:%S"))
dte.ExecuteCommand("TestExplorer.CancelTests")
try:
    run.wait(timeout=60)
except subprocess.TimeoutExpired:
    run.kill()
    print("--- te-dump run did not end")
time.sleep(2)
print("--- log:")
print(open(LOG).read() if os.path.exists(LOG) else "(no log)")
print("--- Tests pane:")
print("\n".join(line for line in tests_pane(dte).splitlines() if line.strip())[-4000:])
