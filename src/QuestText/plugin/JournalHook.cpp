#include "JournalHook.h"

#include "PluginTexts.h"
#include "Prologue.h"

namespace quest_text
{
	namespace
	{
		constexpr std::size_t  kBranchSize = 5;
		constexpr std::uint8_t kBranchOpcode = 0xE9;

		using GetLogEntry_t = const char*(RE::TESQuestStageItem*, const RE::TESQuest*);

		// Written once, before the hook is in place, then only read: the returned pointers stay valid.
		JournalTexts   g_texts;
		GetLogEntry_t* g_getLogEntry = nullptr;

		const char* GetLogEntry(RE::TESQuestStageItem* a_item, const RE::TESQuest* a_quest)
		{
			const auto shown = g_getLogEntry(a_item, a_quest);
			if (!shown || !a_item || !a_quest || !a_item->owningStage || !g_texts.Covers(a_quest->GetFormID())) {
				return shown;
			}

			const auto stage = a_item->owningStage->data.index;
			const auto entry = g_texts.Find(a_quest->GetFormID(), stage, a_item->index);
			const auto replaced = entry && SameText(entry->from, shown);

			// The first entry of each kind tells whether the hook does its work, without a line for each display.
			static std::once_flag logReplaced, logKept;
			std::call_once(replaced ? logReplaced : logKept, [&] {
				SKSE::log::info("Journal: {} stage {} entry {} {}", a_quest->GetFormEditorID(), stage, a_item->index,
					replaced ? "replaced"sv : entry ? "kept, changed by another mod"sv : "kept, without difference"sv);
			});
			return replaced ? entry->to.c_str() : shown;
		}

		/// Code that runs the first @p a_length bytes of the function, then the rest of it in place.
		GetLogEntry_t* MakeOriginal(std::uintptr_t a_function, std::size_t a_length)
		{
			constexpr std::array<std::uint8_t, 6> jump{ 0xFF, 0x25, 0, 0, 0, 0 };  // jmp [rip]: to the address that follows

			const auto code = static_cast<std::uint8_t*>(SKSE::GetTrampoline().allocate(a_length + jump.size() + sizeof(std::uintptr_t)));
			const auto rest = a_function + a_length;
			std::memcpy(code, reinterpret_cast<const void*>(a_function), a_length);
			std::memcpy(code + a_length, jump.data(), jump.size());
			std::memcpy(code + a_length + jump.size(), &rest, sizeof(rest));
			return reinterpret_cast<GetLogEntry_t*>(code);
		}
	}

	void JournalTexts::Add(RE::FormID a_quest, std::uint16_t a_stage, std::uint8_t a_entry, Entry a_texts)
	{
		_entries.insert_or_assign({ a_quest, a_stage, a_entry }, std::move(a_texts));
	}

	bool JournalTexts::Covers(RE::FormID a_quest) const
	{
		const auto it = _entries.lower_bound({ a_quest, std::uint16_t{ 0 }, std::uint8_t{ 0 } });
		return it != _entries.end() && std::get<0>(it->first) == a_quest;
	}

	const JournalTexts::Entry* JournalTexts::Find(RE::FormID a_quest, std::uint16_t a_stage, std::uint8_t a_entry) const
	{
		const auto it = _entries.find({ a_quest, a_stage, a_entry });
		return it != _entries.end() ? &it->second : nullptr;
	}

	void InstallJournalHook(JournalTexts a_texts)
	{
		const auto function = RELOCATION_ID(24778, 25259).address();
		const auto code = reinterpret_cast<const std::uint8_t*>(function);
		auto&      trampoline = SKSE::GetTrampoline();

		const auto diverted = *code == kBranchOpcode;  // by another plugin: run its hook after this one
		const auto moved = diverted ? 0 : MovablePrologue({ code, 16 }, kBranchSize);
		if (!diverted && moved == 0) {
			SKSE::log::warn("Journal: unknown game code, its entries stay in the language of the patch");
			return;
		}

		g_texts = std::move(a_texts);
		if (diverted) {
			std::int32_t offset;
			std::memcpy(&offset, code + 1, sizeof(offset));
			g_getLogEntry = reinterpret_cast<GetLogEntry_t*>(function + kBranchSize + offset);
		} else {
			g_getLogEntry = MakeOriginal(function, moved);
		}

		trampoline.write_branch<kBranchSize>(function, &GetLogEntry);
		SKSE::log::info("Journal: hook installed, {}", diverted ? "in front of the one of another plugin"s : std::format("{} bytes moved", moved));
	}
}
