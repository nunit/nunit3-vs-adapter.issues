"""Run a test command in its own console and send it a real Ctrl+C once the test has started.

Usage (from the Issue1587 folder):
    python harness/ctrlc.py . dotnet test --no-build
    python harness/ctrlc.py . dotnet vstest bin/Debug/net10.0/Issue1587.dll
    python harness/ctrlc.py harness/Mtp dotnet test --no-build
"""
import ctypes
import os
import subprocess
import sys
import tempfile
import time

LOG = r"C:\Temp\nunit-cancel.log"
HERE = os.path.dirname(os.path.abspath(__file__))
k32 = ctypes.WinDLL("kernel32", use_last_error=True)

if os.path.exists(LOG):
    os.remove(LOG)
with tempfile.TemporaryFile("w+") as out:
    # ctrlc_inner.py turns Ctrl+C back on: a process started without it passes that on to its children
    p = subprocess.Popen([sys.executable, os.path.join(HERE, "ctrlc_inner.py")] + sys.argv[2:],
                         cwd=sys.argv[1], stdout=out, stderr=subprocess.STDOUT,
                         creationflags=subprocess.CREATE_NEW_CONSOLE)
    deadline = time.time() + 120
    while time.time() < deadline and not (os.path.exists(LOG) and "Test started" in open(LOG).read()):
        time.sleep(0.5)
    time.sleep(3)
    print("--- sending Ctrl+C at", time.strftime("%H:%M:%S"))
    k32.FreeConsole()
    if not k32.AttachConsole(p.pid):
        print("AttachConsole failed", ctypes.get_last_error())
    k32.SetConsoleCtrlHandler(None, True)
    k32.GenerateConsoleCtrlEvent(0, 0)
    time.sleep(1)
    k32.FreeConsole()
    try:
        p.wait(timeout=60)
        print("--- exit code", p.returncode)
    except subprocess.TimeoutExpired:
        p.kill()
        print("--- TIMEOUT, killed")
    out.seek(0)
    print(out.read()[-2500:])
print("--- log:")
print(open(LOG).read() if os.path.exists(LOG) else "(no log)")
