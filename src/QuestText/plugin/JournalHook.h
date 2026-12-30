#pragma once

#include <map>
#include <string>
#include <tuple>

namespace quest_text
{
	/// Journal entries to show in place of those of the patch. The engine keeps no journal text in memory: it reads the
	/// entry again from the last plugin of the quest whenever the journal shows it, so only the function that does can
	/// be corrected.
	class JournalTexts
	{
	public:
		struct Entry
		{
			std::string from;
			std::string to;
		};

		void Add(RE::FormID a_quest, std::uint16_t a_stage, std::uint8_t a_entry, Entry a_texts);

		[[nodiscard]] bool Empty() const noexcept { return _entries.empty(); }

		[[nodiscard]] bool Covers(RE::FormID a_quest) const;

		/// Null when this entry is not to be replaced.
		[[nodiscard]] const Entry* Find(RE::FormID a_quest, std::uint16_t a_stage, std::uint8_t a_entry) const;

	private:
		std::map<std::tuple<RE::FormID, std::uint16_t, std::uint8_t>, Entry> _entries;
	};

	/// Trampoline bytes the hook may need, reserved when the plugin loads.
	inline constexpr std::size_t kJournalHookSize = 64;

	/// Shows @p a_texts in the journal from now on. Leaves the game untouched when the code of its function is not one
	/// the hook knows how to divert. To be called once.
	void InstallJournalHook(JournalTexts a_texts);
}
