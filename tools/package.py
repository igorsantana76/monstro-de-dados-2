#!/usr/bin/env python3
"""Zip a build folder under one top-level folder name, e.g. web/..."""
import sys
import zipfile
from pathlib import Path


def main() -> int:
    if len(sys.argv) != 4:
        print("usage: package.py SRC_DIR OUT_ZIP TOP_FOLDER", file=sys.stderr)
        return 2
    src = Path(sys.argv[1])
    out = Path(sys.argv[2])
    top = sys.argv[3]
    if not src.is_dir():
        print(f"error: build folder not found: {src}", file=sys.stderr)
        return 1
    out.parent.mkdir(parents=True, exist_ok=True)
    files = sorted(p for p in src.rglob("*") if p.is_file())
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in files:
            archive.write(path, f"{top}/{path.relative_to(src).as_posix()}")
    print(f"{out}: {len(files)} files, {out.stat().st_size / 1024 / 1024:.1f} MB")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
