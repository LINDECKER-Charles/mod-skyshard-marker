#pragma once

namespace quest_text
{
	/// Gives the hold quests overridden by the patch the texts they would have without it: those of the last plugin
	/// that defines the quest before the patch, a translated Skyshards.esp for instance. To be called on the main
	/// thread once the game has loaded its plugins.
	void RestoreQuestTexts();
}
