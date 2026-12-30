#include "PluginTexts.h"

#include <filesystem>
#include <fstream>
#include <iterator>
#include <optional>

#include <catch2/catch_test_macros.hpp>
#include <zlib.h>

using namespace quest_text;
using Kind = TextKey::Kind;

namespace
{
	template <class T>
	std::string Raw(T a_value)
	{
		return { reinterpret_cast<const char*>(&a_value), sizeof(a_value) };
	}

	std::string Field(std::string_view a_type, std::string_view a_data)
	{
		return std::string(a_type) + Raw(static_cast<std::uint16_t>(a_data.size())) + std::string(a_data);
	}

	std::string TextField(std::string_view a_type, std::string_view a_text) { return Field(a_type, std::string(a_text) + '\0'); }

	std::string Record(std::string_view a_type, std::uint32_t a_flags, std::uint32_t a_formId, std::string_view a_data)
	{
		return std::string(a_type) + Raw(static_cast<std::uint32_t>(a_data.size())) + Raw(a_flags) + Raw(a_formId) + std::string(8, '\0') + std::string(a_data);
	}

	std::string Group(std::string_view a_label, std::string_view a_records)
	{
		return "GRUP" + Raw(static_cast<std::uint32_t>(a_records.size() + 24)) + std::string(a_label) + std::string(12, '\0') + std::string(a_records);
	}

	std::string Plugin(std::string_view a_quests, std::uint32_t a_flags = 0)
	{
		return Record("TES4", a_flags, 0, TextField("MAST", "Skyrim.esm") + Field("DATA", std::string(8, '\0'))) + Group("GLOB", Record("GLOB", 0, 0x01000001, "")) + Group("QUST", a_quests);
	}

	std::string Stage(std::uint16_t a_index) { return Field("INDX", Raw(a_index) + std::string(2, '\0')); }

	std::string LogEntry(std::string_view a_text) { return Field("QSDT", std::string(1, '\0')) + TextField("CNAM", a_text); }

	std::string Objective(std::uint16_t a_index, std::string_view a_text)
	{
		return Field("QOBJ", Raw(a_index)) + Field("FNAM", std::string(4, '\0')) + TextField("NNAM", a_text);
	}

	std::string Quest() { return TextField("EDID", "Hold") + TextField("FULL", "Eclats") + Stage(10) + LogEntry("Un") + LogEntry("Deux") + Stage(20) + LogEntry("Trois") + Objective(10, "Sous le pont"); }

	PluginTexts Read(std::string_view a_plugin, std::string_view a_name = "Skyshards.esp") { return ReadPluginTexts(std::as_bytes(std::span(a_plugin)), a_name); }

	std::string Compressed(std::string_view a_data)
	{
		auto        size = ::compressBound(static_cast<uLong>(a_data.size()));
		std::string packed(size, '\0');
		REQUIRE(::compress(reinterpret_cast<Bytef*>(packed.data()), &size, reinterpret_cast<const Bytef*>(a_data.data()), static_cast<uLong>(a_data.size())) == Z_OK);
		return Raw(static_cast<std::uint32_t>(a_data.size())) + packed.substr(0, size);
	}

	std::string Content(const std::filesystem::path& a_path)
	{
		std::ifstream stream(a_path, std::ios::binary);
		return { std::istreambuf_iterator<char>(stream), {} };
	}
}

TEST_CASE("The texts of a quest are read with their place")
{
	const auto  plugin = Read(Plugin(Record("QUST", 0, 0x01024F0C, Quest())));
	const auto& quest = plugin.at({ "skyshards.esp", 0x024F0C });

	CHECK(plugin.size() == 1);
	CHECK(quest.editorId == "Hold");
	CHECK(quest.texts == std::map<TextKey, std::string>{
							 { { Kind::Name }, "Eclats" },
							 { { Kind::Journal, 10, 0 }, "Un" },
							 { { Kind::Journal, 10, 1 }, "Deux" },
							 { { Kind::Journal, 20, 0 }, "Trois" },
							 { { Kind::Objective, 10 }, "Sous le pont" },
						 });
}

TEST_CASE("An overridden quest belongs to the plugin that created it")
{
	const auto plugin = Read(Plugin(Record("QUST", 0, 0x00000D62, Quest()) + Record("QUST", 0, 0x01000800, Quest())), "Patch.esp");
	CHECK(plugin.contains({ "skyrim.esm", 0xD62 }));
	CHECK(plugin.contains({ "patch.esp", 0x800 }));
}

TEST_CASE("A compressed quest reads like any other")
{
	CHECK(Read(Plugin(Record("QUST", 0x40000, 0x01000800, Compressed(Quest())))).at({ "skyshards.esp", 0x800 }).texts ==
		  Read(Plugin(Record("QUST", 0, 0x01000800, Quest()))).at({ "skyshards.esp", 0x800 }).texts);
}

TEST_CASE("Bytes are kept whatever the encoding")
{
	const std::string utf8 = "\xC3\x89" "clats c\xC3\xA9lestes", ansi = "\xBF" "D\xF3nde?", cyrillic = "\xD0\x9E\xD1\x81\xD0\xBA\xD0\xBE\xD0\xBB\xD0\xBA\xD0\xB8";
	for (const auto& text : { utf8, ansi, cyrillic }) {
		const auto plugin = Read(Plugin(Record("QUST", 0, 0x01000800, TextField("EDID", "Hold") + TextField("FULL", text))));
		CHECK(plugin.at({ "skyshards.esp", 0x800 }).texts.at({ Kind::Name }) == text);
	}
}

TEST_CASE("A field over 64 KiB announces its size in the previous one")
{
	const std::string large(70'000, 'x');
	const auto        field = Field("XXXX", Raw(static_cast<std::uint32_t>(large.size() + 1))) + "FULL" + std::string(2, '\0') + large + '\0';
	CHECK(Read(Plugin(Record("QUST", 0, 0x01000800, field))).at({ "skyshards.esp", 0x800 }).texts.at({ Kind::Name }) == large);
}

TEST_CASE("A text whose place is not unique is left out")
{
	const auto plugin = Read(Plugin(Record("QUST", 0, 0x01000800, Quest() + Objective(10, "Sur le pont") + Objective(20, "Au sommet"))));
	const auto& texts = plugin.at({ "skyshards.esp", 0x800 }).texts;
	CHECK_FALSE(texts.contains({ Kind::Objective, 10 }));
	CHECK(texts.contains({ Kind::Objective, 20 }));
}

TEST_CASE("Deleted quests are left out")
{
	CHECK(Read(Plugin(Record("QUST", 0x20, 0x01000800, ""))).empty());
}

TEST_CASE("Unusable plugins are refused")
{
	const auto plugin = Plugin(Record("QUST", 0, 0x01000800, Quest()));
	CHECK_THROWS_AS(Read(""), PluginError);
	CHECK_THROWS_AS(Read("MZ" + plugin), PluginError);
	CHECK_THROWS_AS(Read(Plugin(Record("QUST", 0, 0x01000800, Quest()), 0x80)), PluginError);
	CHECK_THROWS_AS(Read(Plugin(Record("QUST", 0x40000, 0x01000800, Quest()))), PluginError);
	CHECK_THROWS_AS(Read(Plugin(Record("QUST", 0, 0x01000800, "FULL"))), PluginError);

}

TEST_CASE("A plugin cut anywhere is refused, or read as one without quests")
{
	const auto  plugin = Plugin(Record("QUST", 0, 0x01000800, Quest()));
	std::size_t refused = 0;
	for (std::size_t size = 0; size < plugin.size(); ++size) {
		const std::vector<char> cut(plugin.begin(), plugin.begin() + static_cast<std::ptrdiff_t>(size));
		std::optional<PluginTexts> texts;
		try {
			texts = ReadPluginTexts(std::as_bytes(std::span(cut)), "Skyshards.esp");
		} catch (const PluginError&) {
			++refused;
		}
		CHECK(texts.value_or(PluginTexts{}).empty());
	}
	CHECK(refused == plugin.size() - 2);  // all but the two cuts at the end of a group: after the header, after GLOB
}

TEST_CASE("Only texts present in both, different and not blank are replaced")
{
	const QuestTexts patch{ "Hold", { { { Kind::Name }, "Skyshards" }, { { Kind::Journal, 10 }, "First" }, { { Kind::Objective, 10 }, "Under" }, { { Kind::Objective, 20 }, "Atop" } } };
	const QuestTexts source{ "Hold", { { { Kind::Name }, "Skyshards" }, { { Kind::Journal, 10 }, "" }, { { Kind::Objective, 10 }, "Sous" }, { { Kind::Objective, 30 }, "Devant" } } };

	const auto replacements = Compare(patch, source);
	REQUIRE(replacements.size() == 1);
	CHECK(replacements[0].key == TextKey{ Kind::Objective, 10 });
	CHECK(replacements[0].from == "Under");
	CHECK(replacements[0].to == "Sous");
}

TEST_CASE("Texts compare like in the string pool of the engine")
{
	CHECK(SameText("Skyshards in Skyrim: Whiterun", "SKYSHARDS IN SKYRIM: WHITERUN"));
	CHECK_FALSE(SameText("Whiterun", "Whiterun "));
	CHECK_FALSE(SameText("\xC3\xA9", "\xC3\x89"));  // é, É
}

TEST_CASE("The published patches override 9 quests and 252 texts")
{
	for (const auto variant : { "esl", "original" }) {
		INFO(variant);
		const auto path = std::filesystem::path(REPOSITORY_ROOT) / "dist" / variant / "SkyshardsQuestMarkers.esp";
		const auto plugin = Read(Content(path), "SkyshardsQuestMarkers.esp");

		int quests = 0;
		int texts = 0;
		for (const auto& [id, quest] : plugin) {
			if (id.plugin == "skyshards.esp") {
				++quests;
				texts += static_cast<int>(quest.texts.size());
				CHECK(quest.editorId.starts_with("DMN_SkyshardsSkyrim"));
			}
		}
		CHECK(quests == 9);
		CHECK(texts == 252);
	}
}
