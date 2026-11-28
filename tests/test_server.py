import json
import socket
import sys
import threading
import unittest
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen
from http.server import ThreadingHTTPServer


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import app


class LocalAppServerTests(unittest.TestCase):
    def setUp(self):
        probe = socket.socket()
        probe.bind(("127.0.0.1", 0))
        app.PORT[0] = probe.getsockname()[1]
        probe.close()
        app.TOKEN = "test-token-with-more-than-thirty-two-characters"
        app.SHUTDOWN_REQUESTED.clear()
        self.server = ThreadingHTTPServer(("127.0.0.1", app.PORT[0]), app.Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.base = "http://127.0.0.1:%d" % app.PORT[0]

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=2)
        app.SHUTDOWN_REQUESTED.clear()

    def request(self, path, method="GET", token=None, payload=None):
        headers = {}
        if token is not None:
            headers["X-Token"] = token
        data = json.dumps(payload).encode("utf-8") if payload is not None else None
        if data is not None:
            headers["Content-Type"] = "application/json"
        request = Request(self.base + path, data=data, headers=headers, method=method)
        with urlopen(request) as response:
            return response.status, json.loads(response.read().decode("utf-8"))

    def test_native_client_can_read_setup_state(self):
        status, result = self.request("/api/setup", token=app.TOKEN)
        self.assertEqual(status, 200)
        self.assertEqual(result["state"], "checking")
        self.assertEqual(self.request("/api/ping", token=app.TOKEN)[1], {"ok": True})

    def test_local_api_rejects_missing_session_token(self):
        with self.assertRaises(HTTPError) as error:
            self.request("/api/ping")
        self.assertEqual(error.exception.code, 403)
        error.exception.close()

    def test_server_no_longer_serves_a_browser_interface(self):
        with self.assertRaises(HTTPError) as error:
            self.request("/", token=app.TOKEN)
        self.assertEqual(error.exception.code, 404)
        error.exception.close()

    def test_native_client_can_request_graceful_shutdown(self):
        status, result = self.request("/api/quit", method="POST", token=app.TOKEN)
        self.assertEqual(status, 202)
        self.assertEqual(result, {"ok": True})
        self.assertTrue(app.SHUTDOWN_REQUESTED.is_set())

    def test_native_client_can_cancel_video_analysis(self):
        request_id = "c" * 32
        status, result = self.request(
            "/api/analyze/cancel",
            method="POST",
            token=app.TOKEN,
            payload={"request_id": request_id},
        )
        self.assertEqual(status, 200)
        self.assertEqual(result, {"ok": True})
        self.assertIn(request_id, app._CANCELLED_ANALYSES)
        app._CANCELLED_ANALYSES.pop(request_id, None)

    def test_native_backend_rejects_invalid_port_or_session_token(self):
        with self.assertRaises(ValueError):
            app.serve_backend(0, app.TOKEN)
        with self.assertRaises(ValueError):
            app.serve_backend(12345, "short")


if __name__ == "__main__":
    unittest.main()
