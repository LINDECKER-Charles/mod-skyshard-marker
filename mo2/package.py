"""Build a standalone MO2 add-on. Never mix MO2 plugins with Skyrim's Data folder."""
from pathlib import Path
from zipfile import ZipFile, ZipInfo

HERE = Path(__file__).resolve().parent
ARCHIVE = HERE.parent / "work/quest-text/Skyshards-Quest-Text-1.0.0-beta.1.zip"


def build():
    files = {
        "plugins/skyshards_text/__init__.py": HERE / "skyshards_text/__init__.py",
        "plugins/skyshards_text/quest_text.py": HERE / "skyshards_text/quest_text.py",
        "Skyshards-Quest-Text.md": HERE / "README.md",
        "Skyshards-Quest-Text-LICENSE.txt": HERE.parent / "LICENSE",
    }
    ARCHIVE.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(ARCHIVE, "w") as archive:
        for name, path in files.items():
            entry = ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            archive.writestr(entry, path.read_text(encoding="utf-8").encode("utf-8"))
    with ZipFile(ARCHIVE) as archive:
        if archive.testzip() or archive.namelist() != list(files):
            raise ValueError("Invalid companion archive")
    print(ARCHIVE)


if __name__ == "__main__":
    build()
