import importlib.util
import pathlib
import unittest

path = pathlib.Path(__file__).resolve().parents[1] / "scripts" / "discord-release.py"
spec = importlib.util.spec_from_file_location("discord_release", path)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class AnnouncementTests(unittest.TestCase):
    def setUp(self):
        self.release = {"tagName": "v1.2.3-beta.1", "body": "Trimmed polling.",
                        "isPrerelease": True, "isDraft": False,
                        "assets": [{"name": module.ZIP}]}
        self.repo = "example/Orbit-Community"

    def test_beta_embed_has_download_link_and_no_mentions(self):
        result = module.make_embed(self.release, self.repo)
        embed = result["embeds"][0]
        self.assertIn("Beta v1.2.3-beta.1", embed["title"])
        self.assertIn("/releases/download/v1.2.3-beta.1/Orbit-Community-win-x64.zip", embed["fields"][0]["value"])
        self.assertEqual([], result["allowed_mentions"]["parse"])

    def test_long_notes_link_to_full_release(self):
        self.release["body"] = "x" * 10000
        self.release["isPrerelease"] = False
        embed = module.make_embed(self.release, self.repo)["embeds"][0]
        self.assertIn("Stable", embed["title"])
        self.assertLess(len(embed["description"]), 4096)
        self.assertIn(embed["url"], embed["description"])

    def test_only_a_published_windows_build_is_announced(self):
        self.release["isDraft"] = True
        self.assertIsNone(module.make_embed(self.release, self.repo))
        self.release.update(isDraft=False, assets=[{"name": "dashboard.png"}])
        self.assertIsNone(module.make_embed(self.release, self.repo))
