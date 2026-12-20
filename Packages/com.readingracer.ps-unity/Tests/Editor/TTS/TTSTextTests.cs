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
using System;
using NUnit.Framework;

namespace Rrtf.Tests
{
	/// <summary>
	/// What Speak and SpeakSentence would send to the speech engine, using a dictionary parsed from
	/// the text below (so these tests also cover the basic dictionary format). No speech engine is called.
	/// </summary>
	public class TTSTextTests
	{
		private const string DICTIONARY =
			"dog D-awg\n" +
			"read reed\n" +
			"usa you ess ay\n";

		[SetUp]
		public void SetUp()
		{
			TTS.SetDictionary(TTS.ParsePronunciationDictionary(DICTIONARY));
			TTS.IsMuted = false;
		}

		[TearDown]
		public void TearDown()
		{
			TTS.SetDictionary(null);
			TTS.IsMuted = false;
		}

		[Test]
		public void GetPronunciation_KnownWord_ReturnsPronunciation()
		{
			Assert.That(TTS.GetPronuciation("DOG"), Is.EqualTo("D-awg"));
		}

		[Test]
		public void GetPronunciation_PronunciationWithSpaces_IsKeptWhole()
		{
			Assert.That(TTS.GetPronuciation("USA"), Is.EqualTo("you ess ay"));
		}

		[Test]
		public void GetPronunciation_UnknownWord_ReturnsEmpty()
		{
			Assert.That(TTS.GetPronuciation("CAT"), Is.Empty);
		}

		[TestCase("dog")]
		[TestCase("Dog")]
		[TestCase("DOG")]
		public void BuildSpeech_WordInDictionary_UsesPronunciation(string word)
		{
			Assert.That(TTS.BuildSpeech(word, false), Is.EqualTo("D-awg"));
		}

		[Test]
		public void BuildSpeech_WordNotInDictionary_IsLowercased()
		{
			Assert.That(TTS.BuildSpeech("Cat", false), Is.EqualTo("cat"));
		}

		[Test]
		public void BuildSpeech_ExplicitPronunciation_IsUnchanged()
		{
			Assert.That(TTS.BuildSpeech("Dog", true), Is.EqualTo("Dog"));
		}

		[TestCase(null)]
		[TestCase("")]
		public void BuildSpeech_NoText_SpeaksNothing(string text)
		{
			Assert.That(TTS.BuildSpeech(text, false), Is.Null);
		}

		[Test]
		public void BuildSpeech_Muted_SpeaksNothing()
		{
			TTS.IsMuted = true;

			Assert.That(TTS.BuildSpeech("dog", false), Is.Null);
		}

		[Test]
		public void BuildSentence_ReplacesKnownWords_LowercasesTheRest()
		{
			Assert.That(TTS.BuildSentence("The dog ran!"), Is.EqualTo("the D-awg ran "));
		}

		[Test]
		public void BuildSentence_StripsPunctuation()
		{
			Assert.That(TTS.BuildSentence("Read, dog; read."), Is.EqualTo("reed D-awg reed "));
		}

		[TestCase(null)]
		[TestCase("")]
		public void BuildSentence_NoText_SpeaksNothing(string text)
		{
			Assert.That(TTS.BuildSentence(text), Is.Null);
		}

		[Test]
		public void BuildSentence_Muted_SpeaksNothing()
		{
			TTS.IsMuted = true;

			Assert.That(TTS.BuildSentence("The dog ran"), Is.Null);
		}

		// Before any TTS component has run Awake there is no dictionary: using one must fail loudly.

		[Test]
		public void BeforeAwake_GetPronunciation_Throws()
		{
			TTS.SetDictionary(null);

			Assert.Throws<InvalidOperationException>(() => TTS.GetPronuciation("DOG"));
		}

		[Test]
		public void BeforeAwake_Speak_Throws()
		{
			TTS.SetDictionary(null);

			Assert.Throws<InvalidOperationException>(() => TTS.Speak("dog"));
		}

		[Test]
		public void BeforeAwake_SpeakSentence_Throws()
		{
			TTS.SetDictionary(null);

			Assert.Throws<InvalidOperationException>(() => TTS.SpeakSentence("The dog ran"));
		}

		[Test]
		public void BeforeAwake_ExplicitPronunciation_DoesNotNeedTheDictionary()
		{
			TTS.SetDictionary(null);

			Assert.That(TTS.BuildSpeech("Dog", true), Is.EqualTo("Dog"));
		}
	}
}
