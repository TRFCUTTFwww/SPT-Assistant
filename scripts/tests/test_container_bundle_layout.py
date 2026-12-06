"""Binary regression checks; synthetic payloads contain no game assets."""
import argparse
from pathlib import Path
import sys
import unittest

parser = argparse.ArgumentParser()
parser.add_argument('--modules')
args, remaining = parser.parse_known_args()
if args.modules:
    sys.path.insert(0, args.modules)
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import UnityPy
from UnityPy.enums import ArchiveFlags
from UnityPy.files.BundleFile import BundleFile
from UnityPy.streams import EndianBinaryReader
from ContainerBundleLayout import save_model_bundle, validate_model_layout


def fixture(entries):
    bundle = BundleFile.__new__(BundleFile)
    bundle.signature, bundle.version = 'UnityFS', 8
    bundle.version_player, bundle.version_engine = '5.x.x', '6000.5.7f1'
    bundle.dataflags = ArchiveFlags(194)
    bundle._uses_block_alignment = True
    bundle.files = {}
    for name, flags, data in entries:
        reader = EndianBinaryReader(data)
        reader.flags = flags
        bundle.files[name] = reader
    return bundle


class LayoutChecks(unittest.TestCase):
    cab = 'CAB-' + '1' * 32
    # Opaque payloads exercise UnityFS directory and compression handling only.
    assets = b'opaque-native-components\x00\xff\x00' * 17000
    stream = bytes(range(256)) * 513

    def read(self, payload):
        return next(iter(UnityPy.load(payload).files.values()))

    def test_resource_first_archive_is_rejected(self):
        bad = fixture([('texture.resource', 0, self.stream), (self.cab, 4, self.assets)])
        with self.assertRaisesRegex(ValueError, 'first'):
            validate_model_layout(self.read(bad.save(packer='lz4')))

    def test_binary_round_trip_preserves_payloads_and_flags(self):
        original = fixture([('texture.resource', 0, self.stream), (self.cab, 4, self.assets),
                            ('mesh.resource', 0, self.stream[::-1])])
        result = self.read(save_model_bundle(original))
        validate_model_layout(result)
        self.assertEqual(list(result.files), [self.cab, 'texture.resource', 'mesh.resource'])
        self.assertEqual({n: (f.flags, f.bytes) for n, f in result.files.items()},
                         {self.cab: (4, self.assets), 'texture.resource': (0, self.stream),
                          'mesh.resource': (0, self.stream[::-1])})

    def test_already_correct_layout_is_stable(self):
        original = fixture([(self.cab, 4, self.assets), ('texture.resource', 0, self.stream)])
        first = save_model_bundle(original)
        self.assertEqual(save_model_bundle(self.read(first)), first)

    def test_inline_model_without_streams(self):
        result = self.read(save_model_bundle(fixture([(self.cab, 4, self.assets)])))
        self.assertEqual(list(result.files), [self.cab])

    def test_missing_serialized_file_is_rejected(self):
        with self.assertRaises(ValueError):
            save_model_bundle(fixture([('mesh.resource', 0, self.stream)]))

    def test_multiple_serialized_files_are_rejected(self):
        with self.assertRaises(ValueError):
            save_model_bundle(fixture([(self.cab, 4, self.assets), ('CAB-' + '2' * 32, 4, self.assets)]))

    def test_unnamed_serialized_file_is_rejected(self):
        with self.assertRaises(ValueError):
            save_model_bundle(fixture([('model', 4, self.assets)]))


if __name__ == '__main__':
    unittest.main(argv=[__file__, *remaining])
