import importlib.util
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

SPEC = importlib.util.spec_from_file_location(
    "package_orbit", Path(__file__).resolve().parent.parent / "scripts" / "package_orbit.py"
)
PACK = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(PACK)


class PackageTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.flat = Path(self.tmp.name) / "flat.zip"
        self.manual = Path(self.tmp.name) / "manual.zip"
        self.payload = {name: b"public guide" for name in PACK.FILES}
        self.payload["Orbit.exe"] = b"MZ fake test executable"
        with ZipFile(self.flat, "w") as z:
            for name, content in self.payload.items():
                z.writestr(name, content)

    def test_wrap_and_verify_preserve_all_bytes(self):
        original = PACK.hash_file(self.flat)
        PACK.wrap(self.flat, self.manual, "sha256:" + original)
        self.assertEqual(PACK.archive_payload(self.manual, PACK.FOLDER), self.payload)
        with ZipFile(self.manual) as z:
            self.assertEqual(
                set(z.namelist()), {"ORBIT App/"} | {"ORBIT App/" + n for n in self.payload}
            )
        self.assertEqual(PACK.hash_file(self.flat), original)
        existing = PACK.hash_file(self.manual)
        with self.assertRaises(FileExistsError):
            PACK.wrap(self.flat, self.manual, None)
        self.assertEqual(PACK.hash_file(self.manual), existing)

    def test_rejects_wrong_digest_and_extra_files(self):
        with self.assertRaises(ValueError):
            PACK.wrap(self.flat, self.manual, "sha256:" + "0" * 64)
        with ZipFile(self.flat, "a") as z:
            z.writestr("private/test.txt", "unexpected")
        with self.assertRaises(ValueError):
            PACK.wrap(self.flat, self.manual, None)
        self.assertFalse(self.manual.exists())

    def test_rejects_mutated_payload(self):
        PACK.wrap(self.flat, self.manual, None)
        different = dict(self.payload, **{"Orbit.exe": b"MZ different test exe"})
        with self.assertRaises(ValueError):
            PACK.verify(different, self.manual)


if __name__ == "__main__":
    unittest.main()
