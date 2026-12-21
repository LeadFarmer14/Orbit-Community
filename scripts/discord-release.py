"""Convert a public GitHub release into one optional Discord embed."""
import json
import os
import re
import sys
from urllib.parse import quote, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener

ZIP = "Orbit-Community-win-x64.zip"


def short_notes(body):
    """Read only the maintainer's curated summary, not the full release notes."""
    active = False
    bullets = []
    for line in body.splitlines():
        if line.startswith("#"):
            if active:
                break
            active = line.strip().lower() == "## discord summary"
            continue
        if active and line.startswith(("- ", "* ")):
            text = line[2:].strip()
            if not text:
                continue
            if len(text) > 140:
                cut = text[:139].rstrip()
                boundary = cut.rfind(" ")
                text = (cut[:boundary] if boundary > 100 else cut) + "…"
            bullets.append("- " + text)
            if len(bullets) == 3:
                break
    return "\n".join(bullets) or "See the release notes on GitHub."


def make_embed(release, repo):
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repo):
        raise ValueError("Missing or invalid repository.")
    tag = release["tagName"]
    if not tag or release.get("isDraft"):
        return None
    root = f"https://github.com/{repo}"
    tag_path = quote(tag, safe="")
    url = f"{root}/releases/tag/{tag_path}"
    has_package = any(a.get("name") == ZIP for a in release.get("assets", []))
    if not has_package:
        return None
    channel = "Beta" if release.get("isPrerelease") else "Stable"
    lines = short_notes(release.get("body") or "")
    return {"allowed_mentions": {"parse": [], "replied_user": False},
            "embeds": [{
                "title": f"ORBIT COMMUNITY | {channel} {tag}"[:256],
                "url": url,
                "description": lines,
                "color": 0xEBC452,
                "fields": [{
                    "name": "Windows x64",
                    "value": f"[Download ZIP]({root}/releases/download/{tag_path}/{ZIP})",
                }],
                "footer": {"text": "Orbit Community • Official GitHub release"},
            }]}


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def main():
    webhook = os.environ.get("DISCORD_RELEASE_WEBHOOK", "")
    if not webhook:
        print("No Discord release channel is configured.")
        return 0
    parts = urlsplit(webhook)
    if (parts.scheme != "https" or parts.netloc != "discord.com" or parts.query or parts.fragment
            or not re.fullmatch(r"/api/webhooks/[0-9]+/[A-Za-z0-9_-]+", parts.path)):
        print("The release webhook must be an unmodified Discord webhook URL.", file=sys.stderr)
        return 1
    try:
        payload = make_embed(json.load(sys.stdin), os.environ.get("GITHUB_REPOSITORY", ""))
        if not payload:
            print("No published Windows build to announce.")
            return 0
        request = Request(webhook + "?wait=true", data=json.dumps(payload).encode("utf-8"),
                          headers={"Content-Type": "application/json", "User-Agent": "OrbitCommunityRelease/1.0"},
                          method="POST")
        with build_opener(NoRedirect).open(request, timeout=15) as response:
            receipt = json.load(response)
        if not receipt.get("id"):
            print("Discord did not confirm a message.", file=sys.stderr)
            return 1
        print("Discord confirmed the release announcement.")
        return 0
    except Exception as exc:
        # Never print a request URL (the path includes the webhook token).
        status = getattr(exc, "code", None)
        print(f"Discord announcement failed ({'HTTP ' + str(status) if status else type(exc).__name__}).",
              file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
