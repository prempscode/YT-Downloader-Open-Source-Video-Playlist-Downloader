import os
import sys


APP_NAME = "YTDownloader"
PACKAGE_DIR = os.path.dirname(os.path.abspath(__file__))
RESOURCE_DIR = getattr(sys, "_MEIPASS", PACKAGE_DIR)
DATA_DIR = os.path.join(
    os.environ.get("LOCALAPPDATA") or os.path.expanduser("~"),
    APP_NAME,
)
APP_DIR = os.path.dirname(sys.executable) if getattr(sys, "frozen", False) else PACKAGE_DIR


def select_bin_dir(app_dir, data_dir, frozen):
    bundled = os.path.join(app_dir, "bin")
    required = ("yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe")
    if frozen and all(
        os.path.isfile(os.path.join(bundled, name))
        and os.path.getsize(os.path.join(bundled, name)) > 0
        for name in required
    ):
        return bundled
    return os.path.join(data_dir, "bin")


BIN_DIR = select_bin_dir(APP_DIR, DATA_DIR, getattr(sys, "frozen", False))
UI_FILE = os.path.join(RESOURCE_DIR, "ui", "index.html")
LOG_FILE = os.path.join(DATA_DIR, "app.log")
SETTINGS_FILE = os.path.join(DATA_DIR, "settings.json")

os.makedirs(DATA_DIR, exist_ok=True)
