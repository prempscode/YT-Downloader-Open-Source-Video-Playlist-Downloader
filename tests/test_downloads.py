import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import app


class DownloadWorkerTests(unittest.TestCase):
    def test_run_job_isolates_stdin_and_processes_progress(self):
        with tempfile.TemporaryDirectory() as root:
            output_path = os.path.join(root, "sample.mp4")
            with open(output_path, "w", encoding="utf-8") as output:
                output.write("test")

            class FakeProcess:
                stdout = iter((
                    "PROG|50|100|100|10|5\n",
                    "FINAL|%s\n" % output_path,
                ))
                returncode = 0

                def wait(self):
                    self.percent_at_exit = job["percent"]

            job = {
                "id": "test-job",
                "outdir": root,
                "status": "queued",
                "expected": 0,
                "percent": 0,
                "speed": 0,
                "eta": None,
                "done": 0,
                "total": 0,
                "path": "",
                "error": "",
                "log": [],
                "_cancel": False,
                "_proc": None,
                "_playlist": False,
                "_playlist_index": None,
            }
            process = FakeProcess()
            with patch.object(app, "DATA_DIR", root), \
                    patch.dict(app.SETTINGS, {"temp_dir": root}), \
                    patch.object(app, "build_args", return_value=["yt-dlp", "test-url"]), \
                    patch.object(app, "log"), \
                    patch.object(app.subprocess, "Popen", return_value=process) as popen:
                app.run_job(job)

            self.assertIs(popen.call_args.kwargs["stdin"], subprocess.DEVNULL)
            self.assertEqual(process.percent_at_exit, 50)
            self.assertEqual(job["status"], "done")
            self.assertEqual(job["percent"], 100)
            self.assertEqual(job["path"], output_path)


if __name__ == "__main__":
    unittest.main()
