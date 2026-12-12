"""Read the registered character assets and run the pure Rig2D solver outside Unity.

Requires Python 3.10+ and .NET SDK 8+. Pass --sdk with the SDK root that contains
dotnet.exe or dotnet. No NuGet restore, Editor startup, or Unity project writes.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import tempfile
import zlib

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "Assets" / "RaidPartyManager"
ART = GAME / "Art" / "Rig2D"
SOLVER = GAME / "Presentation" / "Rig2D"


def require(ok: bool, reason: str) -> None:
    if not ok:
        raise ValueError(reason)


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def version(path: Path):
    return tuple(map(int, re.findall(r"\d+", path.name)[:3]))


def compiler(root: Path | None):
    if root:
        host = root / ("dotnet.exe" if os.name == "nt" else "dotnet")
    else:
        found = shutil.which("dotnet")
        require(bool(found), "Set --sdk to the .NET SDK root")
        host = Path(found).resolve()
        root = host.parent
    sdks = [p for p in (root / "sdk").glob("[0-9]*") if version(p) >= (8,)]
    require(bool(sdks), f"No .NET SDK 8 or later under {root}. Set --sdk explicitly.")
    sdk = max(sdks, key=version)
    target = version(sdk)[0]
    fx = max((root / "shared/Microsoft.NETCore.App").glob(f"{target}.*"), key=version)
    refs = max((root / "packs/Microsoft.NETCore.App.Ref").glob(f"{target}.*"), key=version)
    return host, sdk / "Roslyn/bincore/csc.dll", refs / f"ref/net{target}.0", fx.name


def check_png(path: Path, w: int, h: int) -> None:
    # An LFS pointer or an incomplete copy must not pass as a runtime atlas.
    with path.open("rb") as stream:
        require(stream.read(8) == b"\x89PNG\r\n\x1a\n", f"Expected an RGBA PNG at {path}. Check Git LFS.")
        seen = set()
        while True:
            header = stream.read(8)
            require(len(header) == 8, f"Truncated PNG at {path}")
            length, kind = struct.unpack(">I4s", header)
            require(length < 512 * 1024**2, f"Invalid PNG chunk in {path}")
            chunk = stream.read(length)
            crc = stream.read(4)
            require(len(chunk) == length and crc == struct.pack(">I", zlib.crc32(chunk, zlib.crc32(kind))),
                    f"PNG integrity error in {path}")
            if kind == b"IHDR":
                require(not seen and struct.unpack(">IIBB", chunk[:10]) == (w, h, 8, 6),
                        f"Size or RGBA mismatch in {path}")
            seen.add(kind)
            if kind == b"IEND":
                break
        require({b"IHDR", b"IDAT"} <= seen, f"Incomplete atlas at {path}")


def check_meta(path: Path, guids: set[str]) -> None:
    meta = Path(str(path) + ".meta").read_text(encoding="utf-8-sig")
    gid = re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$", meta)
    require(bool(gid) and gid[1] not in guids, f"Missing or duplicate GUID on {path}")
    guids.add(gid[1])
    if path.suffix == ".png":
        for key, expected in {"filterMode": 1, "nPOTScale": 0, "alphaUsage": 1,
                              "alphaIsTransparency": 1, "maxTextureSize": 4096}.items():
            values = re.findall(rf"(?m)^\s*{key}:\s*(\d+)\s*$", meta)
            require(bool(values) and all(int(v) == expected for v in values), f"{path}: {key}")


def inventory():
    catalog = ART / "Resources/Rig2D/catalog.json"
    ids = read_json(catalog)["ids"]
    require(ids and len(ids) == len(set(ids)), "Empty or duplicate registry entries")
    layouts = {}
    for path in ART.glob("*/Resources/Rig2D/*/rig_layout.json"):
        key = path.parent.name
        require(key not in layouts, "Duplicate Resources path " + key)
        layouts[key] = path
    require(set(ids) == set(layouts), "Registry and Resources differ " + str(set(ids) ^ set(layouts)))
    definitions = {}
    for asset in (GAME / "PrototypeData").rglob("*.asset"):
        txt = asset.read_text(encoding="utf-8-sig", errors="replace")
        if "::RaidPartyManager.Content.CharacterAsset" not in txt:
            continue
        if not re.search(r"(?m)^  battleSpriteSheet: .*?guid: [0-9a-f]{32}", txt):
            continue
        key = re.search(r'(?m)^  id: "?([^"\r\n]+)', txt)[1].strip()
        profession = int(re.search(r"(?m)^  profession: (\d+)", txt)[1])
        require(key not in definitions, f"Repeated character definition {key}")
        definitions[key] = (profession, "Enemies" in asset.parts)
    require(set(definitions) == set(ids), "Missing or extra actors " + str(set(definitions) ^ set(ids)))
    guids = set()
    check_meta(catalog, guids)
    entries = []
    for key in ids:
        path = layouts[key]
        layout = read_json(path)
        profession, enemy = definitions[key]
        require(layout["id"] == key and layout["schema"] == 2, "Incorrect layout for " + key)
        require(path.is_relative_to(ART / ("Enemies" if enemy else "Heroes")), "Wrong section for " + key)
        image = path.parent / "atlas.png"
        for resource in (path.parent, path, image):
            check_meta(resource, guids)
        check_png(image, layout["atlasWidth"], layout["atlasHeight"])
        entries.append(dict(id=key, enemy=enemy, profession=profession, layout=str(path)))
    return entries


def main() -> None:
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--sdk", type=Path, help="SDK root containing dotnet")
    args.add_argument("--report", type=Path, help="Write the JSON report outside Assets")
    opt = args.parse_args()
    host, csc, refs, runtime = compiler(opt.sdk.resolve() if opt.sdk else None)
    output = opt.report.resolve() if opt.report else None
    if output:
        require(output.suffix == ".json" and not output.is_relative_to(ROOT / "Assets"),
                "Use a .json report outside the game assets")
        output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="rig2d-check-", dir=output.parent if output else None) as temp:
        tmp = Path(temp)
        app = tmp / "Rig2DCheck.dll"
        sources = [SOLVER / f"{name}.cs" for name in (
            "RigLayout", "RegisteredPose", "RigMotion", "RigPerformance", "RigDeformation", "RigSilhouette", "RigSkin")]
        sources.append(ROOT / "Tools/Rig2DCheck.cs")
        config = {"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": runtime}}}
        app.with_suffix(".runtimeconfig.json").write_text(json.dumps(config), encoding="utf-8")
        # Response files keep long SDK paths within the Windows command line limit.
        rsp = tmp / "sources.rsp"
        opts = ["-nologo", "-nostdlib+", "-langversion:latest", "-optimize+", "-target:exe",
                "-warnaserror+", f'-out:"{app}"']
        opts.extend(f'-r:"{ref}"' for ref in sorted(refs.glob("*.dll")))
        opts.extend(f'"{src}"' for src in sources)
        rsp.write_text("\n".join(opts) + "\n", encoding="utf-8-sig")
        subprocess.run([host, csc, "-noconfig", "@" + str(rsp)], cwd=tmp, check=True)
        entries = inventory()
        roster = tmp / "catalog.json"
        roster.write_text(json.dumps(entries), encoding="utf-8")
        result = tmp / "check.json"
        subprocess.run([host, app, roster, result], cwd=tmp, check=True)
        checks = read_json(result)
        require(len(checks) == len(entries), "Incomplete output")
        maxima = {k: max(item[k] for item in checks) for k in ["plant", "support", "grip", "length", "menu"]}
        summary = dict(actors=len(entries), heroes=sum(not row["enemy"] for row in entries),
                       enemies=sum(row["enemy"] for row in entries),
                       layers=sum(row["layers"] for row in checks),
                       samples=sum(row["frames"] for row in checks),
                       activeTriangles=sum(row["triangles"] for row in checks),
                       minAreaRatio=min(row["minAreaRatio"] for row in checks),
                       curvedTrunks=sum(row["localBend"] > 0.01 for row in checks),
                       maxErrors=maxima)
        print(json.dumps(summary, ensure_ascii=False))
        if output:
            report = dict(summary=summary, actors=checks,
                          sources={p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sources})
            result.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
            os.replace(result, output)


if __name__ == "__main__":
    main()
