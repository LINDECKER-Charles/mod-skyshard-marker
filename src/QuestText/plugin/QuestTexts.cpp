#include "QuestTexts.h"

#include "JournalHook.h"
#include "PluginTexts.h"

#include <fstream>

namespace quest_text
{
	namespace
	{
		constexpr auto kPatch = "SkyshardsQuestMarkers.esp"sv;

		std::vector<std::byte> ReadFile(const std::filesystem::path& a_path)
		{
			std::ifstream stream(a_path, std::ios::binary | std::ios::ate);
			if (!stream) {
				throw PluginError("cannot open the file");
			}

			std::vector<std::byte> content(static_cast<std::size_t>(stream.tellg()));
			stream.seekg(0);
			if (!stream.read(reinterpret_cast<char*>(content.data()), static_cast<std::streamsize>(content.size()))) {
				throw PluginError("cannot read the file");
			}
			return content;
		}

		/// Texts of the plugins of the load order, each read once. Null for one that cannot be used, reported once.
		class PluginCache
		{
		public:
			const PluginTexts* Get(std::string_view a_plugin)
			{
				const auto [it, added] = _plugins.try_emplace(Lower(a_plugin));
				if (added) {
					try {
						it->second = ReadPluginTexts(ReadFile(std::filesystem::path("Data"sv) / a_plugin), a_plugin);
					} catch (const std::exception& e) {
						SKSE::log::warn("{} not used: {}", a_plugin, e.what());
					}
				}
				return it->second ? &*it->second : nullptr;
			}

		private:
			std::map<std::string, std::optional<PluginTexts>> _plugins;
		};

		/// Plugin that would provide the quest without the patch; null when the patch is not the one that provides it.
		const RE::TESFile* SourceOf(const RE::TESQuest& a_quest)
		{
			const auto files = a_quest.sourceFiles.array;
			if (!files || files->size() < 2 || !SameText(files->back()->GetFilename(), kPatch)) {
				return nullptr;
			}
			return (*files)[files->size() - 2];
		}

		bool Replace(RE::BSFixedString& a_text, const Replacement& a_replacement)
		{
			if (!SameText(a_text.c_str(), a_replacement.from)) {
				return false;
			}
			a_text = a_replacement.to;
			return true;
		}

		bool Apply(RE::TESQuest& a_quest, const Replacement& a_replacement, JournalTexts& a_journal)
		{
			const auto& [key, from, to] = a_replacement;
			switch (key.kind) {
			case TextKey::Kind::Name:
				return Replace(a_quest.fullName, a_replacement);
			case TextKey::Kind::Objective:
				for (const auto objective : a_quest.objectives) {
					if (objective && objective->index == key.index) {
						return Replace(objective->displayText, a_replacement);
					}
				}
				return false;
			case TextKey::Kind::Journal:
				a_journal.Add(a_quest.GetFormID(), key.index, key.entry, { from, to });
				return true;
			}
			return false;
		}

		void Restore(const QuestId& a_id, const QuestTexts& a_patch, PluginCache& a_plugins, JournalTexts& a_journal)
		{
			const auto quest = RE::TESDataHandler::GetSingleton()->LookupForm<RE::TESQuest>(a_id.localId, a_id.plugin);
			if (!quest || quest->GetFormEditorID() != a_patch.editorId) {
				SKSE::log::warn("{}: not found, this file is built for another {}", a_patch.editorId, a_id.plugin);
				return;
			}

			const auto source = SourceOf(*quest);
			if (!source) {
				SKSE::log::info("{}: left as is, provided by {}", a_patch.editorId, quest->GetFile() ? quest->GetFile()->GetFilename() : "no plugin"sv);
				return;
			}

			const auto plugin = a_plugins.Get(source->GetFilename());
			if (!plugin) {
				return;
			}

			const auto texts = plugin->find(a_id);
			if (texts == plugin->end() || texts->second.editorId != a_patch.editorId) {
				SKSE::log::warn("{}: not found in {}", a_patch.editorId, source->GetFilename());
				return;
			}

			const auto replacements = Compare(a_patch, texts->second);
			const auto applied = std::ranges::count_if(replacements, [&](const auto& a_replacement) { return Apply(*quest, a_replacement, a_journal); });
			SKSE::log::info("{}: {} of {} texts taken from {}, {} without difference{}", a_patch.editorId, applied, a_patch.texts.size(), source->GetFilename(),
				a_patch.texts.size() - replacements.size(), static_cast<std::size_t>(applied) == replacements.size() ? ""sv : ", the others changed by another mod"sv);
		}
	}

	void RestoreQuestTexts()
	{
		PluginCache  plugins;
		JournalTexts journal;
		const auto   patch = plugins.Get(kPatch);
		if (!patch) {
			return;
		}

		for (const auto& [id, texts] : *patch) {
			if (id.plugin != Lower(kPatch)) {
				Restore(id, texts, plugins, journal);
			}
		}

		if (journal.Empty()) {
			SKSE::log::info("Journal: nothing to replace, no hook");
		} else {
			InstallJournalHook(std::move(journal));
		}
	}
}
