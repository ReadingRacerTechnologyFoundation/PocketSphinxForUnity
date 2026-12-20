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
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// TTS.LoadPronunciationDictionary through Resources, using Tests/Resources/rrtf_tts_test_dict.txt.
	/// </summary>
	public class PronunciationDictionaryLoadingTests
	{
		private const string TEST_DICTIONARY = "rrtf_tts_test_dict";

		[TearDown]
		public void TearDown()
		{
			TTS.SetDictionary(null);
		}

		[Test]
		public void LoadsDictionaryFromResources()
		{
			TTS.LoadPronunciationDictionary(TEST_DICTIONARY);

			Assert.That(TTS.GetPronuciation("DOG"), Is.EqualTo("D-awg"));
			Assert.That(TTS.GetPronuciation("READ"), Is.EqualTo("reed"));
		}

		[Test]
		public void MissingFile_WarnsAndLoadsEmptyDictionary()
		{
			LogAssert.Expect(LogType.Warning, new Regex("failed to load"));

			TTS.LoadPronunciationDictionary("rrtf_tts_no_such_dict");

			Assert.That(TTS.GetPronuciation("DOG"), Is.Empty);
		}

		[TestCase("")]
		[TestCase(null)]
		public void EmptyPath_LoadsEmptyDictionaryWithoutWarning(string path)
		{
			TTS.LoadPronunciationDictionary(path);

			Assert.That(TTS.GetPronuciation("DOG"), Is.Empty);
			LogAssert.NoUnexpectedReceived();
		}

		[Test]
		public void LoadingAnotherPath_ReplacesTheDictionary()
		{
			TTS.LoadPronunciationDictionary(TEST_DICTIONARY);
			TTS.LoadPronunciationDictionary("");

			Assert.That(TTS.GetPronuciation("DOG"), Is.Empty);
		}
	}
}
