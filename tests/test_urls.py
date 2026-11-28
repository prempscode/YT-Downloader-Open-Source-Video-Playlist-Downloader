import ctypes
import json
import os
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import app
from ytdownloader.app import UserError, normalize, normalize_playlist


class NormalizeUrlTests(unittest.TestCase):
    def test_normalizes_supported_video_urls(self):
        cases = (
            ("https://www.youtube.com/watch?v=abcdefghijk", "abcdefghijk"),
            ("youtu.be/abcdefghijk", "abcdefghijk"),
            ("https://youtube.com/shorts/abcdefghijk", "abcdefghijk"),
        )
        for url, video_id in cases:
            with self.subTest(url=url):
                actual_id, canonical = normalize(url)
                self.assertEqual(actual_id, video_id)
                self.assertEqual(canonical, "https://www.youtube.com/watch?v=" + video_id)

    def test_rejects_non_youtube_and_malformed_video_urls(self):
        for url in ("https://example.com/watch?v=abcdefghijk", "https://youtu.be/short"):
            with self.subTest(url=url), self.assertRaises(UserError):
                normalize(url)

    def test_normalizes_playlist_urls(self):
        playlist_id, canonical = normalize_playlist(
            "https://www.youtube.com/playlist?list=PLabcdefghijk"
        )
        self.assertEqual(playlist_id, "PLabcdefghijk")
        self.assertEqual(canonical, "https://www.youtube.com/playlist?list=PLabcdefghijk")

    @patch("ytdownloader.app.run_tool")
    @patch("ytdownloader.app.tool", return_value="yt-dlp.exe")
    def test_video_analysis_uses_bounded_network_retries(self, tool, run_tool):
        video_id = "abcdefghijk"
        app.CACHE.pop(video_id, None)
        run_tool.return_value = SimpleNamespace(
            returncode=0,
            stdout=json.dumps({"id": video_id, "title": "Test video", "formats": []}),
            stderr="",
        )

        result = app.analyze("https://youtu.be/" + video_id)

        self.assertEqual(result["title"], "Test video")
        command, timeout = run_tool.call_args[0]
        self.assertEqual(timeout, 20)
        self.assertIn("--socket-timeout", command)
        self.assertEqual(command[command.index("--socket-timeout") + 1], "8")
        self.assertEqual(command[command.index("--retries") + 1], "0")
        self.assertEqual(command[command.index("--extractor-retries") + 1], "0")

    @patch("ytdownloader.app.run_analysis_tool", side_effect=subprocess.TimeoutExpired("yt-dlp", 20))
    @patch("ytdownloader.app.tool", return_value="yt-dlp.exe")
    def test_video_analysis_reports_timeout_instead_of_waiting_forever(self, tool, run_tool):
        app.CACHE.pop("abcdefghijk", None)
        with self.assertRaisesRegex(UserError, "Timed out while reading the video"):
            app.analyze("https://youtu.be/abcdefghijk")

    @patch("ytdownloader.app.run_analysis_tool")
    @patch("ytdownloader.app.tool", return_value="yt-dlp.exe")
    def test_playlist_video_lookup_uses_same_request_and_short_timeout(self, tool, run_analysis_tool):
        request_id = "b" * 32
        app.CACHE.pop("abcdefghijk", None)
        run_analysis_tool.side_effect = [
            SimpleNamespace(
                returncode=0,
                stdout=json.dumps({"title": "Test playlist", "entries": [{"id": "abcdefghijk", "title": "First"}]}),
                stderr="",
            ),
            SimpleNamespace(
                returncode=0,
                stdout=json.dumps({"id": "abcdefghijk", "title": "First video", "formats": []}),
                stderr="",
            ),
        ]

        result = app.analyze("https://www.youtube.com/playlist?list=PLabcdefghijk", request_id=request_id)

        self.assertEqual(result["title"], "Test playlist")
        self.assertEqual(run_analysis_tool.call_count, 2)
        playlist_args, playlist_timeout, playlist_request_id = run_analysis_tool.call_args_list[0][0]
        video_args, video_timeout, video_request_id = run_analysis_tool.call_args_list[1][0]
        self.assertEqual(playlist_timeout, 60)
        self.assertEqual(video_timeout, 20)
        self.assertEqual(playlist_request_id, request_id)
        self.assertEqual(video_request_id, request_id)
        self.assertEqual(playlist_args[playlist_args.index("--socket-timeout") + 1], "8")
        self.assertEqual(video_args[video_args.index("--socket-timeout") + 1], "8")

    def test_analysis_cancellation_stops_the_running_tool(self):
        request_id = "a" * 32
        errors = []

        class FakeProcess:
            def __init__(self):
                self.started = threading.Event()
                self.returncode = None

            def poll(self):
                return self.returncode

            def communicate(self, timeout=None):
                self.started.set()
                while self.returncode is None:
                    time.sleep(.005)
                return "", ""

            def kill(self):
                self.returncode = -9

        process = FakeProcess()

        def analyze():
            try:
                app.run_analysis_tool(["yt-dlp"], 45, request_id)
            except Exception as error:
                errors.append(error)

        with patch("ytdownloader.app._start_analysis_process", return_value=(process, None)):
            worker = threading.Thread(target=analyze)
            worker.start()
            self.assertTrue(process.started.wait(1))
            self.assertTrue(app.has_background_work())
            app.cancel_analysis(request_id)
            worker.join(1)

        self.assertFalse(worker.is_alive())
        self.assertTrue(process.returncode is not None)
        self.assertFalse(app.has_background_work())
        self.assertEqual(len(errors), 1)
        self.assertIsInstance(errors[0], UserError)
        self.assertIn("cancelled", str(errors[0]).lower())

    @unittest.skipUnless(sys.platform == "win32", "Windows process jobs are platform-specific")
    def test_analysis_timeout_stops_descendants_holding_output_pipes(self):
        with tempfile.NamedTemporaryFile(delete=False) as pid_file:
            pid_path = pid_file.name
        request_id = "c" * 32
        child_script = "import time; time.sleep(60)"
        parent_script = (
            "import subprocess,sys,time; "
            "child=subprocess.Popen([sys.executable,'-c',%r]); "
            "open(%r,'w').write(str(child.pid)); "
            "time.sleep(60)"
        ) % (child_script, pid_path)

        try:
            started = time.monotonic()
            with self.assertRaises(subprocess.TimeoutExpired):
                app.run_analysis_tool(
                    [sys.executable, "-c", parent_script], 1, request_id
                )
            self.assertLess(time.monotonic() - started, 5)

            with open(pid_path, encoding="utf-8") as pid_file:
                child_pid = int(pid_file.read())
            kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
            kernel32.OpenProcess.argtypes = [ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
            kernel32.OpenProcess.restype = ctypes.c_void_p
            kernel32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
            kernel32.WaitForSingleObject.restype = ctypes.c_ulong
            kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
            kernel32.CloseHandle.restype = ctypes.c_int
            process_handle = kernel32.OpenProcess(0x00100000, False, child_pid)
            if process_handle:
                try:
                    self.assertEqual(kernel32.WaitForSingleObject(process_handle, 0), 0)
                finally:
                    kernel32.CloseHandle(process_handle)
        finally:
            os.unlink(pid_path)


if __name__ == "__main__":
    unittest.main()
