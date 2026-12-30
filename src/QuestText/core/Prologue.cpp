#include "Prologue.h"

namespace quest_text
{
	namespace
	{
		std::size_t InstructionLength(std::span<const std::uint8_t> a_code) noexcept
		{
			const auto at = [&](std::size_t a_index) { return a_index < a_code.size() ? a_code[a_index] : std::uint8_t{}; };
			const auto isPush = [](std::uint8_t a_opcode) { return a_opcode >= 0x50 && a_opcode <= 0x57; };

			if (isPush(at(0))) {  // push r64
				return 1;
			}
			if ((at(0) == 0x40 || at(0) == 0x41) && isPush(at(1))) {  // push r64, with a REX prefix
				return 2;
			}
			if (at(0) == 0x48 && at(1) == 0x8B && at(2) == 0xC4) {  // mov rax, rsp
				return 3;
			}
			if (at(0) == 0x48 && at(1) == 0x83 && at(2) == 0xEC) {  // sub rsp, imm8
				return 4;
			}
			if (at(0) == 0x48 && at(1) == 0x81 && at(2) == 0xEC) {  // sub rsp, imm32
				return 7;
			}
			if ((at(0) == 0x48 || at(0) == 0x4C) && at(1) == 0x89 && (at(2) & 0xC7) == 0x44 && at(3) == 0x24) {  // mov [rsp+disp8], r64
				return 5;
			}
			return 0;
		}
	}

	std::size_t MovablePrologue(std::span<const std::uint8_t> a_code, std::size_t a_needed) noexcept
	{
		std::size_t length = 0;
		while (length < a_needed) {
			const auto instruction = InstructionLength(a_code.subspan(length));
			if (instruction == 0 || length + instruction > a_code.size()) {
				return 0;
			}
			length += instruction;
		}
		return length;
	}
}
