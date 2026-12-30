#pragma once

#include <cstddef>
#include <cstdint>
#include <span>

namespace quest_text
{
	/// Number of bytes of the first instructions of a function to move elsewhere so that @p a_needed bytes can be
	/// overwritten, or 0 when one of them is not known to be both complete and independent of its address. Knows what
	/// compilers open a function with: register pushes and saves on the stack, and the reservation of its frame.
	[[nodiscard]] std::size_t MovablePrologue(std::span<const std::uint8_t> a_code, std::size_t a_needed) noexcept;
}
