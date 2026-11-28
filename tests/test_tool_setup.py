import os
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import tool_setup


class ToolSetupTests(unittest.TestCase):
    def test_existing_tools_skip_network_downloads(self):
        with tempfile.TemporaryDirectory() as bin_dir:
            for name in ("yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe"):
                Path(bin_dir, name).write_bytes(b"tool")
            updates = []
            with patch.object(tool_setup, "_download", side_effect=AssertionError("unexpected download")):
                tool_setup.install_tools(bin_dir, lambda *update: updates.append(update))
            self.assertEqual(updates[-1], ("ready", "Everything is ready.", 100))

    def test_archive_extraction_copies_only_the_requested_tool(self):
        with tempfile.TemporaryDirectory() as folder:
            archive_path = os.path.join(folder, "tools.zip")
            target = os.path.join(folder, "ffmpeg.exe")
            with zipfile.ZipFile(archive_path, "w") as archive:
                archive.writestr("release/bin/ffmpeg.exe", b"ffmpeg")
                archive.writestr("../../unexpected.txt", b"not extracted")
            tool_setup._copy_archive_member(archive_path, "/bin/ffmpeg.exe", target)
            self.assertEqual(Path(target).read_bytes(), b"ffmpeg")
            self.assertFalse(os.path.exists(os.path.join(folder, "unexpected.txt")))

    def test_ffmpeg_archive_copies_runtime_dlls_without_extracting_paths(self):
        with tempfile.TemporaryDirectory() as folder:
            archive_path = os.path.join(folder, "ffmpeg.zip")
            output = os.path.join(folder, "bin")
            with zipfile.ZipFile(archive_path, "w") as archive:
                archive.writestr("release/bin/ffmpeg.exe", b"ffmpeg")
                archive.writestr("release/bin/ffprobe.exe", b"ffprobe")
                archive.writestr("release/bin/avcodec.dll", b"codec")
                archive.writestr("release/other/ignored.dll", b"ignored")
                archive.writestr("release/bin/../../escape.dll", b"not extracted")
            tool_setup._copy_archive_bin(archive_path, output)
            self.assertEqual(Path(output, "ffmpeg.exe").read_bytes(), b"ffmpeg")
            self.assertEqual(Path(output, "avcodec.dll").read_bytes(), b"codec")
            self.assertFalse(os.path.exists(os.path.join(folder, "escape.dll")))


if __name__ == "__main__":
    unittest.main()
