#include "Prologue.h"

#include <vector>

#include <catch2/catch_test_macros.hpp>

using quest_text::MovablePrologue;
using Code = std::vector<std::uint8_t>;

TEST_CASE("The start of the journal function of Skyrim 1.7.104 can be moved")
{
	const Code code{ 0x40, 0x55, 0x56, 0x57, 0x41, 0x54, 0x41, 0x55, 0x41, 0x56, 0x41, 0x57, 0x48, 0x83, 0xEC, 0x30 };
	CHECK(MovablePrologue(code, 5) == 6);
}

TEST_CASE("Whole instructions are moved, enough of them")
{
	CHECK(MovablePrologue(Code{ 0x48, 0x89, 0x5C, 0x24, 0x08, 0x57 }, 5) == 5);              // mov [rsp+8], rbx
	CHECK(MovablePrologue(Code{ 0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x90 }, 5) == 6);        // push rbx; sub rsp, 20h
	CHECK(MovablePrologue(Code{ 0x48, 0x8B, 0xC4, 0x48, 0x81, 0xEC, 0, 1, 0, 0 }, 5) == 10); // mov rax, rsp; sub rsp, 100h
}

TEST_CASE("Anything else is refused")
{
	CHECK(MovablePrologue(Code{ 0xE8, 0, 0, 0, 0, 0x90 }, 5) == 0);              // call, relative to its address
	CHECK(MovablePrologue(Code{ 0x40, 0x53, 0x48, 0x8B, 0x05, 0, 0, 0, 0 }, 5) == 0);  // push rbx; mov rax, [rip]
	CHECK(MovablePrologue(Code{ 0x48, 0x89, 0x4B, 0x08, 0x90, 0x90 }, 5) == 0);  // mov [rbx+8], rcx
	CHECK(MovablePrologue(Code{ 0x40, 0x53, 0x48, 0x83, 0xEC }, 5) == 0);        // cut
	CHECK(MovablePrologue(Code{}, 5) == 0);
}
