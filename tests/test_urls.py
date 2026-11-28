import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))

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


if __name__ == "__main__":
    unittest.main()
