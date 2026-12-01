#!/usr/bin/env python3
"""Wrap an IFix patch payload in a UnityFS v6 container.

This produces a real UnityFS archive container with one uncompressed member.
The member is intentionally named like the codepatch bundle used by the
reference artifact: codepatch/assembly-csharp-patch.
"""

from __future__ import annotations

import argparse
import hashlib
import struct
from pathlib import Path


def cstring(value: str) -> bytes:
    return value.encode("utf-8") + b"\x00"


def build_unityfs(payload: bytes, engine_version: str = "2018.4.12f1") -> bytes:
    player_version = "5.x.x"
    member_name = "codepatch/assembly-csharp-patch"

    # UnityFS v6, no block compression, blocks-info at the beginning.
    # 0x40 is the UnityFS v6 header/layout flag used by the reference
    # producer for an uncompressed block table/data layout.
    flags = 0x40

    # Blocks-info table:
    # 16-byte hash of the uncompressed data stream
    # int32 block count
    # uint32 uncompressed size, uint32 compressed size, uint16 flags
    # int32 node count
    # int64 offset, int64 size, uint32 node flags, cstring path
    data_hash = hashlib.md5(payload).digest()
    table = bytearray()
    table += data_hash
    table += struct.pack(">i", 1)
    table += struct.pack(">IIH", len(payload), len(payload), 0)
    table += struct.pack(">i", 1)
    table += struct.pack(">QQI", 0, len(payload), 0x4)
    table += cstring(member_name)

    header = bytearray()
    header += b"UnityFS\x00"
    header += struct.pack(">I", 6)
    header += cstring(player_version)
    header += cstring(engine_version)

    header_size_without_fixed = len(header)
    fixed_size = 20
    total_size = header_size_without_fixed + fixed_size + len(table) + len(payload)

    header += struct.pack(">QIII", total_size, len(table), len(table), flags)

    return bytes(header) + bytes(table) + payload


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()

    source = Path(args.input)
    output = Path(args.output)
    payload = source.read_bytes()

    if not payload:
        raise SystemExit("Input patch is empty.")

    bundle = build_unityfs(payload)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_bytes(bundle)

    print(f"BUILT UNITYFS: {output}")
    print(f"payload_size={len(payload)} bundle_size={len(bundle)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
