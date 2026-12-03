"""Package the built plug-in and the separately downloadable Rhino fixtures."""

from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "artifacts"
PLUGIN_BIN = ROOT / "src/Schrodinger/bin/Release/net7.0"
PACKAGE = ROOT / "package"
TESTS = ROOT / "tests"
SAMPLES = OUTPUT / "samples"
ASSEMBLY = "Schrodinger"
VERSION = "0.1.0-preview.1"


def archive(destination, members):
    with ZipFile(destination, "w", compression=ZIP_DEFLATED) as result:
        for member, path in members.items():
            entry = ZipInfo(member, (2020, 1, 1, 0, 0, 0))
            entry.compress_type = ZIP_DEFLATED
            entry.external_attr = 0o100644 << 16
            result.writestr(entry, path.read_bytes())
    with ZipFile(destination) as result:
        if result.testzip() or result.namelist() != list(members):
            raise RuntimeError("Archive verification failed: " + destination.name)
    print("Built " + destination.name)


def main():
    archive(OUTPUT / f"schrodinger-{VERSION}-rh8-win.yak", {
        "manifest.yml": PACKAGE / "manifest.yml",
        f"{ASSEMBLY}.rhp": PLUGIN_BIN / f"{ASSEMBLY}.rhp",
        f"{ASSEMBLY}.rui": PACKAGE / f"{ASSEMBLY}.rui",
        f"{ASSEMBLY}.deps.json": PLUGIN_BIN / f"{ASSEMBLY}.deps.json",
        f"{ASSEMBLY}.runtimeconfig.json": PLUGIN_BIN / f"{ASSEMBLY}.runtimeconfig.json",
    })
    models = ("LocalAssemblyClearance-demo.3dm", "RailTweenCurves-demo.3dm", "QuickCPlane-demo.3dm")
    archive(OUTPUT / f"Schrodinger-{VERSION}-Windows-Acceptance.zip", {
        **{model: SAMPLES / model for model in models},
        "VerifyClearance.py": TESTS / "LocalAssemblyClearance/Windows/VerifyClearance.py",
        "VerifyQuickCPlane.py": TESTS / "QuickCPlane/VerifyQuickCPlane.py",
        "ACCEPTANCE.md": ROOT / "docs/Windows-Acceptance.md",
    })


if __name__ == "__main__":
    main()
