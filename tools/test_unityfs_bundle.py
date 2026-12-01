from pathlib import Path
import struct
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
PACKER = ROOT / "tools" / "build_unityfs_bundle.py"


def test_unityfs_wrapper():
    with tempfile.TemporaryDirectory() as td:
        td = Path(td)
        payload = td / "patch.bytes"
        output = td / "Assembly-CSharp-patch"
        payload.write_bytes(b"test-patch-payload")

        subprocess.run(
            [sys.executable, str(PACKER), "--input", str(payload), "--output", str(output)],
            check=True,
            cwd=ROOT,
        )

        data = output.read_bytes()
        assert data[:8] == b"UnityFS\0"

        pos = 8
        version = struct.unpack_from(">I", data, pos)[0]
        assert version == 6
        pos += 4

        for _ in range(2):
            end = data.index(0, pos)
            pos = end + 1

        declared_size, compressed_info, uncompressed_info, flags = struct.unpack_from(
            ">QIII", data, pos
        )
        assert declared_size == len(data)
        assert compressed_info == uncompressed_info
        assert flags == 0x40

        table_start = pos + 20
        table_end = table_start + compressed_info
        table = data[table_start:table_end]

        assert struct.unpack_from(">i", table, 16)[0] == 1
        block_size, compressed_size, block_flags = struct.unpack_from(">IIH", table, 20)
        assert block_size == len(b"test-patch-payload")
        assert compressed_size == block_size
        assert block_flags == 0

        node_count = struct.unpack_from(">i", table, 30)[0]
        assert node_count == 1
        offset, size, node_flags = struct.unpack_from(">QQI", table, 34)
        assert offset == 0
        assert size == len(b"test-patch-payload")
        assert node_flags == 4
        name_start = 54
        name_end = table.index(0, name_start)
        assert table[name_start:name_end].decode() == "codepatch/assembly-csharp-patch"
        assert data[table_end:table_end + size] == b"test-patch-payload"
