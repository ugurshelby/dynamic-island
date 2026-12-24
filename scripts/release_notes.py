"""Print the changelog section of a release, after checking that every version number agrees."""
import plistlib
import re
import sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
sys.stdout.reconfigure(encoding="utf-8")
version = sys.argv[1].removeprefix("v")

project = re.search(r"<Version>(.+?)</Version>", (root / "windows/Isoletta.csproj").read_text(encoding="utf-8"))[1]
with open(root / "macos/Info.plist", "rb") as file:
    bundle = plistlib.load(file)["CFBundleShortVersionString"]
for name, found in {"windows/Isoletta.csproj": project, "macos/Info.plist": bundle}.items():
    if found != version:
        sys.exit(f"{name} has version {found}, the tag says {version}")

changelog = (root / "CHANGELOG.md").read_text(encoding="utf-8")
section = re.search(rf"^## {re.escape(version)}\n(.*?)(?=^## |\Z)", changelog, re.M | re.S)
if not section:
    sys.exit(f"CHANGELOG.md has no section for {version}")
print(section[1].strip())
