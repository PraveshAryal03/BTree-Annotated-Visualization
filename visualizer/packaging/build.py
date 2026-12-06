"""Build the standalone app for the current OS and zip it.

Run from the visualizer/ folder after `pip install -e ".[build]"`:

    python packaging/build.py

The app lands in dist/ ("BTree Step Visualizer.app" on macOS, a folder with
"BTree Step Visualizer.exe" on Windows, a folder with an executable on Linux),
next to a zip named after the version and OS that is ready to attach to a
GitHub Release.
"""

import platform
import shutil
import subprocess
import sys
from pathlib import Path

import PyInstaller.__main__

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "src"))
from btree_stepper import __version__  # noqa: E402

APP_NAME = "BTree Step Visualizer"

# Qt modules the app never imports. Leaving them out keeps the download small.
UNUSED_QT = ["QtNetwork", "QtQml", "QtQuick", "QtSql", "QtPdf", "QtSvg",
             "QtOpenGL", "QtDBus", "QtTest", "QtConcurrent", "QtXml"]


def _os_label() -> str:
    names = {"Darwin": "macos", "Windows": "windows", "Linux": "linux"}
    machine = platform.machine().lower().replace("amd64", "x64").replace("x86_64", "x64")
    return f"{names.get(platform.system(), platform.system().lower())}-{machine}"


def build() -> Path:
    args = [
        str(ROOT / "packaging" / "launch.py"),
        "--name", APP_NAME,
        "--windowed",
        "--noconfirm",
        "--clean",
        "--paths", str(ROOT / "src"),
        "--distpath", str(ROOT / "dist"),
        "--workpath", str(ROOT / "build"),
        "--specpath", str(ROOT / "build"),
    ]
    if platform.system() == "Darwin":
        args += ["--osx-bundle-identifier", "edu.isu.btree-step-visualizer"]
    for module in UNUSED_QT:
        args += ["--exclude-module", f"PySide6.{module}"]
    PyInstaller.__main__.run(args)
    return _zip()


def _zip() -> Path:
    dist = ROOT / "dist"
    bundle = dist / (f"{APP_NAME}.app" if platform.system() == "Darwin" else APP_NAME)
    archive = dist / f"BTree-Step-Visualizer-{__version__}-{_os_label()}"
    if platform.system() == "Darwin":
        # ditto keeps the symlinks inside Qt's frameworks and the app's signature;
        # a plain zip would copy every symlink and break the bundle.
        made = f"{archive}.zip"
        subprocess.run(["ditto", "-c", "-k", "--keepParent", str(bundle), made], check=True)
    else:
        made = shutil.make_archive(str(archive), "zip", root_dir=dist, base_dir=bundle.name)
    print(f"Built {bundle}\nZipped {made}")
    return Path(made)


if __name__ == "__main__":
    build()
