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
	/// <summary>The TTS component's Awake, using Tests/Resources/rrtf_tts_test_dict.txt. Nothing is spoken.</summary>
	public class TTSComponentTests
	{
		private const string TEST_DICTIONARY = "rrtf_tts_test_dict";

		private GameObject _gameObject;

		[TearDown]
		public void TearDown()
		{
			if (_gameObject != null) Object.Destroy(_gameObject);
			TTS.SetDictionary(null);
			TTS.IsMuted = false;
		}

		[UnityTest]
		public IEnumerator Awake_LoadsDictionaryFromItsPath()
		{
			CreateTTS(TEST_DICTIONARY);
			yield return null;

			Assert.That(TTS.GetPronuciation("DOG"), Is.EqualTo("D-awg"));
		}

		[UnityTest]
		public IEnumerator Awake_WithEmptyPath_LoadsEmptyDictionary()
		{
			CreateTTS("");
			yield return null;

			Assert.That(TTS.GetPronuciation("DOG"), Is.Empty);
		}

		[UnityTest]
		public IEnumerator NewComponentWithDifferentPath_ReloadsDictionary()
		{
			CreateTTS(TEST_DICTIONARY);
			yield return null;
			Object.Destroy(_gameObject);
			yield return null;

			CreateTTS("");
			yield return null;

			Assert.That(TTS.GetPronuciation("DOG"), Is.Empty);
		}

		[UnityTest]
		public IEnumerator Awake_Unmutes()
		{
			TTS.IsMuted = true;

			CreateTTS("");
			yield return null;

			Assert.That(TTS.IsMuted, Is.False);
		}

		// Creates the component inactive so the path is set before Awake runs.
		private void CreateTTS(string dictionaryPath)
		{
			_gameObject = new GameObject("TTS test");
			_gameObject.SetActive(false);
			TTS tts = _gameObject.AddComponent<TTS>();
			tts.DictionaryPath = dictionaryPath;
			_gameObject.SetActive(true); // runs Awake
		}
	}
}
