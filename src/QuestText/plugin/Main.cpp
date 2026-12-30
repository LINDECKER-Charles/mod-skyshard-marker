#include "JournalHook.h"
#include "QuestTexts.h"

namespace
{
	/// CommonLib ends the game when the Address Library of the running version is missing. The markers need neither SKSE
	/// nor that library, so the plugin does without it: only the texts of the patch stay in English.
	bool HasAddressLibrary()
	{
		const auto version = REL::Module::get().version().string();
		const auto name = std::format("{}-{}.bin", REL::Module::IsAE() ? "versionlib" : "version", version);

		std::error_code error;
		if (std::filesystem::exists(std::filesystem::path("Data/SKSE/Plugins"sv) / name, error)) {
			return true;
		}
		SKSE::log::warn("Address Library not found ({}): the quests keep the texts of the patch", name);
		return false;
	}

	void OnMessage(SKSE::MessagingInterface::Message* a_message)
	{
		if (a_message->type == SKSE::MessagingInterface::kDataLoaded) {
			quest_text::RestoreQuestTexts();
		}
	}
}

SKSEPluginLoad(const SKSE::LoadInterface* a_skse)
{
	SKSE::Init(a_skse, { .trampoline = true, .trampolineSize = quest_text::kJournalHookSize });
	SKSE::log::info("Skyrim {}, " SOURCES_DIGEST, a_skse->RuntimeVersion());

	if (REL::Module::IsVR()) {
		SKSE::log::warn("Skyrim VR is not supported: the quests keep the texts of the patch");
	} else if (HasAddressLibrary()) {
		SKSE::GetMessagingInterface()->RegisterListener(OnMessage);
	}
	return true;
}
