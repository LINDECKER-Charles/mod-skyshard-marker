#include "PluginTexts.h"

#include <algorithm>
#include <cstring>
#include <optional>
#include <set>

#include <zlib.h>

namespace quest_text
{
	namespace
	{
		using Bytes = std::span<const std::byte>;

		constexpr std::uint32_t kLocalized = 0x80;
		constexpr std::uint32_t kDeleted = 0x20;
		constexpr std::uint32_t kCompressed = 0x40000;
		constexpr std::size_t   kHeaderSize = 24;
		constexpr std::uint32_t kMaxQuestSize = 16 * 1024 * 1024;

		consteval std::uint32_t Tag(const char (&a_name)[5])
		{
			std::uint32_t tag = 0;
			for (int i = 3; i >= 0; --i) {
				tag = tag << 8 | static_cast<std::uint8_t>(a_name[i]);
			}
			return tag;
		}

		/// Little-endian reader that refuses to run past its bytes.
		class Reader
		{
		public:
			explicit Reader(Bytes a_bytes) :
				_bytes(a_bytes) {}

			[[nodiscard]] bool Done() const noexcept { return _bytes.empty(); }

			template <class T>
			[[nodiscard]] T Read()
			{
				T value;
				std::memcpy(&value, Take(sizeof(T)).data(), sizeof(T));
				return value;
			}

			Bytes Take(std::size_t a_size)
			{
				if (a_size > _bytes.size()) {
					throw PluginError("truncated plugin");
				}
				const auto taken = _bytes.first(a_size);
				_bytes = _bytes.subspan(a_size);
				return taken;
			}

		private:
			Bytes _bytes;
		};

		struct Record
		{
			std::uint32_t type;
			std::uint32_t flags;   // label for a group
			std::uint32_t formId;  // group type for a group
			Bytes         data;

			[[nodiscard]] bool IsGroup() const noexcept { return type == Tag("GRUP"); }
		};

		Record ReadRecord(Reader& a_reader)
		{
			const auto type = a_reader.Read<std::uint32_t>();
			auto       size = a_reader.Read<std::uint32_t>();
			const auto flags = a_reader.Read<std::uint32_t>();
			const auto formId = a_reader.Read<std::uint32_t>();
			a_reader.Take(8);  // timestamp and version control, form version

			if (type == Tag("GRUP")) {  // the size of a group includes its header
				if (size < kHeaderSize) {
					throw PluginError("invalid group size");
				}
				size -= kHeaderSize;
			}
			return { type, flags, formId, a_reader.Take(size) };
		}

		struct Field
		{
			std::uint32_t type;
			Bytes         data;
		};

		Field ReadField(Reader& a_reader)
		{
			auto        type = a_reader.Read<std::uint32_t>();
			std::size_t size = a_reader.Read<std::uint16_t>();
			if (type == Tag("XXXX")) {  // size of the next field, too large for its own 16 bits
				size = Reader(a_reader.Take(size)).Read<std::uint32_t>();
				type = a_reader.Read<std::uint32_t>();
				a_reader.Take(sizeof(std::uint16_t));
			}
			return { type, a_reader.Take(size) };
		}

		std::string Text(Bytes a_data)
		{
			const std::string_view raw(reinterpret_cast<const char*>(a_data.data()), a_data.size());
			return std::string(raw.substr(0, raw.find('\0')));
		}

		std::vector<std::byte> Decompress(Bytes a_data)
		{
			Reader     reader(a_data);
			const auto size = reader.Read<std::uint32_t>();
			if (size > kMaxQuestSize) {
				throw PluginError("oversized compressed quest");
			}

			const auto             packed = reader.Take(a_data.size() - sizeof(size));
			std::vector<std::byte> content(size);
			auto                   length = static_cast<uLongf>(size);
			const auto             result = ::uncompress(
                reinterpret_cast<Bytef*>(content.data()), &length, reinterpret_cast<const Bytef*>(packed.data()), static_cast<uLong>(packed.size()));
			if (result != Z_OK || length != size) {
				throw PluginError("invalid compressed quest");
			}
			return content;
		}

		QuestTexts ReadQuest(Bytes a_data)
		{
			QuestTexts        quest;
			std::set<TextKey> ambiguous;
			const auto        add = [&](TextKey a_key, Bytes a_text) {
                if (!quest.texts.emplace(a_key, Text(a_text)).second) {
                    ambiguous.insert(a_key);
                }
			};

			std::optional<std::uint16_t> stage;
			std::optional<std::uint16_t> objective;
			int                          entry = -1;
			for (Reader reader(a_data); !reader.Done();) {
				const auto [type, data] = ReadField(reader);
				switch (type) {
				case Tag("EDID"):
					quest.editorId = Text(data);
					break;
				case Tag("FULL"):
					add({ TextKey::Kind::Name }, data);
					break;
				case Tag("INDX"):
					stage = Reader(data).Read<std::uint16_t>();
					entry = -1;
					break;
				case Tag("QSDT"):  // one per log entry, with or without text
					++entry;
					break;
				case Tag("CNAM"):
					if (stage && entry >= 0 && entry <= UINT8_MAX) {
						add({ TextKey::Kind::Journal, *stage, static_cast<std::uint8_t>(entry) }, data);
					}
					break;
				case Tag("QOBJ"):
					objective = Reader(data).Read<std::uint16_t>();
					break;
				case Tag("NNAM"):
					if (objective) {
						add({ TextKey::Kind::Objective, *objective }, data);
					}
					break;
				default:
					break;
				}
			}

			for (const auto& key : ambiguous) {
				quest.texts.erase(key);
			}
			return quest;
		}

		std::vector<std::string> ReadMasters(Bytes a_header)
		{
			std::vector<std::string> masters;
			for (Reader reader(a_header); !reader.Done();) {
				if (const auto [type, data] = ReadField(reader); type == Tag("MAST")) {
					masters.push_back(Lower(Text(data)));
				}
			}
			return masters;
		}
	}

	PluginTexts ReadPluginTexts(std::span<const std::byte> a_file, std::string_view a_fileName)
	{
		Reader     reader(a_file);
		const auto header = ReadRecord(reader);
		if (header.type != Tag("TES4")) {
			throw PluginError("not a Skyrim plugin");
		}
		if (header.flags & kLocalized) {
			throw PluginError("localized plugin, its texts are in external STRINGS files");
		}

		const auto  masters = ReadMasters(header.data);
		PluginTexts plugin;
		while (!reader.Done()) {
			const auto group = ReadRecord(reader);
			if (!group.IsGroup() || group.flags != Tag("QUST")) {
				continue;
			}

			for (Reader quests(group.data); !quests.Done();) {
				const auto quest = ReadRecord(quests);
				if (quest.type != Tag("QUST") || quest.flags & kDeleted) {
					continue;
				}

				const std::size_t master = quest.formId >> 24;
				QuestId           id{ master < masters.size() ? masters[master] : Lower(a_fileName), quest.formId & 0xFF'FFFF };
				plugin.insert_or_assign(
					std::move(id),
					quest.flags & kCompressed ? ReadQuest(Decompress(quest.data)) : ReadQuest(quest.data));
			}
		}
		return plugin;
	}

	std::vector<Replacement> Compare(const QuestTexts& a_patch, const QuestTexts& a_source)
	{
		std::vector<Replacement> replacements;
		for (const auto& [key, text] : a_patch.texts) {
			const auto source = a_source.texts.find(key);
			if (source != a_source.texts.end() && !source->second.empty() && source->second != text) {
				replacements.push_back({ key, text, source->second });
			}
		}
		return replacements;
	}

	bool SameText(std::string_view a_left, std::string_view a_right) noexcept
	{
		constexpr auto lower = [](char a_char) { return a_char >= 'A' && a_char <= 'Z' ? static_cast<char>(a_char + ('a' - 'A')) : a_char; };
		return std::ranges::equal(a_left, a_right, {}, lower, lower);
	}

	std::string Lower(std::string_view a_text)
	{
		std::string text(a_text);
		for (auto& c : text) {
			if (c >= 'A' && c <= 'Z') {
				c += 'a' - 'A';
			}
		}
		return text;
	}
}
