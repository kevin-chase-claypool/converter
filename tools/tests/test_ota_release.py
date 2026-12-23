from __future__ import annotations

import json
import struct
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS_DIR))

import ota_release


class OtaReleaseTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.private = self.root / "signing-key.pem"
        self.public = self.root / "ota_public_key.pem"
        self.image = self.root / "firmware.bin"
        version_field = bytearray(32)
        version_field[:5] = b"1.2.3"
        descriptor = struct.pack("<IIII", 0xABCD5432, 0, 0, 0) + version_field
        self.image.write_bytes(b"\xe9" + bytes(0x1F) + descriptor + b"body")
        ota_release.generate_key_pair(self.private, self.public)

    def test_sign_and_verify_release(self) -> None:
        output = self.root / "release"
        manifest = ota_release.sign_image(self.image, "1.2.3", self.private, output)

        verified = ota_release.verify_release(output / "manifest.json", self.public, output)

        self.assertEqual(manifest, verified)
        self.assertEqual((output / manifest["file"]).read_bytes(), self.image.read_bytes())
        self.assertEqual(manifest["schema"], 1)
        self.assertEqual(manifest["version"], "1.2.3")

    def test_tampered_firmware_is_rejected(self) -> None:
        output = self.root / "release"
        manifest = ota_release.sign_image(self.image, "1.2.3", self.private, output)
        image = output / manifest["file"]
        image.write_bytes(image.read_bytes()[:-1] + b"\x00")

        with self.assertRaisesRegex(ota_release.ReleaseError, "does not match"):
            ota_release.verify_release(output / "manifest.json", self.public, output)

    def test_tampered_manifest_is_rejected(self) -> None:
        output = self.root / "release"
        ota_release.sign_image(self.image, "1.2.3", self.private, output)
        path = output / "manifest.json"
        manifest = json.loads(path.read_text(encoding="utf-8"))
        manifest["version"] = "9.9.9"
        path.write_text(json.dumps(manifest), encoding="utf-8")

        with self.assertRaisesRegex(ota_release.ReleaseError, "signature is invalid"):
            ota_release.verify_release(path, self.public, output)

    def test_invalid_versions_are_rejected(self) -> None:
        for version in ("1", "1.2", "1.2.3-beta", "01.2.3", "1.2.3.4"):
            with self.subTest(version=version):
                with self.assertRaises(ota_release.ReleaseError):
                    ota_release.validate_version(version)

    def test_embedded_version_must_match_manifest(self) -> None:
        with self.assertRaisesRegex(ota_release.ReleaseError, "embedded application version"):
            ota_release.sign_image(self.image, "1.2.4", self.private, self.root / "release")

    def test_non_esp_image_is_rejected(self) -> None:
        bogus = self.root / "bogus.bin"
        bogus.write_bytes(b"not firmware")
        with self.assertRaisesRegex(ota_release.ReleaseError, "not an ESP-IDF"):
            ota_release.sign_image(bogus, "1.2.3", self.private, self.root / "release")


if __name__ == "__main__":
    unittest.main()
