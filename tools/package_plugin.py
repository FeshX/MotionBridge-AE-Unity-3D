"""Build the two-part MotionBridge download without projects or comparison media."""

import json
import subprocess
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

from generate_localization import generate

ROOT = Path(__file__).resolve().parents[1]
PACKAGE = Path("unity/Packages/com.feshx.motionbridge")
AE_FILES = (
    "FeshX_MotionBridge.jsx",
    "preflight_bundle.jsx",
    "export_static_layers_poc.jsx",
    "export_baked_frame.jsx",
    "export_sampled_motion.jsx",
    "README-Panel.md",
    "README-StaticLayers-POC.md",
)


def build():
    generate(check=True)
    version = json.loads((ROOT / PACKAGE / "package.json").read_text("utf-8"))["version"]
    output = ROOT / "dist" / f"MotionBridge-AE-Unity-3D-v{version}.zip"
    output.parent.mkdir(exist_ok=True)
    tracked = subprocess.check_output(
        ["git", "ls-files", "-z", "--", PACKAGE.as_posix()], cwd=ROOT
    ).decode("utf-8").split("\0")
    files = [Path(f"INSTALL{suffix}.md") for suffix in ("", ".zh-CN", ".ja", ".ko")]
    files += [Path("ae") / name for name in AE_FILES]
    files += [Path(name) for name in tracked if name]
    if PACKAGE / "package.json" not in files:
        raise ValueError("Unity package missing from Git index")
    with ZipFile(output, "w") as archive:
        for path in files:
            if path.suffix not in {".md", ".jsx", ".meta", ".cs", ".asmdef", ".json", ".shader"}:
                raise ValueError(f"Unexpected file in plugin: {path}")
            data = (ROOT / path).read_bytes().replace(b"\r\n", b"\n")
            archive.writestr(ZipInfo(path.as_posix()), data, compress_type=ZIP_DEFLATED)
    print(f"{output.name} ({len(files)} files, {output.stat().st_size:,} bytes)")


if __name__ == "__main__":
    build()
