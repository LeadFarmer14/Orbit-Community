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

    def test_only_three_curated_bullets_are_used(self):
        self.release["body"] = ("## What's Changed\n- Internal commit\n\n"
                                "## Discord summary\n- Faster launcher\n"
                                "- " + "x" * 1000 + "\n"
                                "* Fixed display switching\n- Fourth bullet\n"
                                "## Full notes\n- More internal details")
        self.release["isPrerelease"] = False
        embed = module.make_embed(self.release, self.repo)["embeds"][0]
        bullets = embed["description"].splitlines()
        self.assertIn("Stable", embed["title"])
        self.assertEqual(3, len(bullets))
        self.assertEqual("- Faster launcher", bullets[0])
        self.assertEqual("- Fixed display switching", bullets[2])
        self.assertLessEqual(len(bullets[1]), 142)

    def test_unmarked_notes_are_not_copied(self):
        self.release["body"] = "## What's Changed\n- Internal commit"
        result = module.make_embed(self.release, self.repo)
        self.assertEqual("See the release notes on GitHub.", result["embeds"][0]["description"])

    def test_only_a_published_windows_build_is_announced(self):
        self.release["isDraft"] = True
        self.assertIsNone(module.make_embed(self.release, self.repo))
        self.release.update(isDraft=False, assets=[{"name": "dashboard.png"}])
        self.assertIsNone(module.make_embed(self.release, self.repo))
