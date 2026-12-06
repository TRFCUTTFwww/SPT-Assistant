"""Stage a CAB-first local model library without changing any embedded assets.

Requires UnityPy. Extracted game assets remain local and must not be distributed.
The source library is read-only; install the verified output after backing it up.
"""
import argparse
import hashlib
import json
from pathlib import Path
import sys


def file_payloads(bundle):
    return {
        name: (file.flags, file.reader.bytes if hasattr(file, 'objects') else file.bytes)
        for name, file in bundle.files.items()
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--library', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--modules')
    args = parser.parse_args()
    if args.modules:
        sys.path.insert(0, args.modules)
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import UnityPy
    from UnityPy.streams import EndianBinaryReader
    from ContainerBundleLayout import save_model_bundle, serialized_entry, validate_model_layout

    source, output = args.library.resolve(), args.output.resolve()
    if source == output or source in output.parents or output in source.parents:
        raise ValueError('Use a separate output directory outside the source library')
    if output.exists() and any(output.iterdir()):
        raise ValueError('The output directory must be empty')
    catalog = json.loads((source / 'catalog.json').read_text(encoding='utf-8'))
    output.mkdir(parents=True, exist_ok=True)
    seen = set()
    reordered = streams = 0
    for template, entry in catalog.items():
        filename = entry['file']
        if Path(filename).name != filename or filename != template + '.bundle':
            raise ValueError('Invalid catalog file: ' + filename)
        raw = (source / filename).read_bytes()
        if len(raw) != entry['bytes'] or hashlib.sha256(raw).hexdigest() != entry['sha256']:
            raise ValueError('Source bundle differs from its catalog: ' + filename)
        env = UnityPy.load(raw)
        bundle = next(iter(env.files.values()))
        if list(env.container) != [template + '.prefab']:
            raise ValueError('Unexpected prefab index: ' + filename)
        before = file_payloads(bundle)
        names = {name.casefold() for name in before}
        if seen & names:
            raise ValueError('Duplicate internal file names across model bundles')
        seen.update(names)
        first, _ = serialized_entry(bundle)
        if next(iter(bundle.files)) != first:
            # Use opaque readers so repacking never reserializes native objects.
            bundle.files = {}
            for name, (flags, payload) in before.items():
                reader = EndianBinaryReader(payload)
                reader.flags = flags
                bundle.files[name] = reader
            raw = save_model_bundle(bundle)
            reordered += 1
        check = UnityPy.load(raw)
        verified = next(iter(check.files.values()))
        validate_model_layout(verified)
        if file_payloads(verified) != before or list(check.container) != [template + '.prefab']:
            raise ValueError('Embedded model data changed during repack: ' + filename)
        streams += len(before) - 1
        (output / filename).write_bytes(raw)
        entry.update(bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest(), serializedFirst=True)
    (output / 'catalog.json').write_text(json.dumps(catalog, indent=2) + '\n', encoding='utf-8')
    print(f'Verified {len(catalog)} bundles; reordered {reordered}; preserved {streams} resource streams byte-for-byte.')


if __name__ == '__main__':
    main()
