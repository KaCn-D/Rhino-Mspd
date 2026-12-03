#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

mspd_dotnet="${MSPD_DOTNET:-dotnet}"
mspd_python="${MSPD_PYTHON:-python3}"
mkdir -p artifacts/samples

for framework in net48 net7.0; do
    "$mspd_dotnet" build src/Schrodinger/Schrodinger.csproj -c Release -f "$framework" -warnaserror
done
"$mspd_dotnet" run --project tests/LocalAssemblyClearance/Arithmetic/Arithmetic.csproj -c Release
"$mspd_dotnet" run --project tests/RailTweenCurves/Geometry.csproj -c Release -- artifacts/samples/RailTweenCurves-demo.3dm
"$mspd_dotnet" run --project tests/QuickCPlane/Portable.csproj -c Release -- artifacts/samples/QuickCPlane-demo.3dm
"$mspd_python" tests/LocalAssemblyClearance/Windows/MakeFixture.py artifacts/samples/LocalAssemblyClearance-demo.3dm
"$mspd_python" scripts/package-preview.py
"$mspd_dotnet" run --project tests/PackageChecks/PackageChecks.csproj -c Release -- artifacts/schrodinger-0.1.0-preview.2-rh8_16-win.yak
