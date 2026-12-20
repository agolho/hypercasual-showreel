"""Copy one old game into GamesSoup, taking only what its scenes actually use.

Walks the GUID references from the given root scenes (plus every Resources folder,
all scripts and the URP settings) through scenes, prefabs, materials, controllers,
.meta files and so on, then copies the reachable assets with their .meta files so
the original GUIDs (and therefore every reference) survive.

Usage:
  python -I port_game.py <src_project> <dst_project> <GameName> <root scene> [<root scene> ...]
      [--shared-plugin <Plugins/Name>]...   plugin folders that go to Assets/Shared/Plugins/<Name>
      [--skip <prefix>]...                  asset paths (relative to Assets/) never copied
      [--dry-run]

The original project is only read, never written.
"""
import os
import re
import shutil
import sys
import uuid

TEXT_EXT = {
    ".unity", ".prefab", ".mat", ".asset", ".controller", ".overrideController", ".anim",
    ".mask", ".playable", ".physicMaterial", ".physicsMaterial2D", ".spriteatlas", ".guiskin",
    ".fontsettings", ".mixer", ".lighting", ".flare", ".renderTexture", ".cubemap", ".signal",
    ".shadergraph", ".shadersubgraph", ".vfx", ".terrainlayer", ".brush", ".preset",
}
SHADER_EXT = {".shader", ".cginc", ".hlsl", ".compute", ".glslinc"}
CODE_EXT = {".cs", ".asmdef", ".asmref", ".dll", ".jslib", ".rsp"}
GUID_RE = re.compile(rb"guid\W{1,4}([0-9a-f]{32})")


def main():
    args = sys.argv[1:]
    shared, skips, roots, dry = [], [], [], False
    pos = []
    i = 0
    while i < len(args):
        a = args[i]
        if a == "--shared-plugin":
            shared.append(args[i + 1].replace("\\", "/").strip("/")); i += 2; continue
        if a == "--skip":
            skips.append(args[i + 1].replace("\\", "/").strip("/")); i += 2; continue
        if a == "--dry-run":
            dry = True; i += 1; continue
        pos.append(a); i += 1
    src, dst, game = pos[0], pos[1], pos[2]
    roots = pos[3:]
    src_assets = os.path.join(src, "Assets")

    guid_to_path = {}
    all_files = []
    for d, dirs, files in os.walk(src_assets):
        dirs[:] = [x for x in dirs if not x.endswith("~") and not x.startswith(".")]
        for f in files:
            full = os.path.join(d, f)
            rel = os.path.relpath(full, src_assets).replace("\\", "/")
            if f.endswith(".meta"):
                try:
                    with open(full, "rb") as fh:
                        m = re.search(rb"^guid: ([0-9a-f]{32})", fh.read(512), re.M)
                    if m:
                        guid_to_path[m.group(1).decode()] = rel[:-5]
                except OSError:
                    pass
            else:
                all_files.append(rel)

    def skipped(rel):
        return any(rel == s or rel.startswith(s + "/") for s in skips)

    todo = [r.replace("\\", "/") for r in roots]
    for rel in all_files:
        ext = os.path.splitext(rel)[1]
        parts = rel.split("/")
        if "Resources" in parts:
            todo.append(rel)                       # loaded by path at runtime
        elif ext in CODE_EXT and "Plugins" not in parts[:1]:
            todo.append(rel)                       # types are referenced by name, not GUID
        elif rel.startswith("Settings/"):
            todo.append(rel)                       # the game's own URP assets
    for s in shared:
        todo += [r for r in all_files if r.startswith(s + "/")]

    seen = set()
    while todo:
        rel = todo.pop()
        if rel in seen or skipped(rel):
            continue
        full = os.path.join(src_assets, rel)
        if os.path.isdir(full):
            todo += [r for r in all_files if r.startswith(rel + "/")]
            continue
        if not os.path.isfile(full):
            continue
        seen.add(rel)
        ext = os.path.splitext(rel)[1]
        blobs = []
        if ext in TEXT_EXT:
            with open(full, "rb") as fh:
                blobs.append(fh.read())
        if os.path.isfile(full + ".meta"):
            with open(full + ".meta", "rb") as fh:
                blobs.append(fh.read())            # model/texture metas carry material and sprite refs
        for b in blobs:
            for g in GUID_RE.findall(b):
                p = guid_to_path.get(g.decode())
                if p:
                    todo.append(p)
        if ext in SHADER_EXT:                      # #include paths are relative: take the folder
            folder = os.path.dirname(rel)
            todo += [r for r in all_files if os.path.dirname(r) == folder]

    def dest_for(rel):
        for s in shared:
            if rel.startswith(s + "/"):
                return os.path.join(dst, "Assets", "Shared", "Plugins", s.rsplit("/", 1)[-1], rel[len(s) + 1:])
        return os.path.join(dst, "Assets", "Games", game, rel)

    # ---- dedupe against what is already in the destination project ----
    dst_guid = {}
    for d, dirs, files in os.walk(os.path.join(dst, "Assets")):
        for f in files:
            if f.endswith(".meta"):
                with open(os.path.join(d, f), "rb") as fh:
                    m = re.search(rb"^guid: ([0-9a-f]{32})", fh.read(512), re.M)
                if m:
                    dst_guid[m.group(1).decode()] = os.path.join(d, f)[:-5]

    def read(pth):
        with open(pth, "rb") as fh:
            return fh.read()

    def guid_of(rel):
        m = os.path.join(src_assets, rel + ".meta")
        if not os.path.isfile(m):
            return None
        g = re.search(rb"^guid: ([0-9a-f]{32})", read(m)[:512], re.M)
        return g.group(1).decode() if g else None

    remap = {}       # old guid -> new guid (files that get their own copy)
    reuse = set()    # rel paths satisfied by an identical asset already in the project
    for rel in seen:
        g = guid_of(rel)
        if not g or g not in dst_guid:
            continue
        other = dst_guid[g]
        is_shared = any(rel.startswith(s + "/") for s in shared)
        same = os.path.isfile(other) and read(other) == read(os.path.join(src_assets, rel))
        if is_shared or (same and os.path.splitext(rel)[1] not in CODE_EXT):
            reuse.add(rel)
        else:
            remap[g] = uuid.uuid4().hex
    # an identical asset that points at something we re-GUID'd must get its own copy too
    changed = True
    while changed:
        changed = False
        for rel in list(reuse):
            if any(rel.startswith(s + "/") for s in shared):
                continue
            blobs = [read(os.path.join(src_assets, rel))] if os.path.splitext(rel)[1] in TEXT_EXT else []
            if os.path.isfile(os.path.join(src_assets, rel + ".meta")):
                blobs.append(read(os.path.join(src_assets, rel + ".meta")))
            if any(g.decode() in remap for b in blobs for g in GUID_RE.findall(b)):
                reuse.discard(rel)
                remap[guid_of(rel)] = uuid.uuid4().hex
                changed = True
    remap_b = {k.encode(): v.encode() for k, v in remap.items()}

    def rewrite(data):
        if not remap_b:
            return data
        return re.sub(rb"[0-9a-f]{32}", lambda m: remap_b.get(m.group(0), m.group(0)), data)

    total = 0
    copied = 0
    for rel in sorted(seen - reuse):
        src_f = os.path.join(src_assets, rel)
        total += os.path.getsize(src_f)
        copied += 1
        if dry:
            continue
        out = dest_for(rel)
        if os.path.exists(out) and any(rel.startswith(s + "/") for s in shared):
            continue                                # never overwrite a shared plugin
        os.makedirs(os.path.dirname(out), exist_ok=True)
        ext = os.path.splitext(rel)[1]
        if ext in TEXT_EXT:
            with open(out, "wb") as fh:
                fh.write(rewrite(read(src_f)))
        else:
            shutil.copy2(src_f, out)
        if os.path.isfile(src_f + ".meta"):
            with open(out + ".meta", "wb") as fh:
                fh.write(rewrite(read(src_f + ".meta")))
    # folder metas: keep GUIDs unless they collide with a folder already in the project
    if not dry:
        dirs = {os.path.dirname(r) for r in seen - reuse}
        for d in list(dirs):
            while d:
                dirs.add(d)
                d = os.path.dirname(d)
        for d in dirs:
            m = os.path.join(src_assets, d + ".meta")
            if os.path.isfile(m):
                out = dest_for(d + "/x")
                out_meta = os.path.dirname(out) + ".meta"
                if not os.path.exists(out_meta) and os.path.basename(os.path.dirname(out)) not in ("Plugins",):
                    data = read(m)
                    g = re.search(rb"^guid: ([0-9a-f]{32})", data, re.M)
                    if g and g.group(1).decode() in dst_guid:
                        data = data.replace(g.group(1), uuid.uuid4().hex.encode())
                    with open(out_meta, "wb") as fh:
                        fh.write(data)
    print(f"reused {len(reuse)} identical assets already in the project, re-GUID'd {len(remap)}")
    seen = seen - reuse
    print(f"{len(seen)} files, {total / 1048576:.1f} MB (of {len(all_files)} files in the source)")
    big = sorted(seen, key=lambda r: -os.path.getsize(os.path.join(src_assets, r)))[:15]
    for r in big:
        print(f"  {os.path.getsize(os.path.join(src_assets, r)) / 1048576:7.1f} MB  {r}")


if __name__ == "__main__":
    main()
