"""Convert a public GitHub release into one optional Discord embed."""
import json
import os
import re
import sys
from urllib.parse import quote, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener

ZIP = "Orbit-Community-win-x64.zip"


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
    lines = (release.get("body") or "").strip()
    if not lines:
        lines = "No separate change notes were included with this release."
    if len(lines) > 2600:
        cut = lines[:2500]
        newline = cut.rfind("\n")
        lines = (cut[:newline] if newline > 1900 else cut).rstrip() + "\n\n… [Read the full notes](" + url + ")"
    return {"allowed_mentions": {"parse": [], "replied_user": False},
            "embeds": [{
                "title": f"ORBIT COMMUNITY | {channel} {tag}"[:256],
                "url": url,
                "description": lines,
                "color": 0xEBC452,
                "fields": [{
                    "name": "Windows x64",
                    "value": f"[Download ZIP]({root}/releases/download/{tag_path}/{ZIP}) · [Release notes]({url}) · [Report a bug]({root}/issues/new)",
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
