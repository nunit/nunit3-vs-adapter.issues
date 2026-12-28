"""Re-enable Ctrl+C for this console process tree, then run the command and wait."""
import ctypes
import signal
import subprocess
import sys

ctypes.WinDLL("kernel32").SetConsoleCtrlHandler(None, False)
signal.signal(signal.SIGINT, signal.SIG_IGN)
sys.exit(subprocess.call(sys.argv[1:]))
