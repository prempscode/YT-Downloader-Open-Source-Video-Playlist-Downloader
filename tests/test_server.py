import json
import sys
import threading
import unittest
from pathlib import Path
from urllib.request import Request, urlopen
from http.server import ThreadingHTTPServer


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import app


class LocalAppServerTests(unittest.TestCase):
    def test_serves_ui_and_setup_status_with_session_token(self):
        app.PORT[0] = app.free_port()
        server = ThreadingHTTPServer(("127.0.0.1", app.PORT[0]), app.Handler)
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        base = "http://127.0.0.1:%d" % app.PORT[0]
        try:
            self.assertIsNone(app.wait_for_app_server(base))
            with urlopen(base + "/") as response:
                page = response.read().decode("utf-8")
            self.assertIn('id="setupGate"', page)
            self.assertIn("--accent:#40a2d8", page)
            self.assertIn("YOUTUBE VIDEO &amp; PLAYLIST DOWNLOADER", page)
            self.assertNotIn("__TOKEN__", page)

            request = Request(base + "/api/setup", headers={"X-Token": app.TOKEN})
            with urlopen(request) as response:
                status = json.loads(response.read().decode("utf-8"))
            self.assertEqual(status["state"], "checking")
        finally:
            server.shutdown()
            server.server_close()
            thread.join(timeout=2)


if __name__ == "__main__":
    unittest.main()
