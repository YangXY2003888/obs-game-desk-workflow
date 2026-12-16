"""Fetch pinned public components into an ignored folder. Never uploads project files."""
from __future__ import annotations

from pathlib import Path
from hashlib import sha256
from urllib.request import Request, urlopen
from zipfile import ZipFile
import argparse
import io
import os
import shutil
import tempfile

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / ".cache"
PACKAGES = {
    "runtime": (
        "https://codeload.github.com/waifucave/mochi2d/zip/c9076b1e1454332750061774a80dccf999231264",
        "c970be2d9b00c639f822b8574efbbb868f96d6c39b9ac95293440a2779147c55",
    ),
    "rig": (
        "https://codeload.github.com/realwandering/live2d-autorig-claude/zip/9c21423559cd4dafebf4c4304f1b2dacdd9f7d31",
        "13ed5fee9415c478d5c0db381cbdfe802265d13934c76c667beb81e30a746722",
    ),
    "sdl": (
        "https://github.com/libsdl-org/SDL/releases/download/release-3.4.22/SDL3-3.4.22-win32-x64.zip",
        "274a51d063f1e66dc4a529af80e52e5f9de382be3f045b84f0560d76b277f417",
    ),
}


def wanted(package, name):
    if package == "sdl":
        return name in ("SDL3.dll", "LICENSE.txt")
    if name in ("LICENSE", "THIRD_PARTY_NOTICES.md"):
        return True
    if package == "runtime":
        return name.startswith("src/") and name.endswith(".ts")
    return name in {
        "src/moc3/__init__.py", "src/moc3/io.py", "src/moc3/_layout.py",
        "src/autorig/__init__.py", "src/autorig/mesh.py", "src/autorig/build.py",
    }


def fetch(package, offline):
    url, digest = PACKAGES[package]
    archive = CACHE / (package + ".zip")
    if archive.exists():
        data = archive.read_bytes()
    else:
        if offline:
            raise SystemExit(f"Missing cached dependency {archive.name}")
        req = Request(url, headers={"User-Agent": "GameDesk-Source-Build/1"})
        with urlopen(req, timeout=60) as response:
            if not response.geturl().startswith("https://"):
                raise SystemExit("HTTPS required")
            data = response.read(12 * 1024 * 1024)
    if sha256(data).hexdigest() != digest:
        raise SystemExit(f"Unexpected checksum for {package}. Check the upstream release.")
    if not archive.exists():
        with archive.open("xb") as handle:
            handle.write(data)
    dest = CACHE / package
    if dest.is_symlink() or dest.resolve().parent != CACHE.resolve():
        raise SystemExit("Invalid cache location")
    with ZipFile(io.BytesIO(data)) as zf:
        for info in zf.infolist():
            name = info.filename if package == "sdl" else info.filename.partition("/")[2]
            if not wanted(package, name):
                continue
            target = dest / name
            if not target.resolve().is_relative_to(dest.resolve()) or target.is_symlink():
                raise SystemExit("Invalid archive destination")
            target.parent.mkdir(exist_ok=True, parents=True)
            with zf.open(info) as src, tempfile.NamedTemporaryFile(dir=target.parent, delete=False) as tmp:
                shutil.copyfileobj(src, tmp)
            os.replace(tmp.name, target)
    print(f"{package} verified  {digest[:12]}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    parser.add_argument("--windows", action="store_true", help="Fetch SDL3 for the Windows host")
    args = parser.parse_args()
    CACHE.mkdir(exist_ok=True)
    if CACHE.is_symlink() or CACHE.resolve().parent != ROOT:
        raise SystemExit("Keep .cache inside this project")
    for key in ("runtime", "rig", "sdl"):
        if key != "sdl" or args.windows:
            fetch(key, args.offline)
