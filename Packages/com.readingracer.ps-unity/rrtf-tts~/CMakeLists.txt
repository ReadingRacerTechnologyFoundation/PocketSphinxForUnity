cmake_minimum_required(VERSION 3.20)

project(RrtfTTS LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Static CRT so the DLL does not need the VC++ redistributable on players' machines.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

add_library(RrtfTTS SHARED src/rrtf_tts.cpp)

target_compile_definitions(RrtfTTS PRIVATE
	WIN32_LEAN_AND_MEAN
	NOMINMAX
	_WIN32_WINNT=0x0A00
	UNICODE
	_UNICODE)

target_compile_options(RrtfTTS PRIVATE /W4 /permissive- /EHsc /utf-8 /bigobj)

# windowsapp.lib: the WinRT API set used by C++/WinRT
target_link_libraries(RrtfTTS PRIVATE windowsapp)
