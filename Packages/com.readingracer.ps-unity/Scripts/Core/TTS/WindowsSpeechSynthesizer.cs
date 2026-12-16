/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
 *
 * This file is part of ReadingRacerTechnologyFoundation/PocketSphinxForUnity
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 *
 * This software is distributed without any warranty.
 * See the LICENSE file in the project root for full terms.
 *
 * This source may contain or make use of third-party components,
 * including PocketSphinx and SphinxBase, which are licensed separately.
 * See THIRD_PARTY_LICENSES.txt for details.
 */
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Rrtf
{
	/// <summary>
	/// Windows text to speech through Windows.Media.SpeechSynthesis (Windows 10 1803+),
	/// using Plugins/Windows/RrtfTTS.dll. Source and build script: rrtf-tts~.
	/// The DLL synthesizes and plays the speech itself (US English, normal rate); these calls
	/// return immediately. Call them from the main thread.
	/// </summary>
	public static class WindowsSpeechSynthesizer
	{
		private const string DLL = "RrtfTTS";
		private const int S_FALSE = 1;

		[DllImport(DLL)] private static extern int rrtf_tts_init();
		[DllImport(DLL, CharSet = CharSet.Unicode)] private static extern int rrtf_tts_speak(string text);
		[DllImport(DLL)] private static extern void rrtf_tts_stop();
		[DllImport(DLL)] private static extern int rrtf_tts_is_speaking();

		private static bool initialized;
		private static bool initFailed;

		/// <summary>Starts the synthesizer and player. Safe to call more than once; Speak calls it if needed.</summary>
		public static bool Init()
		{
			if (initialized) return true;
			if (initFailed) return false;

			int hr;
			try
			{
				hr = rrtf_tts_init();
			}
			catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
			{
				initFailed = true;
				Debug.LogError("TTS: RrtfTTS.dll could not be loaded: " + e.Message);
				return false;
			}

			if (hr == S_FALSE)
			{
				Debug.LogWarning("TTS: no US English voice is installed, using the system voice");
			}
			else if (hr != 0)
			{
				initFailed = true;
				Debug.LogError($"TTS: Windows speech synthesis failed to start (0x{hr:X8})");
				return false;
			}

			initialized = true;
			return true;
		}

		/// <summary>Stops anything being spoken and speaks text.</summary>
		public static void Speak(string text)
		{
			if (string.IsNullOrEmpty(text) || !Init()) return;
			int hr = rrtf_tts_speak(text);
			if (hr != 0) Debug.LogError($"TTS: speak failed (0x{hr:X8})");
		}

		/// <summary>Stops speaking immediately.</summary>
		public static void Stop()
		{
			if (initialized) rrtf_tts_stop();
		}

		/// <summary>True from Speak until the speech finishes, fails or is stopped.</summary>
		public static bool IsSpeaking
		{
			get { return initialized && rrtf_tts_is_speaking() != 0; }
		}
	}
}
#endif
