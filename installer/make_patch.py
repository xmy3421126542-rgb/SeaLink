"""Generate the 1.2.1 onboarding patch from an unmodified SeaLink 1.2.0 release.

Usage: python make_patch.py RELEASE_1_2_0 OUTPUT_1_2_1 [SOURCE_1_2_1]
Requires Python 3.11+. Runs offline. The optional source root uses the source
archive in RELEASE_1_2_0. Builds and source outputs must be separate directories.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import re
import struct
import tomllib
import zipfile

OLD = "1.2.0"
NEW = "1.2.1"
LOCALES = "assets/sealinkmain/lang/"
COPY = {
    "zh_cn": {
        "unbound": "按 %s 绑定当前角色。首次连接仅允许本机查询。",
        "readonly": "绑定成功，当前只读。需要让本机工具控制角色时，按 %s 授权。",
        "bound": "此角色已绑定，权限未变。",
        "enabled": "本机工具可以控制角色。按 %s 立即撤销授权。",
        "disabled": "已撤销控制权限，恢复只读。",
        "hud": "控制已开启  |  按 %s 撤权",
    },
    "en_us": {
        "unbound": "Press %s to bind this player. Local access starts in read-only mode.",
        "readonly": "Player bound. Read-only access is active. Press %s to allow local control.",
        "bound": "This player is already bound. Access is unchanged.",
        "enabled": "Local tools can control this player. Press %s to revoke access.",
        "disabled": "Control revoked. Read-only access restored.",
        "hud": "Control ON  |  Press %s to revoke",
    },
}


def require(ok, label):
    if not ok:
        raise ValueError(label)


def localize(name, data):
    table = json.loads(data)
    for key, msg in COPY[PurePosixPath(name).stem].items():
        key = "sealinkmain." + key
        require(table[key].count("%s") == msg.count("%s"), "Unexpected shortcut placeholder in " + key)
        table[key] = f"SeaLink {NEW} · {msg}"
    return (json.dumps(table, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def version_slot(data, value):
    """Locate the one CONSTANT_Utf8 value referenced by a CONSTANT_String."""
    require(data[:4] == b"\xca\xfe\xba\xbe", "Bad class magic")
    count, = struct.unpack_from(">H", data, 8)
    sizes = {3: 4, 4: 4, 5: 8, 6: 8, 7: 2, 8: 2, 9: 4, 10: 4, 11: 4,
             12: 4, 15: 3, 16: 2, 17: 4, 18: 4, 19: 2, 20: 2}
    pos, idx = 10, 1
    slot, refs = {}, set()
    while idx < count:
        tag = data[pos]
        pos += 1
        if tag == 1:
            size, = struct.unpack_from(">H", data, pos)
            pos += 2
            if data[pos:pos+size] == value:
                slot[idx] = pos
            pos += size
        else:
            if tag == 8:
                refs.add(struct.unpack_from(">H", data, pos)[0])
            pos += sizes[tag]
        idx += 2 if tag in (5, 6) else 1
    require(pos < len(data) and idx == count, "Malformed constant pool")
    require(len(slot) == 1 and data.count(value) == 1 and set(slot) <= refs, "Unexpected version string")
    return next(iter(slot.values()))


def stamp(data):
    before, after = OLD.encode(), NEW.encode()
    require(len(before) == len(after), "Different version lengths")
    pos = version_slot(data, before)
    result = data[:pos] + after + data[pos+len(before):]
    require(pos == version_slot(result, after) and before not in result, "ID patch mismatch")
    return result


def metadata(name, data):
    if name == "fabric.mod.json":
        entry = json.loads(data)
        require(entry["id"] == "sealinkmain", "Wrong Fabric mod")
    else:
        mods = tomllib.loads(data.decode("utf-8"))["mods"]
        require(len(mods) == 1 and mods[0]["modId"] == "sealinkmain", "Wrong Forge mod")
        entry = mods[0]
    return entry["version"]


def patch_jar(data, row):
    require(hashlib.sha256(data).hexdigest() == row["sha256"], "Bad input digest for " + row["file"])
    fabric = row["loader"] == "Fabric"
    cls = "local/sealink/" + ("FabricLink" if fabric else "MainLink") + ".class"
    meta = "fabric.mod.json" if fabric else "META-INF/mods.toml"
    if row["loader"] == "NeoForge" and row["mc"] != "1.20.4":
        meta = "META-INF/neoforge.mods.toml"
    locales = {LOCALES + code + ".json" for code in COPY}
    output = io.BytesIO()
    with zipfile.ZipFile(io.BytesIO(data)) as src, zipfile.ZipFile(output, "w") as dst:
        names = src.namelist()
        require(len(names) == len(set(names)), "Duplicate JAR entry")
        require({cls, meta} | locales <= set(names), "Missing SeaLink resources")
        for name in names:
            require(not re.search(r"^META-INF/.+\.(SF|DSA|RSA|EC)$", name, re.I), "Signed JAR rejected")
            body = src.read(name)
            if name == cls:
                require(struct.unpack_from(">H", body, 6)[0] == row["java"] + 44, "Wrong Java version")
                body = stamp(body)
            elif name == meta:
                require(metadata(name, body) == OLD and body.count(OLD.encode()) == 1, "Bad mod version")
                body = body.replace(OLD.encode(), NEW.encode())
                require(metadata(name, body) == NEW, "Bad generated metadata")
            elif name in locales:
                body = localize(name, body)
            require(OLD.encode() not in body, "Unexpected stale version in " + name)
            info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))
            info.create_system = 3
            info.external_attr = (0o40755 if name.endswith("/") else 0o100644) << 16
            dst.writestr(info, body, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    with zipfile.ZipFile(output) as check:
        require(check.testzip() is None, "Invalid output archive")
    return output.getvalue()


def write(root, rel, body):
    dest = root / rel
    require(root in dest.resolve().parents, "Output path outside destination")
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists():
        require(dest.is_file() and dest.read_bytes() == body, f"Use a clean output directory for {dest.name}")
    else:
        with dest.open("xb") as file:
            file.write(body)


def sources(release, target):
    archive = release / f"SeaLink-{OLD}-source.zip"
    with zipfile.ZipFile(archive) as src:
        for name in src.namelist():
            parts = PurePosixPath(name).parts
            require(parts and parts[0] == f"SeaLink-{OLD}" and ".." not in parts
                    and not any(c in name for c in ("\\", ":")), "Invalid source entry")
            if len(parts) < 2 or parts[1] == "installer" or name.endswith("/"):
                continue
            rel = PurePosixPath(*parts[1:])
            body = src.read(name)
            if rel.suffix != ".jar":
                body = body.replace(OLD.encode(), NEW.encode())
            if str(rel).startswith("src/main/resources/" + LOCALES) and rel.suffix == ".json":
                body = localize(name, body)
            write(target, rel, body)
    write(target, "PATCH.md", (
        "# SeaLink 1.2.1\n\n"
        "本补丁更新首次绑定、授权和撤权的中英文提示，并显示当前模组版本。原有快捷键占位符保留，"
        "用于显示当前快捷键。接口和控制权限保持不变。\n\n"
        "This patch adds the mod version to onboarding and permission messages in Chinese and English. "
        "Shortcut placeholders still resolve to the current keys. The bridge protocol is unchanged.\n\n"
        "The installer packages the compiled 1.2.0 clients with updated language resources, mod metadata "
        "and a version string in the constant pool. Executable instructions are unchanged. "
        "The included sources reflect the same changes. Live game testing remains pending.\n"
    ).encode("utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("release", type=Path)
    parser.add_argument("target", type=Path)
    parser.add_argument("source", type=Path, nargs="?")
    args = parser.parse_args()
    release = args.release.resolve(strict=True)
    target = args.target.resolve()
    source = args.source.resolve() if args.source else None
    roots = [release, target] + ([source] if source else [])
    for i, a in enumerate(roots):
        for b in roots[i+1:]:
            require(a != b and a not in b.parents and b not in a.parents, "Keep all output directories separate")
    rows = json.loads((release / "versions.json").read_text(encoding="utf-8"))
    require(len(rows) == len({r["file"] for r in rows}) == 47, "Expected 47 distinct builds")
    for row in rows:
        loader, mc = row["loader"], row["mc"]
        require(loader in ("Fabric", "Forge", "NeoForge") and re.fullmatch(r"1\.\d+(?:\.\d+)?", mc),
                "Invalid game/loader combination")
        prefix = f"mods/{loader}/sealink-{loader.lower()}-{mc}-"
        require(row["file"] == prefix + OLD + ".jar", "Unexpected file path")
        body = patch_jar((release / row["file"]).read_bytes(), row)
        row["file"] = prefix + NEW + ".jar"
        row["sha256"] = hashlib.sha256(body).hexdigest()
        write(target, row["file"], body)
    write(target, "versions.json", (json.dumps(rows, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
    if source:
        sources(release, source)
    print(f"SeaLink {NEW}: checked {len(rows)} client archives")


if __name__ == "__main__":
    main()
