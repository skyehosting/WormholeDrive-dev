"""A copy of a built plugin in which one block was replaced: it stands in the content under other IDs, and the old ones are gone, as after an
update that made its model anew. Prints what BlockSuccessors would have to list (WORMHOLE_SELFTEST_SUCCESSORS).
python replaced.py <plugin folder> <copy to make> <block, such as WormholeDriveIndustrial>"""
import glob, os, re, shutil, struct, sys, uuid

M = (1 << 64) - 1
P1, P2, P3, P4, P5 = 0x9E3779B185EBCA87, 0xC2B2AE3D27D4EB4F, 0x165667B19E3779F9, 0x85EBCA77C2B2AE63, 0x27D4EB2F165667C5


def rotl(x, r):
    return ((x << r) | (x >> (64 - r))) & M


def step(acc, lane):
    return rotl((acc + lane * P2) & M, 31) * P1 & M


def xxh64(b, seed):
    n, i = len(b), 0
    if n >= 32:
        v = [(seed + P1 + P2) & M, (seed + P2) & M, seed, (seed - P1) & M]
        for lanes in struct.iter_unpack("<4Q", b[:n // 32 * 32]):
            v = [step(a, lane) for a, lane in zip(v, lanes)]
        i = n // 32 * 32
        h = (rotl(v[0], 1) + rotl(v[1], 7) + rotl(v[2], 12) + rotl(v[3], 18)) & M
        for a in v:
            h = ((h ^ step(0, a)) * P1 + P4) & M
    else:
        h = (seed + P5) & M
    h = (h + n) & M
    while i + 8 <= n:
        h = (rotl(h ^ step(0, struct.unpack_from("<Q", b, i)[0]), 27) * P1 + P4) & M
        i += 8
    if i + 4 <= n:
        h = (rotl(h ^ struct.unpack_from("<I", b, i)[0] * P1 & M, 23) * P2 + P3) & M
        i += 4
    for c in b[i:]:
        h = rotl(h ^ c * P5 & M, 11) * P1 & M
    h = (h ^ (h >> 33)) * P2 & M
    h = (h ^ (h >> 29)) * P3 & M
    return h ^ (h >> 32)


def sealed(b):
    """The game's archives (VR3B) hold a checksum of each of their four entries and one of the header, and are refused as a whole if one is wrong."""
    b, seed = bytearray(b), struct.unpack_from("<I", b)[0]
    for entry in (16, 52, 88, 132):
        offset, _, size = struct.unpack_from("<qQq", b, entry)
        if size > 0:
            struct.pack_into("<Q", b, entry + 8, xxh64(bytes(b[offset:offset + size]), seed))
    struct.pack_into("<Q", b, 8, 0)
    struct.pack_into("<Q", b, 8, xxh64(bytes(b[:192]), seed))
    return bytes(b)


def guid(text):
    return re.search(r'"Guid"\s*:\s*"([0-9a-f-]{36})"', text).group(1)


def main(source, copy, block):
    if os.path.exists(copy):
        shutil.rmtree(copy)
    shutil.copytree(source, copy)
    content = os.path.join(copy, "WormholeContent")
    files = {os.path.basename(f): open(f, encoding="utf-8-sig").read() for f in glob.glob(content + "/**/" + block + "*.def", recursive=True)
             if re.fullmatch(block + r"(_.*)?\.def", os.path.basename(f))}
    ids = {}
    for name, text in files.items():
        found = re.search(r'"Guid"\s*:\s*"([0-9a-f-]{36})"', text)
        if found:
            ids[found.group(1)] = str(uuid.uuid5(uuid.NAMESPACE_DNS, "successor of " + found.group(1)))
    old = {kind: guid(files[f"{block}_{kind}.def"]) for kind in ("ServerComposition", "Block", "BlockKind", "OwnGroup") if f"{block}_{kind}.def" in files}
    changed = 0
    for f in glob.glob(copy + "/**/*", recursive=True):
        if not os.path.isfile(f) or not f.endswith((".def", ".vrb", "WormholeDrive.dll")):
            continue
        was = now = open(f, "rb").read()
        for a, b in ids.items():
            now = now.replace(a.encode(), b.encode()).replace(uuid.UUID(a).bytes_le, uuid.UUID(b).bytes_le).replace(a.encode("utf-16-le"), b.encode("utf-16-le"))
        if now != was:
            changed += 1
            open(f, "wb").write(sealed(now) if now[:4] == b"VR3B" else now)
    print(f"{len(ids)} definitions of {block} under other IDs, {changed} files changed", file=sys.stderr)
    print(";".join(f"{a}={ids[a]}" for a in old.values()))


if __name__ == "__main__":
    main(*sys.argv[1:])
