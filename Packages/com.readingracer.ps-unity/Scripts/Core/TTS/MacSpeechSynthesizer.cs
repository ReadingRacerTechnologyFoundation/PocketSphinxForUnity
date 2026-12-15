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
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Rrtf
{
	/// <summary>
	/// macOS text to speech through AVSpeechSynthesizer (the same API the iOS plugin uses).
	/// Calls the Objective-C runtime directly, so no native plugin has to be built, signed or notarized.
	/// Call everything from the main thread.
	/// </summary>
	public static class MacSpeechSynthesizer
	{
		private const string LIBOBJC = "/usr/lib/libobjc.A.dylib";
		private const string LIBSYSTEM = "/usr/lib/libSystem.dylib";
		private const string AVFOUNDATION = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
		private const int RTLD_NOW = 2;
		private const long AV_SPEECH_BOUNDARY_IMMEDIATE = 0;

		//isSpeaking can still read false for a moment right after speakUtterance:.
		//Until it has read true once, treat the utterance as speaking for this long.
		private const float START_GRACE_SECONDS = 1f;

		private static IntPtr synthesizer = IntPtr.Zero;
		private static bool initFailed;

		private static bool utteranceActive;
		private static bool hasSeenSpeaking;
		private static float speakStartTime;

		/// <summary>AVSpeechUtterance rate, 0..1. 0.5 is the system default; iOS here uses 0.435.</summary>
		public static float Rate = 0.435f;

		/// <summary>BCP-47 language for the voice, e.g. "en-US". Null or empty uses the system voice.</summary>
		public static string Language = "en-US";

		#region Objective-C runtime
		[DllImport(LIBSYSTEM)] private static extern IntPtr dlopen(string path, int mode);
		[DllImport(LIBOBJC)] private static extern IntPtr objc_getClass(string name);
		[DllImport(LIBOBJC)] private static extern IntPtr sel_registerName(string name);

		//objc_msgSend must be declared once per exact signature (required on Apple Silicon)
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] private static extern IntPtr Msg(IntPtr self, IntPtr sel);
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] private static extern IntPtr Msg(IntPtr self, IntPtr sel, IntPtr arg);
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] private static extern IntPtr Msg(IntPtr self, IntPtr sel, byte[] utf8);
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] private static extern void MsgFloat(IntPtr self, IntPtr sel, float arg);
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] [return: MarshalAs(UnmanagedType.I1)]
		private static extern bool MsgBool(IntPtr self, IntPtr sel);
		[DllImport(LIBOBJC, EntryPoint = "objc_msgSend")] [return: MarshalAs(UnmanagedType.I1)]
		private static extern bool MsgBool(IntPtr self, IntPtr sel, long arg);

		private static IntPtr Sel(string name) { return sel_registerName(name); }
		private static IntPtr Cls(string name) { return objc_getClass(name); }

		//[[NSString alloc] initWithUTF8String:] -- caller must release
		private static IntPtr NewNSString(string s)
		{
			byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(s + "\0");
			return Msg(Msg(Cls("NSString"), Sel("alloc")), Sel("initWithUTF8String:"), utf8);
		}

		private static void Release(IntPtr obj)
		{
			if (obj != IntPtr.Zero) Msg(obj, Sel("release"));
		}
		#endregion

		/// <summary>Creates the synthesizer. Safe to call more than once; Speak calls it if needed.</summary>
		public static bool Init()
		{
			if (synthesizer != IntPtr.Zero) return true;
			if (initFailed) return false;

			//AVFoundation isn't loaded into Unity by default
			dlopen(AVFOUNDATION, RTLD_NOW);

			IntPtr cls = Cls("AVSpeechSynthesizer");
			if (cls == IntPtr.Zero)
			{
				initFailed = true;
				Debug.LogError("TTS: AVSpeechSynthesizer is not available (needs macOS 10.14+)");
				return false;
			}

			// [[AVSpeechSynthesizer alloc] init] -- kept for the app's lifetime
			synthesizer = Msg(Msg(cls, Sel("alloc")), Sel("init"));
			return synthesizer != IntPtr.Zero;
		}

		/// <summary>Stops anything being spoken and speaks text.</summary>
		public static void Speak(string text)
		{
			if (string.IsNullOrEmpty(text) || !Init()) return;

			Stop();

			// utterance = [[AVSpeechUtterance alloc] initWithString:text]
			IntPtr nsText = NewNSString(text);
			IntPtr utterance = Msg(Msg(Cls("AVSpeechUtterance"), Sel("alloc")), Sel("initWithString:"), nsText);
			Release(nsText);

			MsgFloat(utterance, Sel("setRate:"), Mathf.Clamp01(Rate));

			if (!string.IsNullOrEmpty(Language))
			{
				// utterance.voice = [AVSpeechSynthesisVoice voiceWithLanguage:Language]  (autoreleased)
				IntPtr nsLang = NewNSString(Language);
				IntPtr voice = Msg(Cls("AVSpeechSynthesisVoice"), Sel("voiceWithLanguage:"), nsLang);
				Release(nsLang);
				if (voice != IntPtr.Zero) Msg(utterance, Sel("setVoice:"), voice);
			}

			// [synthesizer speakUtterance:utterance] -- the synthesizer retains it
			Msg(synthesizer, Sel("speakUtterance:"), utterance);
			Release(utterance);

			utteranceActive = true;
			hasSeenSpeaking = false;
			speakStartTime = Time.realtimeSinceStartup;
		}

		/// <summary>Stops speaking immediately.</summary>
		public static void Stop()
		{
			utteranceActive = false;
			if (synthesizer != IntPtr.Zero)
				MsgBool(synthesizer, Sel("stopSpeakingAtBoundary:"), AV_SPEECH_BOUNDARY_IMMEDIATE);
		}

		/// <summary>True from Speak until the utterance finishes or Stop is called. Polls the synthesizer.</summary>
		public static bool IsSpeaking
		{
			get
			{
				if (!utteranceActive || synthesizer == IntPtr.Zero) return false;

				if (MsgBool(synthesizer, Sel("isSpeaking")))
				{
					hasSeenSpeaking = true;
					return true;
				}

				if (!hasSeenSpeaking && Time.realtimeSinceStartup - speakStartTime < START_GRACE_SECONDS)
					return true;

				utteranceActive = false;
				return false;
			}
		}
	}
}
#endif
