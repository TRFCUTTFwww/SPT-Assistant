"""Preserve the native directory layout of single-prefab UnityFS bundles."""


def serialized_entry(bundle):
    entries = [(name, file) for name, file in bundle.files.items() if file.flags & 4]
    if len(entries) != 1 or not entries[0][0].startswith('CAB-'):
        raise ValueError('Expected one named CAB serialized file in the model bundle')
    return entries[0]


def validate_model_layout(bundle):
    """Unity must see the CAB main file before its embedded resource streams."""
    name, _ = serialized_entry(bundle)
    if next(iter(bundle.files)) != name:
        raise ValueError('The CAB serialized file must be the first UnityFS directory entry')


def save_model_bundle(bundle):
    from UnityPy import load

    name, main = serialized_entry(bundle)
    bundle.files = {name: main, **{n: f for n, f in bundle.files.items() if n != name}}
    payload = bundle.save(packer='lz4')
    validate_model_layout(next(iter(load(payload).files.values())))
    return payload
