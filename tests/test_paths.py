import sys
import tempfile
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader.paths import select_bin_dir


class SelectBinDirTests(unittest.TestCase):
    def test_installed_app_uses_complete_bundled_tools(self):
        with tempfile.TemporaryDirectory() as folder:
            app_dir = Path(folder, "app")
            bin_dir = app_dir / "bin"
            bin_dir.mkdir(parents=True)
            for name in ("yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe"):
                (bin_dir / name).write_bytes(b"tool")
            self.assertEqual(select_bin_dir(str(app_dir), folder, True), str(bin_dir))

    def test_missing_or_unbundled_tools_fall_back_to_user_data(self):
        with tempfile.TemporaryDirectory() as folder:
            expected = str(Path(folder, "bin"))
            self.assertEqual(select_bin_dir(folder, folder, False), expected)
            self.assertEqual(select_bin_dir(folder, folder, True), expected)
