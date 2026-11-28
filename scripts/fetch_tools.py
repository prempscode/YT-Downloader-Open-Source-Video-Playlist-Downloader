import os
import subprocess
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from ytdownloader.tool_setup import install_tools


def report(state, message, percent):
    print("%3d%%  %s" % (percent or 0, message), flush=True)


if len(sys.argv) != 2:
    raise SystemExit("Usage: fetch_tools.py DESTINATION")

install_tools(sys.argv[1], report)

for executable, flag in (
    ("yt-dlp.exe", "--version"),
    ("ffmpeg.exe", "-version"),
    ("ffprobe.exe", "-version"),
    ("deno.exe", "--version"),
):
    path = os.path.join(sys.argv[1], executable)
    try:
        result = subprocess.run(
            [path, flag],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=120,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
        )
    except subprocess.TimeoutExpired as error:
        raise RuntimeError("%s did not respond to its startup check." % executable) from error
    if result.returncode:
        detail = (result.stderr or result.stdout).strip()
        raise RuntimeError("%s failed its startup check: %s" % (executable, detail))
    print("%s is ready." % executable, flush=True)
