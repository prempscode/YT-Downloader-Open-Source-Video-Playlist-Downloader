import sys
import unittest
from types import SimpleNamespace
from unittest.mock import Mock, patch
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

from ytdownloader import app


class NativeWindowTests(unittest.TestCase):
    def test_opens_the_app_in_embedded_edge_window(self):
        webview = SimpleNamespace(create_window=Mock(), start=Mock())
        url = "http://127.0.0.1:12345/"
        with patch.dict(sys.modules, {"webview": webview}):
            app.open_native_window(url)

        webview.create_window.assert_called_once_with(
            "YT Downloader",
            url=url,
            width=1080,
            height=820,
            min_size=(760, 620),
            background_color="#000000",
            text_select=True,
            zoomable=True,
        )
        webview.start.assert_called_once_with(gui="edgechromium")


if __name__ == "__main__":
    unittest.main()
