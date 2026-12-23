#!/usr/bin/env python3
"""Create and verify signed ESP32-P4 firmware releases for PI4-hosted OTA."""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import os
import re
import shutil
import struct
import sys
from pathlib import Path

from cryptography.exceptions import InvalidSignature
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec

SCHEMA = 1
VERSION_RE = re.compile(r"^(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})$")
IMAGE_NAME = "xytheta-esp32p4-eth.bin"
MANIFEST_NAME = "manifest.json"
MAX_IMAGE_BYTES = 0x800000


class ReleaseError(ValueError):
    """Raised when release input cannot produce a valid signed manifest."""


def validate_version(version: str) -> str:
    if not VERSION_RE.fullmatch(version):
        raise ReleaseError("version must be three numeric components, for example 0.2.0")
    return version


def canonical_payload(version: str, filename: str, size: int, sha256: str) -> bytes:
    validate_version(version)
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]{3,63}\.bin", filename):
        raise ReleaseError("invalid firmware filename")
    if not 0 < size <= MAX_IMAGE_BYTES:
        raise ReleaseError(f"firmware must be between 1 and {MAX_IMAGE_BYTES} bytes")
    if not re.fullmatch(r"[0-9a-f]{64}", sha256):
        raise ReleaseError("SHA-256 must be 64 lowercase hexadecimal characters")
    return f"xytheta-esp32p4-ota-v1\n{version}\n{filename}\n{size}\n{sha256}\n".encode("ascii")


def image_version(image: bytes) -> str:
    """Return the ESP-IDF application descriptor version without esptool."""
    if len(image) < 0x50 or image[0] != 0xE9 or struct.unpack_from("<I", image, 0x20)[0] != 0xABCD5432:
        raise ReleaseError("input is not an ESP-IDF ESP32-P4 application image")
    raw = image[0x30:0x50].split(b"\0", 1)[0]
    try:
        version = raw.decode("ascii")
    except UnicodeDecodeError as exc:
        raise ReleaseError("application descriptor has a non-ASCII version") from exc
    validate_version(version)
    return version


def generate_key_pair(private_path: Path, public_path: Path) -> None:
    if private_path.exists() or public_path.exists():
        raise ReleaseError("refusing to overwrite an existing signing key")
    private_path.parent.mkdir(parents=True, exist_ok=True)
    public_path.parent.mkdir(parents=True, exist_ok=True)
    private_key = ec.generate_private_key(ec.SECP256R1())
    private_bytes = private_key.private_bytes(
        encoding=serialization.Encoding.PEM,
        format=serialization.PrivateFormat.PKCS8,
        encryption_algorithm=serialization.NoEncryption(),
    )
    public_bytes = private_key.public_key().public_bytes(
        encoding=serialization.Encoding.PEM,
        format=serialization.PublicFormat.SubjectPublicKeyInfo,
    )
    private_path.write_bytes(private_bytes)
    public_path.write_bytes(public_bytes)
    try:
        os.chmod(private_path, 0o600)
    except OSError:
        pass


def load_private_key(path: Path) -> ec.EllipticCurvePrivateKey:
    key = serialization.load_pem_private_key(path.read_bytes(), password=None)
    if not isinstance(key, ec.EllipticCurvePrivateKey) or not isinstance(key.curve, ec.SECP256R1):
        raise ReleaseError("signing key must be an ECDSA P-256 private key")
    return key


def sign_image(image_path: Path, version: str, private_key_path: Path, output_dir: Path) -> dict:
    validate_version(version)
    image = image_path.read_bytes()
    if not 0 < len(image) <= MAX_IMAGE_BYTES:
        raise ReleaseError(f"firmware must be between 1 and {MAX_IMAGE_BYTES} bytes")
    embedded_version = image_version(image)
    if embedded_version != version:
        raise ReleaseError(
            f"embedded application version {embedded_version!r} does not match requested version {version!r}"
        )
    sha256 = hashlib.sha256(image).hexdigest()
    payload = canonical_payload(version, IMAGE_NAME, len(image), sha256)
    signature = load_private_key(private_key_path).sign(payload, ec.ECDSA(hashes.SHA256()))
    manifest = {
        "schema": SCHEMA,
        "version": version,
        "file": IMAGE_NAME,
        "size": len(image),
        "sha256": sha256,
        "signature": base64.b64encode(signature).decode("ascii"),
    }
    output_dir.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(image_path, output_dir / IMAGE_NAME)
    (output_dir / MANIFEST_NAME).write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return manifest


def verify_release(manifest_path: Path, public_key_path: Path, image_dir: Path | None = None) -> dict:
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    required = {"schema", "version", "file", "size", "sha256", "signature"}
    if set(manifest) != required or manifest["schema"] != SCHEMA:
        raise ReleaseError("unexpected manifest schema or fields")
    if manifest["file"] != IMAGE_NAME:
        raise ReleaseError("unexpected firmware filename")
    payload = canonical_payload(manifest["version"], manifest["file"], manifest["size"], manifest["sha256"])
    public_key = serialization.load_pem_public_key(public_key_path.read_bytes())
    if not isinstance(public_key, ec.EllipticCurvePublicKey) or not isinstance(public_key.curve, ec.SECP256R1):
        raise ReleaseError("public key must be ECDSA P-256")
    try:
        public_key.verify(base64.b64decode(manifest["signature"], validate=True), payload, ec.ECDSA(hashes.SHA256()))
    except (InvalidSignature, ValueError) as exc:
        raise ReleaseError("manifest signature is invalid") from exc
    if image_dir is not None:
        image_path = image_dir / manifest["file"]
        image = image_path.read_bytes()
        if len(image) != manifest["size"] or hashlib.sha256(image).hexdigest() != manifest["sha256"]:
            raise ReleaseError("firmware does not match the signed size and SHA-256")
    return manifest


def make_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)

    keygen = commands.add_parser("keygen", help="generate a new ECDSA P-256 signing key pair")
    keygen.add_argument("--private-key", type=Path, required=True, help="private key output; keep off this repository")
    keygen.add_argument("--public-key", type=Path, required=True, help="public key to embed in firmware")

    sign = commands.add_parser("sign", help="sign an ESP-IDF application image and publish its manifest")
    sign.add_argument("--image", type=Path, required=True)
    sign.add_argument("--version", required=True)
    sign.add_argument("--private-key", type=Path, required=True)
    sign.add_argument("--output-dir", type=Path, required=True)

    verify = commands.add_parser("verify", help="verify a manifest signature and optionally the firmware image")
    verify.add_argument("--manifest", type=Path, required=True)
    verify.add_argument("--public-key", type=Path, required=True)
    verify.add_argument("--image-dir", type=Path)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = make_parser().parse_args(argv)
    try:
        if args.command == "keygen":
            generate_key_pair(args.private_key, args.public_key)
            print(f"Wrote private key: {args.private_key}")
            print(f"Wrote public key:  {args.public_key}")
        elif args.command == "sign":
            manifest = sign_image(args.image, args.version, args.private_key, args.output_dir)
            print(json.dumps(manifest, indent=2))
        elif args.command == "verify":
            manifest = verify_release(args.manifest, args.public_key, args.image_dir)
            print(f"Verified signed release {manifest['version']} ({manifest['size']} bytes)")
    except (OSError, ReleaseError, json.JSONDecodeError) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
