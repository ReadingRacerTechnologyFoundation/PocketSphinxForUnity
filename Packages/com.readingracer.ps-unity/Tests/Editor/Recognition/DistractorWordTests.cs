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
using NUnit.Framework;

namespace Rrtf.Tests
{
	/// <summary>
	/// The distractor words the FSG adds next to each real word so that misreadings are heard as something else,
	/// and the START_ pronunciations for partly read numbers.
	/// </summary>
	public class DistractorWordTests
	{
		[TestCase("DOG", "TOK")]
		[TestCase("BARN", "PALM")]
		[TestCase("RED", "LET")]
		public void MaybeYesWord_SwapsSimilarConsonants(string word, string expected)
		{
			Assert.That(BasicFSGRecognizer.calculateMaybeYesWord(word), Is.EqualTo(expected));
		}

		[TestCase("DOG", "DAG")]
		[TestCase("BARN", "BORN")]
		[TestCase("RED", "RID")]
		public void MaybeYesNewVowelsWord_SwapsVowels(string word, string expected)
		{
			Assert.That(BasicFSGRecognizer.calculateMaybeYesNewVowelsWord(word), Is.EqualTo(expected));
		}

		[TestCase("DOG", "TUK")]
		[TestCase("BARN", "PELM")]
		[TestCase("RED", "LIT")]
		public void SemiWord_SwapsVowelsAndConsonants(string word, string expected)
		{
			Assert.That(BasicFSGRecognizer.calculateSemiWord(word), Is.EqualTo(expected));
		}

		[TestCase("DOG", "qsn")]
		[TestCase("BARN", "hfhg")]
		[TestCase("RED", "hkq")]
		public void NonsenseWord_ReplacesEveryLetter(string word, string expected)
		{
			Assert.That(BasicFSGRecognizer.calculateNonsenseWord(word), Is.EqualTo(expected));
		}

		/// <summary>
		/// The comment on maybeYesChar promises f(f(word)) == word
		/// </summary>
		[TestCase("DOG")]
		[TestCase("BARN")]
		[TestCase("PICCOLO")]
		[TestCase("FENCE")]
		[TestCase("JUMPED")]
		public void MaybeYesWords_AreReversible(string word)
		{
			Assert.That(BasicFSGRecognizer.calculateMaybeYesWord(BasicFSGRecognizer.calculateMaybeYesWord(word)), Is.EqualTo(word));
			Assert.That(BasicFSGRecognizer.calculateMaybeYesNewVowelsWord(BasicFSGRecognizer.calculateMaybeYesNewVowelsWord(word)), Is.EqualTo(word));
		}

		[TestCase("DOG")]
		[TestCase("BARN")]
		[TestCase("PICCOLO")]
		[TestCase("DINOSAUR")]
		public void Distractors_NeverMatchTheWord(string word)
		{
			Assert.That(BasicFSGRecognizer.calculateMaybeYesWord(word), Is.Not.EqualTo(word));
			Assert.That(BasicFSGRecognizer.calculateMaybeYesNewVowelsWord(word), Is.Not.EqualTo(word));
			Assert.That(BasicFSGRecognizer.calculateSemiWord(word), Is.Not.EqualTo(word));
			Assert.That(BasicFSGRecognizer.calculateNonsenseWord(word).ToUpper(), Is.Not.EqualTo(word));
		}

		[Test]
		public void StartAndEndWords_AreNamedFromTheWord()
		{
			Assert.That(BasicFSGRecognizer.startWord("DOG"), Is.EqualTo("START_DOG"));
			Assert.That(BasicFSGRecognizer.endWord("DOG"), Is.EqualTo("END_DOG"));
		}

		[TestCase("25", "T W EH N T IY")]           // twenty
		[TestCase("104", "W AH N")]                 // one (hundred)
		[TestCase("1066", "T EH N")]                // ten (sixty six)
		[TestCase("1999", "N AY N T IY N")]         // nineteen
		[TestCase("2015", "T W EH N T IY")]         // twenty
		[TestCase("2312", "T W EH N T IY TH R IY")] // twenty three
		[TestCase("7", "")]
		[TestCase("20", "")]
		[TestCase("15", "")]
		[TestCase("12345", "")]
		[TestCase("0123", "")]                      // leading zero: not a year
		[TestCase("A1", "")]
		[TestCase("DOG", "")]
		[TestCase("", "")]
		public void StartWordPronunciationForNumber(string word, string expected)
		{
			Assert.That(BasicFSGRecognizer.startWordPronunciationForNumber(word), Is.EqualTo(expected));
		}
	}
}
