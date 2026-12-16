/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
 *
 * This file is part of ReadingRacerTechnologyFoundation/PocketSphinxForUnity
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 *
 * This software is distributed without any warranty.
 * See the LICENSE file in the project root for full terms.
 */

// RrtfTTS.dll - Windows text to speech for Unity through Windows.Media.SpeechSynthesis.
//
// SpeechSynthesizer only turns text into a WAV stream, so MediaPlayer plays it. Both are agile
// WinRT objects, so they can be called from Unity's main thread. Synthesis runs asynchronously
// and its completion handler (on a thread pool thread) starts playback, so no call blocks.
// Call everything except rrtf_tts_is_speaking from one thread (Unity's main thread).
// Functions that can fail return an HRESULT: 0 is success.
// The synthesizer and player live until the process exits; there is no shutdown.

#include <windows.h>
#include <combaseapi.h>

#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Media.Core.h>
#include <winrt/Windows.Media.Playback.h>
#include <winrt/Windows.Media.SpeechSynthesis.h>
#include <winrt/Windows.Storage.Streams.h>

#include <atomic>
#include <cstdint>
#include <mutex>

using namespace winrt;
using namespace winrt::Windows::Foundation;
using namespace winrt::Windows::Media::Core;
using namespace winrt::Windows::Media::Playback;
using namespace winrt::Windows::Media::SpeechSynthesis;

#define RRTF_API extern "C" __declspec(dllexport)

namespace
{
	CO_MTA_USAGE_COOKIE g_mtaCookie = nullptr;
	SpeechSynthesizer g_synth{ nullptr };
	MediaPlayer g_player{ nullptr };

	// Guards g_player between Unity's thread and the synthesis completion handler.
	std::mutex g_playerMutex;

	// Bumped by every speak and stop. A newer speak cuts off an older one, so a synthesis
	// result or playback event that belongs to an older speak is ignored.
	std::atomic<uint64_t> g_generation{ 0 };
	std::atomic<uint64_t> g_playingGeneration{ 0 }; // the speak whose audio is in the player
	std::atomic<bool> g_speaking{ false };

	bool IsEnglish(VoiceInformation const& voice)
	{
		return voice && _wcsicmp(voice.Language().c_str(), L"en-US") == 0;
	}

	// The user's default voice if it is US English, otherwise the first US English voice.
	VoiceInformation FindEnglishVoice()
	{
		VoiceInformation voice = SpeechSynthesizer::DefaultVoice();
		if (IsEnglish(voice)) return voice;
		for (VoiceInformation const& v : SpeechSynthesizer::AllVoices())
		{
			if (IsEnglish(v)) return v;
		}
		return nullptr;
	}

	// MediaEnded / MediaFailed, on a thread pool thread.
	void OnPlaybackFinished()
	{
		if (g_playingGeneration == g_generation) g_speaking = false;
	}

	// Caller holds g_playerMutex.
	void StopPlayback() noexcept
	{
		try
		{
			g_player.Pause();
			g_player.Source(nullptr);
		}
		catch (...) {}
	}
}

/// Creates the synthesizer (with a US English voice) and the player.
/// Safe to call again once it has succeeded.
/// Returns 1 (S_FALSE) if it started but no US English voice is installed (the system voice is used).
RRTF_API int32_t rrtf_tts_init()
{
	std::lock_guard<std::mutex> lock(g_playerMutex);
	if (g_player) return 0;
	try
	{
		// Lets WinRT be called from threads that never initialized COM, like the thread pool
		// threads the completion handler and player events run on.
		if (!g_mtaCookie) check_hresult(CoIncrementMTAUsage(&g_mtaCookie));

		g_synth = SpeechSynthesizer();
		VoiceInformation voice = FindEnglishVoice();
		if (voice) g_synth.Voice(voice);

		g_player = MediaPlayer();
		g_player.CommandManager().IsEnabled(false); // stay out of the Windows media overlay and media keys
		g_player.MediaEnded([](auto&&, auto&&) { OnPlaybackFinished(); });
		g_player.MediaFailed([](auto&&, auto&&) { OnPlaybackFinished(); });

		return voice ? S_OK : S_FALSE;
	}
	catch (hresult_error const& e)
	{
		g_synth = nullptr;
		g_player = nullptr;
		return e.code();
	}
}

/// Stops anything being spoken and speaks text. Returns immediately.
RRTF_API int32_t rrtf_tts_speak(const wchar_t* text)
{
	if (!text) return E_POINTER;

	uint64_t generation;
	{
		std::lock_guard<std::mutex> lock(g_playerMutex);
		if (!g_player) return E_NOT_VALID_STATE;
		generation = ++g_generation;
		g_speaking = true;
		StopPlayback();
	}//release the mutex

	try
	{
		g_synth.SynthesizeTextToStreamAsync(text).Completed(
			[generation](IAsyncOperation<SpeechSynthesisStream> const& op, AsyncStatus)
		{
			try
			{
				SpeechSynthesisStream stream = op.GetResults(); // throws if synthesis failed

				std::lock_guard<std::mutex> lock(g_playerMutex);
				if (generation != g_generation) return; // a newer speak or a stop came in
				g_playingGeneration = generation;
				g_player.Source(MediaSource::CreateFromStream(stream, stream.ContentType()));
				g_player.Play();
			}
			catch (...)
			{
				if (generation == g_generation) g_speaking = false;
			}
		});
		return 0;
	}
	catch (hresult_error const& e)
	{
		if (generation == g_generation) g_speaking = false;
		return e.code();
	}
}

/// Stops speaking immediately.
RRTF_API void rrtf_tts_stop()
{
	std::lock_guard<std::mutex> lock(g_playerMutex);
	g_generation++;
	g_speaking = false;
	if (g_player) StopPlayback();
}

/// 1 from speak until the speech finishes, fails or is stopped; otherwise 0.
RRTF_API int32_t rrtf_tts_is_speaking()
{
	return g_speaking ? 1 : 0;
}
