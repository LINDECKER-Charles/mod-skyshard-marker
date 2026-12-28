"""Skyshards Quest Markers companion for Mod Organizer 2."""
from pathlib import Path
import os
import tempfile

from .quest_text import BASE, MARKERS, read_plugin, synchronize


def cache_copy(profile, content):
    folder = Path(profile) / "SkyshardsQuestMarkers"
    folder.mkdir(exist_ok=True)
    target = folder / MARKERS
    if target.is_file() and target.stat().st_size == len(content) and target.read_bytes() == content:
        return target
    stream = tempfile.NamedTemporaryFile(dir=folder, delete=False)
    temp = Path(stream.name)
    try:
        with stream:
            stream.write(content)
        os.replace(temp, target)
    finally:
        temp.unlink(missing_ok=True)
    return target


def createPlugin():
    import mobase
    from PyQt6.QtCore import qInfo, qWarning

    class SkyshardsText(mobase.IPluginFileMapper):
        def __init__(self):
            super().__init__()
            self._game_launch = False

        def init(self, organizer):
            self._mo = organizer
            return organizer.onAboutToRun(self._before_launch)

        def name(self):
            return "Skyshards Quest Markers - Quest Text"

        def author(self):
            return "HexAnti"

        def description(self):
            return "Use the quest text embedded in the current profile's Skyshards.esp."

        def version(self):
            return mobase.VersionInfo(1, 0, 0, release_type=mobase.ReleaseType.BETA)

        def requirements(self):
            return [mobase.PluginRequirementFactory.gameDependency("Skyrim Special Edition")]

        def settings(self):
            return []

        def _before_launch(self, executable):
            self._game_launch = Path(executable).name.lower() in {
                "skyrimse.exe", "skse64_loader.exe", "skyrimselauncher.exe"
            }
            return True

        def mappings(self):
            if not self._game_launch:
                return []
            try:
                mo = self._mo
                plugins = mo.pluginList()
                if any(plugins.state(name) != mobase.PluginState.ACTIVE for name in (BASE, MARKERS)):
                    return []
                base = read_plugin(mo.resolvePath(BASE))
                patch = read_plugin(mo.resolvePath(MARKERS))
                updated = synchronize(base, patch)
                if updated == patch:
                    return []
                data = Path(mo.managedGame().dataDirectory().absolutePath())
                cached = cache_copy(mo.profilePath(), updated)
                mapping = mobase.Mapping(str(cached), str(data / MARKERS), False, False)
                qInfo(f"{self.name()}: using 252 strings from {BASE} for this launch.")
                return [mapping]
            except Exception as error:
                # A bad plugin or a read-only profile must never block the game.
                qWarning(f"{self.name()}: using the installed patch unchanged ({error}).")
                return []

    return SkyshardsText()
