"""Keep the public notes compatible with Sentinel's Discord changelog parser."""
import pathlib
import sys


def summary(text):
    lines = text.splitlines()
    headers = [i for i, line in enumerate(lines) if line.rstrip().lower() == "## discord summary"]
    if len(headers) != 1:
        raise ValueError("Expected exactly one ## Discord summary heading")
    bullets = []
    for line in lines[headers[0] + 1:]:
        if line.startswith("#"):
            break
        if not line.strip():
            continue
        if not line.startswith(("- ", "* ")):
            raise ValueError("Discord summary accepts only bullet lines")
        body = line[2:].strip()
        # Discord's JavaScript parser measures UTF-16 code units.
        if not body or len(body.encode("utf-16-le")) // 2 > 139:
            raise ValueError("Discord summary bullets must contain 1–139 characters")
        bullets.append(body)
    if not 1 <= len(bullets) <= 3:
        raise ValueError("The Discord summary must have 1–3 bullets")
    return bullets


if __name__ == "__main__":
    try:
        summary(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8"))
    except (IndexError, OSError, ValueError) as exc:
        sys.exit(f"Release notes rejected: {exc}")
