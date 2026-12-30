cmake_minimum_required(VERSION 3.28)

# The version of the mod has a single source, PatchSettings.Version.
file(STRINGS "${CMAKE_CURRENT_SOURCE_DIR}/../SkyshardsQuestMarkers/Patching/PatchSettings.cs" _version REGEX "const string Version = ")
if(NOT _version MATCHES "\"([0-9]+\\.[0-9]+\\.[0-9]+)")
	message(FATAL_ERROR "PatchSettings.Version not found.")
endif()

project(SkyshardsQuestText VERSION "${CMAKE_MATCH_1}" LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

option(BUILD_PLUGIN "Build the SKSE plugin, in addition to the tests of its core." ON)

# Same sources and tools, same bytes: no timestamp, no path of the machine.
add_compile_options(/W4 /WX /utf-8 /permissive- /Brepro)
add_link_options(/Brepro)

find_package(ZLIB REQUIRED)

# What does not need the game: reading plugins, comparing texts, reading the start of a function.
add_library(quest_text_core STATIC core/PluginTexts.cpp core/Prologue.cpp)
target_include_directories(quest_text_core PUBLIC core)
target_link_libraries(quest_text_core PRIVATE ZLIB::ZLIB)

enable_testing()
find_package(Catch2 3 CONFIG REQUIRED)
include(Catch)
add_executable(quest_text_tests tests/PluginTextsTests.cpp tests/PrologueTests.cpp)
target_link_libraries(quest_text_tests PRIVATE quest_text_core ZLIB::ZLIB Catch2::Catch2WithMain)
target_compile_definitions(quest_text_tests PRIVATE "REPOSITORY_ROOT=\"${CMAKE_CURRENT_SOURCE_DIR}/../..\"")
catch_discover_tests(quest_text_tests)

if(NOT BUILD_PLUGIN)
	return()
endif()

# CommonLibSSE NG, both parts pinned: the binaries its release publishes, and its CMake scripts.
include(FetchContent)
FetchContent_Declare(
	commonlib_prebuilt
	URL "https://github.com/alandtse/CommonLibVR/releases/download/v22.6.0/commonlibsse-ng-prebuilt-v22.6.0-all-msvc-cmake.zip"
	URL_HASH SHA256=10612f2ae355d4f6a15fe82e0f833fc55ffb516c6fea2ca8d3aa57410fca6b3f
)
FetchContent_Declare(
	commonlib
	GIT_REPOSITORY https://github.com/alandtse/CommonLibVR.git
	GIT_TAG 10cca701d8f451d2c94b698224467749ede44b9c # v22.6.0
	GIT_SUBMODULES ""
)
FetchContent_MakeAvailable(commonlib_prebuilt)
set(COMMONLIB_PREBUILT_DIR "${commonlib_prebuilt_SOURCE_DIR}")
set(BUILD_TESTS OFF)
FetchContent_MakeAvailable(commonlib)
get_target_property(_imported CommonLibSSE IMPORTED)
if(NOT _imported)
	message(FATAL_ERROR "The published CommonLibSSE cannot be linked by this toolset (see above): use a more recent MSVC.")
endif()

# Identity of the sources, in the DLL: the patcher computes it again and refuses a DLL built from others
# (SksePluginSources.Digest). Line endings are the same everywhere (.gitattributes).
file(GLOB _sources RELATIVE "${CMAKE_CURRENT_SOURCE_DIR}" CONFIGURE_DEPENDS core/* plugin/* CMakeLists.txt vcpkg.json)
list(SORT _sources)
set(_manifest "${PROJECT_VERSION}\n")
foreach(_source IN LISTS _sources)
	file(SHA256 "${CMAKE_CURRENT_SOURCE_DIR}/${_source}" _hash)
	string(APPEND _manifest "${_hash}  ${_source}\n")
endforeach()
string(SHA256 _digest "${_manifest}")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS ${_sources})

# USE_SIGNATURE_SCANNING tells SKSE not to require the Address Library: Main.cpp does without it when it is missing,
# where SKSE would show an error on every launch.
add_commonlibsse_plugin(
	SkyshardsQuestMarkers
	NAME "SkyshardsQuestMarkers"
	AUTHOR "HexAnti"
	USE_SIGNATURE_SCANNING
	SOURCES plugin/Main.cpp plugin/JournalHook.cpp plugin/QuestTexts.cpp
)
target_link_libraries(SkyshardsQuestMarkers PRIVATE quest_text_core)
target_include_directories(SkyshardsQuestMarkers PRIVATE plugin)
target_compile_definitions(SkyshardsQuestMarkers PRIVATE "SOURCES_DIGEST=\"sources ${_digest}\"")
target_precompile_headers(SkyshardsQuestMarkers PRIVATE plugin/PCH.h)
foreach(_root IN ITEMS "${COMMONLIB_PREBUILT_DIR}" "${CMAKE_CURRENT_SOURCE_DIR}")
	cmake_path(NATIVE_PATH _root _root)
	target_compile_options(SkyshardsQuestMarkers PRIVATE "/d1trimfile:${_root}\\")
endforeach()
