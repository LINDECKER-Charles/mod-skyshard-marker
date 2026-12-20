# Outreach drafts (not sent)

## To Deadmano

**Subject:** Permission request: quest marker patch for Skyshards

Hi Deadmano,

I made a small patch for Skyshards 1.6.0 that adds a quest marker (map and compass) to each riddle objective of the Full quest system, so tracking a hold's quest shows where its remaining Skyshards are. Riddles and your logic are untouched.

What it contains:
- Overrides of the 9 hold quests (DMN_SkyshardsSkyrim<Hold>), which carry your riddle texts: for each Skyshard, an optional forced reference alias and a target on its objective.
- Two new quests with my own scripts: a sync that fills the markers of quests already running after a load, and an optional SkyUI MCM page.
- None of your assets, meshes or scripts in the mod files.

It is open source (GPL-3.0-or-later), generated and verified by a C# / Mutagen tool: https://github.com/LINDECKER-Charles/mod-skyshard-marker

I would like to publish it on Nexus, crediting and linking Skyshards prominently, with Donation Points disabled. Would you allow it? If you prefer, you are welcome to integrate it into Skyshards yourself, as an option or as part of the mod, and I would be glad to help or to withdraw mine.

For the page itself, I built the main image and the banner from the cover art of your Skyshards page (your "Skyshards" lettering and the crystal), adding the patch title and a quest marker, so it is clear at a glance which mod it belongs to. May I use your cover art for the Nexus image and banner of the patch? If you would rather not, I will replace them with my own artwork.

Thanks for the mod, and for your time.

LINDECKER Charles ({{AUTHOR_NEXUS_NAME}})

## To WhereDeadAngelsLie

**Subject:** Permission request: quest marker patch for Skyshards - Tweaks and ESLed

Hi,

I made a small patch for Skyshards that adds a quest marker (map and compass) to each riddle objective of the Full quest system. One of its two builds targets your ESL Patch of Skyshards - Tweaks and ESLed, since the compacted plugin has different FormIDs.

What it contains:
- Overrides of the 9 hold quests, with an optional forced reference alias and an objective target per Skyshard. Riddle texts are untouched.
- Two new quests with my own scripts: a sync after load, and an optional SkyUI MCM page.
- No assets, meshes or scripts from your mod; it only has your plugin as a master, and warns the player if the wrong build is installed.

It is open source (GPL-3.0-or-later): https://github.com/LINDECKER-Charles/mod-skyshard-marker

I would like to publish it on Nexus with a prominent credit and link to your mod, Donation Points disabled. Do you agree? I can also adjust the wording, requirements or file names if you would like.

Thanks for your work on the ESL patch.

LINDECKER Charles ({{AUTHOR_NEXUS_NAME}})
