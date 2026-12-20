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
using System.Collections.Generic;
using NUnit.Framework;
using Rrtf.Sphinx.EnglishPhonemes;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// The letter to sound rules used for words that are not in the dictionary.
	/// Every phone must exist in the acoustic models, or adding the word to the decoder fails.
	/// </summary>
	public class PhonemeTests
	{
		/// <summary>
		/// The phones shared by the adult and child acoustic models (the CMU phone set)
		/// </summary>
		private static readonly HashSet<string> MODEL_PHONES = new HashSet<string>
		{
			"AA", "AE", "AH", "AO", "AW", "AY", "B", "CH", "D", "DH", "EH", "ER", "EY", "F", "G", "HH", "IH", "IY",
			"JH", "K", "L", "M", "N", "NG", "OW", "OY", "P", "R", "S", "SH", "T", "TH", "UH", "UW", "V", "W", "Y", "Z", "ZH"
		};

		[TestCase("DOG")]
		[TestCase("PICCOLO")]
		[TestCase("ZORBIX")]
		[TestCase("XYLOPHONE")]
		[TestCase("QUEUE")]
		[TestCase("RHYTHM")]
		[TestCase("WHO'S")]
		[TestCase("Y")]
		[TestCase("25")]
		[TestCase("100")]
		[TestCase("1999")]
		[TestCase("2024")]
		[TestCase("12345")]
		[TestCase("1ST")]
		[TestCase("8TH")]
		[TestCase("90S")]
		public void ToPhoneme_OnlyUsesPhonesInTheModels(string word)
		{
			AssertValidPronunciations(word, Phoneme.toPhoneme(word));
		}

		/// <summary>
		/// NOT SUPPORTED: words that mix letters and digits (other than suffixes like 1ST or 90S),
		/// and numbers too big for an int. toPhoneme logs errors and throws for them.
		/// </summary>
		[TestCase("MP3")]
		[TestCase("COVID19")]
		[TestCase("R2D2")]
		[TestCase("12345678901")]
		public void ToPhoneme_UnsupportedWords_Throw(string word)
		{
			LogAssert.ignoreFailingMessages = true; //toPhoneme logs errors before throwing. reset after each test
			Assert.That(() => Phoneme.toPhoneme(word), Throws.Exception);
		}

		[Test]
		public void ToPhoneme_IgnoresCase()
		{
			Assert.That(Phoneme.toPhoneme("piccolo"), Is.EqualTo(Phoneme.toPhoneme("PICCOLO")));
		}

		[Test]
		public void ToPhoneme_Year_IncludesTheYearReading()
		{
			// nineteen ninety nine
			Assert.That(Normalize(Phoneme.toPhoneme("1999")), Has.Member("N AY N T IY N N AY N T IY N AY N"));
		}

		private static void AssertValidPronunciations(string word, string[] pronunciations)
		{
			Assert.That(pronunciations, Is.Not.Empty, word);

			foreach (string pronunciation in Normalize(pronunciations))
			{
				Assert.That(pronunciation, Is.Not.Empty, word);

				foreach (string phone in pronunciation.Split(' '))
					Assert.That(MODEL_PHONES, Does.Contain(phone), $"{word} -> \"{pronunciation}\"");
			}
		}

		/// <summary>
		/// collapses the extra whitespace toPhoneme leaves in its output
		/// </summary>
		private static List<string> Normalize(string[] pronunciations)
		{
			List<string> normalized = new List<string>();
			foreach (string pronunciation in pronunciations)
				normalized.Add(string.Join(" ", pronunciation.Split(new char[0], System.StringSplitOptions.RemoveEmptyEntries)));
			return normalized;
		}
	}
}
