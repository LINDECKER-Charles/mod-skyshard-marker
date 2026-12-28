# Skyshards Quest Text · 1.0.0 beta 1

An optional companion for **Skyshards Quest Markers 1.2.0 or 1.1.2**, Original or Tweaks and ESLed.
It uses the text already in your active `Skyshards.esp`. There is no language menu.
The base mod, your translation and the matching marker patch must already be installed.

In the main mod ZIP, open **fomod/QuestText** first. Its contents are the companion.
En el ZIP del mod, abre primero **fomod/QuestText**. Dans le ZIP du mod, ouvre d’abord **fomod/QuestText**.

## Español · Mod Organizer 2

1. Comprueba que tu traducción tenga prioridad sobre el archivo `Skyshards.esp` en el panel izquierdo.
   Activa también `SkyshardsQuestMarkers.esp` en el panel derecho.
2. Cierra MO2. Extrae la carpeta `plugins` del ZIP junto a `ModOrganizer.exe`.
   Debe quedar `ModOrganizer.exe` junto a `plugins\skyshards_text\__init__.py` en la misma instalación.
   Instala este complemento directamente en MO2. No lo instales como un mod de Skyrim.
3. Abre MO2 y lanza Skyrim o SKSE desde el perfil elegido. Comprueba en el diario el nombre de la misión,
   una pista y su marcador en el mapa. Si cambias de traducción, vuelve a iniciar el juego desde MO2.

El complemento copia los títulos, objetivos y entradas del diario de las nueve misiones.
Solo admite traducciones integradas en `Skyshards.esp` que conserven los identificadores de las misiones y sus índices.
No traduce el menú MCM ni las notificaciones. Si los archivos son incompatibles, se mantiene el parche instalado.
Para desinstalarlo, cierra MO2 y retira únicamente la carpeta `plugins\skyshards_text`.

## English · Mod Organizer 2

1. Make sure your translation supplies the winning `Skyshards.esp` on the left. Enable both ESPs on the right.
2. Close MO2. Copy the ZIP's `plugins` folder next to `ModOrganizer.exe`. The resulting path must be
   `<MO2>\plugins\skyshards_text\__init__.py`. This is an MO2 extension. Keep it out of Skyrim's Data folder.
3. Reopen MO2 with its Python plugin enabled. Launch Skyrim or SKSE through MO2. Check a hold quest title,
   a riddle and its map marker. Changing the translation takes effect on the next launch.

To uninstall, close MO2 and remove only `plugins\skyshards_text`. Your installed ESPs have not changed.
The optional cache under `<profile>\SkyshardsQuestMarkers\` is inert without the extension.

## Français · Mod Organizer 2

1. Vérifie que le profil utilise bien le `Skyshards.esp` traduit dans le panneau gauche. Active les deux ESP à droite.
2. Ferme MO2. Copie le dossier `plugins` du ZIP à côté de `ModOrganizer.exe`.
   Vérifie le chemin `<MO2>\plugins\skyshards_text\__init__.py`. L’extension s’installe dans MO2, hors du dossier Data.
3. Rouvre MO2 avec son module Python actif. Lance Skyrim ou SKSE depuis le profil. Vérifie dans le journal
   le titre d’une quête, une énigme et son marqueur sur la carte. Relance le jeu après un changement de traduction.

Pour revenir aux fichiers installés, ferme MO2 et retire uniquement le dossier `plugins\skyshards_text`.
Les textes du menu MCM et des notifications restent inchangés.

## Other mod managers · Manual generation

With Python 3.10 or newer, run the following from the extracted archive folder. Supply the actual paths
of the winning Skyshards file and your matching marker plugin.

```powershell
py -3 plugins/skyshards_text/quest_text.py "C:\path\Skyshards.esp" "C:\path\SkyshardsQuestMarkers.esp" "QuestText"
```

Install the generated folder as a local override with higher **file** priority than Quest Markers.
Keep the original mod enabled for its scripts. Regenerate from the original marker patch into a new folder
after changing translations or upgrading. The command refuses to overwrite a file. Remove the override to revert.

## Scope and troubleshooting

- The extension targets MO2 2.5.2. It maps a profile-local copy only for `SkyrimSE.exe`,
  `skse64_loader.exe` and `SkyrimSELauncher.exe`. Custom wrappers and editors see the installed patch.
- It matches the nine quests by FormID and EditorID and copies 9 titles, 126 objectives and 117 journal entries
  by index without transcoding. The 108 marker targets, aliases, scripts and technical quests stay intact.
- Only text embedded in a compatible `Skyshards.esp` is supported. Separate translation plugins, external
  STRINGS tables and runtime translators are outside this beta. A later quest override can still win.
  The MCM and notifications belong to the marker scripts and retain their original language.
- If the files already agree, no mapping is needed. If incompatible, MO2 keeps the installed patch.
  Search the MO2 log for **Skyshards Quest Markers - Quest Text**. Check the Original / ESLed choice,
  the winning file, the active profile and that the MO2 extension is enabled.
- Beta verification used the two original files, simulated translations and MO2's Python bindings.
  A live game session and individual community translations still need confirmation.

Source and license · [GitHub](https://github.com/LINDECKER-Charles/mod-skyshard-marker) · GPL-3.0-or-later.
