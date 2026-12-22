#!/usr/bin/env python3
"""Create or verify the human-facing copy of the flat Orbit update package."""
import argparse
import hashlib
import re
import stat
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

FILES = ("Orbit.exe", "README.md", "BETA-TEST.md", "LICENSE")
FOLDER = "ORBIT App/"
EXE_LIMIT = 64 * 1024 * 1024
TEXT_LIMIT = 2 * 1024 * 1024


def archive_payload(path, folder=""):
    expected = {folder + name for name in FILES}
    if folder:
        expected.add(folder)
    with ZipFile(path) as archive:
        entries = archive.infolist()
        if len(entries) != len(expected) or {entry.filename for entry in entries} != expected:
            raise ValueError("Archive contains missing, duplicate, or unexpected paths.")
        if folder and (not archive.getinfo(folder).is_dir() or archive.getinfo(folder).file_size):
            raise ValueError("The manual archive does not have one empty directory entry.")
        data = {}
        for name in FILES:
            item = archive.getinfo(folder + name)
            limit = EXE_LIMIT if name == "Orbit.exe" else TEXT_LIMIT
            kind = stat.S_IFMT(item.external_attr >> 16)
            if not 0 < item.file_size <= limit or kind not in (0, stat.S_IFREG):
                raise ValueError("Archive entry has an unexpected size or file type: " + name)
            with archive.open(item) as source:
                data[name] = source.read(limit + 1)
            if len(data[name]) != item.file_size:
                raise ValueError("Archive entry length differs from its recorded size: " + name)
        if not data["Orbit.exe"].startswith(b"MZ"):
            raise ValueError("The archived executable does not have a Windows PE signature.")
        return data


def hash_file(path):
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for chunk in iter(lambda: source.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


def check_canonical(path, expected):
    if expected:
        if not re.fullmatch(r"sha256:[\da-fA-F]{64}", expected) or expected[7:].lower() != hash_file(path):
            raise ValueError("The canonical archive does not match GitHub's published SHA-256 digest.")
    return archive_payload(path)


def wrap(canonical, manual, expected):
    payload = check_canonical(canonical, expected)
    opened = False
    try:
        with ZipFile(manual, "x") as archive:
            opened = True
            root = ZipInfo(FOLDER)
            root.create_system = 3
            root.external_attr = ((stat.S_IFDIR | 0o755) << 16) | 0x10
            archive.writestr(root, b"")
            for name in FILES:
                info = ZipInfo(FOLDER + name)
                info.create_system = 3
                info.external_attr = (stat.S_IFREG | 0o644) << 16
                archive.writestr(info, payload[name], compress_type=ZIP_DEFLATED)
        verify(payload, manual)
    except FileExistsError:
        raise
    except Exception:
        if opened:
            manual.unlink(missing_ok=True)
        raise


def verify(payload, manual):
    if archive_payload(manual, FOLDER) != payload:
        raise ValueError("The archives do not contain identical files.")
    print("Verified one ORBIT App folder and four byte-identical files.")
    print("Orbit.exe SHA-256: " + hashlib.sha256(payload["Orbit.exe"]).hexdigest())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("wrap", "verify"))
    parser.add_argument("canonical", type=Path)
    parser.add_argument("manual", type=Path)
    parser.add_argument("--expected-canonical-digest")
    args = parser.parse_args()
    if args.mode == "wrap":
        wrap(args.canonical, args.manual, args.expected_canonical_digest)
    else:
        verify(check_canonical(args.canonical, args.expected_canonical_digest), args.manual)


if __name__ == "__main__":
    main()
