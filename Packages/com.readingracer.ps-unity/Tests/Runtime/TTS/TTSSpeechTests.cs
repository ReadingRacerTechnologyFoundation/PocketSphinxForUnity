/*
 * Copyright (c) 2026 Reading Racer Technology Foundation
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
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Speaks out loud through the platform's real speech engine and checks TTS.IsSpeaking.
	/// They can't tell whether the audio sounded right, only that speech started, lasted a plausible
	/// time and ended. In the "Speech" category: skip with -testCategory "!Speech" (e.g. on CI).
	/// </summary>
	[Category("Speech")]
	public class TTSSpeechTests
	{
		// About 2-3 seconds of speech: longer than the 1 second MacSpeechSynthesizer reports speaking
		// before the engine has confirmed it, so a silent failure can't pass as speech.
		private const string SENTENCE = "this is a test of text to speech in unity";
		private const float MIN_SENTENCE_SECONDS = 1.5f;
		private const float TIMEOUT_SECONDS = 15f;

		private GameObject _gameObject;

		[UnitySetUp]
		public IEnumerator SetUp()
		{
			_gameObject = new GameObject("TTS speech test");
			_gameObject.AddComponent<TTS>(); // Awake starts the speech engine
			yield return null;
		}

		[UnityTearDown]
		public IEnumerator TearDown()
		{
			Time.timeScale = 1f;
			if (_gameObject != null) Object.Destroy(_gameObject);
			yield return null;
			TTS.SetDictionary(null);
			TTS.IsMuted = false;
		}

		[UnityTest]
		public IEnumerator Speak_SpeaksForAPlausibleTimeThenFinishes()
		{
			TTS.Speak(SENTENCE, true);
			Assert.That(TTS.IsSpeaking, Is.True, "IsSpeaking should be true right after Speak");

			float seconds = 0f;
			yield return WaitUntilDone(s => seconds = s);

			Assert.That(TTS.IsSpeaking, Is.False, $"still speaking after {TIMEOUT_SECONDS}s");
			Assert.That(seconds, Is.GreaterThan(MIN_SENTENCE_SECONDS), "finished too quickly to have spoken the sentence");
		}

		[UnityTest]
		public IEnumerator Speak_CutsOffSpeechInProgress()
		{
			TTS.Speak(SENTENCE, true);
			Assert.That(TTS.IsSpeaking, Is.True);
			yield return new WaitForSecondsRealtime(0.2f);
			TTS.Speak("hi", true);

			float seconds = 0f;
			yield return WaitUntilDone(s => seconds = s);

			Assert.That(TTS.IsSpeaking, Is.False);
			Assert.That(seconds, Is.LessThan(MIN_SENTENCE_SECONDS), "the first sentence wasn't cut off");
		}

		[UnityTest]
		public IEnumerator IsSpeaking_StillFinishesWhenTimeScaleIsZero()
		{
			Time.timeScale = 0f;

			TTS.Speak("hello", true);
			float seconds = 0f;
			yield return WaitUntilDone(s => seconds = s);

			Assert.That(TTS.IsSpeaking, Is.False, "IsSpeaking froze while the game was paused");
		}

		// Only the Windows and Mac TTS stop speech when the component is destroyed.
		[UnityTest]
		[UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.WindowsPlayer, RuntimePlatform.OSXEditor, RuntimePlatform.OSXPlayer)]
		public IEnumerator DestroyingTheComponent_StopsSpeech()
		{
			TTS.Speak(SENTENCE, true);
			yield return new WaitForSecondsRealtime(0.3f);

			Object.Destroy(_gameObject);
			yield return null;

			Assert.That(TTS.IsSpeaking, Is.False);
		}

		// Waits (in real time, so it works with timeScale 0) until TTS stops speaking or the timeout,
		// and reports how long that took.
		private static IEnumerator WaitUntilDone(System.Action<float> reportSeconds)
		{
			float start = Time.realtimeSinceStartup;
			while (TTS.IsSpeaking && Time.realtimeSinceStartup - start < TIMEOUT_SECONDS)
				yield return null;
			reportSeconds(Time.realtimeSinceStartup - start);
		}
	}
}
