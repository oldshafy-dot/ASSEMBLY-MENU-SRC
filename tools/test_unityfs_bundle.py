import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PACKER = ROOT / "tools" / "build_unityfs_bundle.py"


class UnityFsBundleTests(unittest.TestCase):
    def test_unityfs_wrapper(self):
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
            self.assertEqual(data[:8], b"UnityFS\0")
            pos = 8
            self.assertEqual(struct.unpack_from(">I", data, pos)[0], 6)
            pos += 4
            for _ in range(2):
                end = data.index(0, pos)
                pos = end + 1

            declared_size, compressed_info, uncompressed_info, flags = struct.unpack_from(">QIII", data, pos)
            self.assertEqual(declared_size, len(data))
            self.assertEqual(compressed_info, uncompressed_info)
            self.assertEqual(flags, 0x40)

            table_start = pos + 20
            table_end = table_start + compressed_info
            table = data[table_start:table_end]
            self.assertEqual(struct.unpack_from(">i", table, 16)[0], 1)
            block_size, compressed_size, block_flags = struct.unpack_from(">IIH", table, 20)
            self.assertEqual(block_size, len(b"test-patch-payload"))
            self.assertEqual(compressed_size, block_size)
            self.assertEqual(block_flags, 0)
            self.assertEqual(struct.unpack_from(">i", table, 30)[0], 1)
            offset, size, node_flags = struct.unpack_from(">QQI", table, 34)
            self.assertEqual(offset, 0)
            self.assertEqual(size, len(b"test-patch-payload"))
            self.assertEqual(node_flags, 4)
            name_start = 54
            name_end = table.index(0, name_start)
            self.assertEqual(table[name_start:name_end].decode(), "codepatch/assembly-csharp-patch")
            self.assertEqual(data[table_end:table_end + size], b"test-patch-payload")


if __name__ == "__main__":
    unittest.main()
