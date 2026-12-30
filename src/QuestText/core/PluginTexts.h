#pragma once

#include <compare>
#include <cstddef>
#include <cstdint>
#include <map>
#include <span>
#include <stdexcept>
#include <string>
#include <string_view>
#include <vector>

namespace quest_text
{
	/// Identity of a quest across plugins: the plugin that created it (lower case) and its FormID there, without the
	/// load order byte.
	struct QuestId
	{
		std::string   plugin;
		std::uint32_t localId{};

		auto operator<=>(const QuestId&) const = default;
	};

	/// Place of a text in its quest record.
	struct TextKey
	{
		enum class Kind : std::uint8_t
		{
			Name,       // FULL
			Journal,    // CNAM: index is the stage, entry the rank of the log entry in the stage
			Objective,  // NNAM: index is the objective
		};

		Kind          kind{};
		std::uint16_t index{};
		std::uint8_t  entry{};

		auto operator<=>(const TextKey&) const = default;
	};

	struct QuestTexts
	{
		std::string                    editorId;
		std::map<TextKey, std::string> texts;  // raw bytes, as the engine would hand them to the interface
	};

	using PluginTexts = std::map<QuestId, QuestTexts>;

	/// A plugin that cannot be read, or whose texts are not in the file.
	class PluginError : public std::runtime_error
	{
	public:
		using std::runtime_error::runtime_error;
	};

	/// Texts embedded in the quests of a Skyrim plugin, overrides included. Deleted quests are left out, and so is a
	/// text whose place is not unique in its quest: nothing tells its two versions apart.
	/// @param a_file      Content of the plugin.
	/// @param a_fileName  Its name, owner of the quests it creates.
	/// @throws PluginError  Malformed plugin, or localized one (texts in external .STRINGS files).
	[[nodiscard]] PluginTexts ReadPluginTexts(std::span<const std::byte> a_file, std::string_view a_fileName);

	struct Replacement
	{
		TextKey     key;
		std::string from;
		std::string to;
	};

	/// Texts of @p a_patch to replace by those of @p a_source: present in both, different, and not blank in the source.
	[[nodiscard]] std::vector<Replacement> Compare(const QuestTexts& a_patch, const QuestTexts& a_source);

	/// Whether two texts are the same for the engine, whose string pool ignores the case of ASCII letters.
	[[nodiscard]] bool SameText(std::string_view a_left, std::string_view a_right) noexcept;

	/// ASCII lower case, as plugin names are compared.
	[[nodiscard]] std::string Lower(std::string_view a_text);
}
