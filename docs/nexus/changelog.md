# Changelog

## 1.3.0

- The hold quests keep the titles, riddles and journal entries of your Skyshards, in its language. Nothing to set up: a small SKSE plugin reads them each time the game starts. It needs SKSE and Address Library for SKSE Plugins.
- Without SKSE or Address Library, the markers work as before and the quest texts are in English. With an English Skyshards, nothing changes.
- Not covered: translations whose strings are in separate .STRINGS files. The MCM page and the notifications stay in English.
- Removed: the optional Quest Text beta for MO2 (1.2.0), replaced by the SKSE plugin. If you installed it, close MO2 and delete the folder plugins/skyshards_text next to ModOrganizer.exe.

## 1.2.0

- Optional Quest Text beta for MO2. Keep the titles, objectives and journal entries embedded in your active Skyshards.esp across all nine hold quests. The marker patch still works on its own in English.
- To enable it, close MO2 and copy the plugins folder from fomod/QuestText in the ZIP next to ModOrganizer.exe. Launch Skyrim or SKSE through MO2. The companion follows translation changes on the next launch.
- Both builds include a guide in Spanish, English and French and a manual Python command for other managers. Separate translation plugins, external string tables, MCM text and notifications are outside this beta.

## 1.1.2

- The installer names HexAnti as the author of the mod. In the game, only the version shown on the MCM page changes.

## 1.1.1

- Fixed: the MCM page could stay blank for tens of seconds; it now opens at once ("Checking..." during the first seconds after a load).
- "Show quest markers" now applies when you close the menu; turning the markers back on shows the "restored" notification.

## 1.1.0

- New MCM option "Show quest markers" (on by default): turn the markers off and on at any time; the choice is saved with your game. Off, hold quests that start later lose their markers within about 2 seconds; on, the remaining markers come back without reloading.
- While the markers are off, "Refresh quest markers" is greyed out and loading a save restores no marker.
- Without SkyUI: unchanged, the markers are always on.
- FOMOD installer for MO2 and Vortex: mod banner and a locked "Thanks" option; the installed files are unchanged.

## 1.0.0

- First release.
- Quest marker (map and compass) on each of the 108 Skyshards riddle objectives, for the 9 hold quests of Skyshards' Full quest system.
- Two builds: Original Skyshards 1.6.0, and Skyshards - Tweaks and ESLed.
- Works on existing saves: missing markers of running hold quests are restored about 5 seconds after load.
- Optional SkyUI MCM page: manual refresh, quest system, build, per-hold status.
- Warning and markers off when the installed file does not match the Skyshards plugin in the load order.
- ESL-flagged plugin, header 1.70 (Skyrim SE 1.5.97 and 1.6.x / AE).
