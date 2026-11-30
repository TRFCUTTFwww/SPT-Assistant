"""Repair local Unity bundle stream addresses; keep game assets out of source control."""
import argparse
import hashlib
import json
from pathlib import Path
import sys

parser = argparse.ArgumentParser()
parser.add_argument('--modules', required=True)
parser.add_argument('--input', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args()
sys.path.insert(0, args.modules)
import UnityPy
from UnityPy.helpers.ResourceReader import get_resource_data

catalog = json.loads((args.input / 'catalog.json').read_text(encoding='utf-8-sig'))
args.output.mkdir(parents=True, exist_ok=True)
total_streams = 0
for template, entry in catalog.items():
    env = UnityPy.load(str(args.input / entry['file']))
    bundle = next(iter(env.files.values()))
    manifest = next(f for f in bundle.files.values() if hasattr(f, 'objects'))
    old_name = manifest.name
    cab = 'CAB-' + hashlib.sha256((template + '-archive-streams-v5').encode()).hexdigest()[:32]
    streams = []

    def visit(value):
        changed = False
        if isinstance(value, dict):
            if all(k in value for k in ('path', 'offset', 'size')) and value['path'] and value['size']:
                name = value['path'].replace('\\', '/').split('/')[-1]
                if name not in bundle.files:
                    raise ValueError('Missing bundled stream: ' + name)
                original = get_resource_data(value['path'], manifest, value['offset'], value['size'])
                if len(original) != value['size']:
                    raise ValueError('Truncated stream: ' + name)
                value['path'] = 'archive:/' + cab + '/' + name
                streams.append((value['path'], value['offset'], value['size'], hashlib.sha256(original).digest()))
                return True
            for child in value.values():
                changed = visit(child) or changed
        elif isinstance(value, (list, tuple)):
            for child in value:
                changed = visit(child) or changed
        return changed

    for obj in manifest.objects.values():
        if obj.type.name == 'MonoBehaviour':
            continue
        tree = obj.read_typetree()
        changed = visit(tree)
        if obj.type.name == 'Mesh':
            tree['m_IsReadable'] = True
            changed = True
        if changed:
            obj.save_typetree(tree)
    manifest.name = cab
    bundle.files[cab] = bundle.files.pop(old_name)
    output = args.output / entry['file']
    payload = bundle.save(packer='lz4')
    check = UnityPy.load(payload)
    if set(check.container) != set(env.container):
        raise ValueError('Prefab index changed: ' + template)
    owner = next(o.assets_file for o in check.objects)
    for path, offset, size, digest in streams:
        if hashlib.sha256(get_resource_data(path, owner, offset, size)).digest() != digest:
            raise ValueError('Stream payload changed: ' + path)
    for obj in check.objects:
        if obj.type.name == 'Mesh' and not obj.read_typetree()['m_IsReadable']:
            raise ValueError('Mesh CPU data unavailable: ' + template)
    temporary = output.with_suffix('.tmp')
    temporary.write_bytes(payload)
    temporary.replace(output)
    entry.update(bytes=len(payload), sha256=hashlib.sha256(payload).hexdigest(), streamPaths='archive', meshReadable=True)
    total_streams += len(streams)
(args.output / 'catalog.json').write_text(json.dumps(catalog, indent=2), encoding='utf-8')
print(f'Verified {len(catalog)} bundles and {total_streams} embedded streams; stream bytes preserved.')
