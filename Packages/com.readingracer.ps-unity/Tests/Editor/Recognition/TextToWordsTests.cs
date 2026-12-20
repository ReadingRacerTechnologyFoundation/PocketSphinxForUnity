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
using Rrtf.Sphinx;

namespace Rrtf.Tests
{
	/// <summary>
	/// How sentences are turned into the words the recognizer listens for, and how hypotheses are split back into words.
	/// </summary>
	public class TextToWordsTests
	{
		[TestCase("The dog ran.", new[] { "THE", "DOG", "RAN" })]
		[TestCase("Hello, world! How: are; you?", new[] { "HELLO", "WORLD", "HOW", "ARE", "YOU" })]
		[TestCase("Peoples' 'cause", new[] { "PEOPLES", "CAUSE" })]
		[TestCase("woah...dude", new[] { "WOAH", "DUDE" })]
		[TestCase("“Quoted” (words)", new[] { "QUOTED", "WORDS" })]
		[TestCase("line one<br>line two", new[] { "LINE", "ONE", "LINE", "TWO" })]
		[TestCase("  extra   spaces\tand\ttabs  ", new[] { "EXTRA", "SPACES", "AND", "TABS" })]
		[TestCase("There were 25 kids in 1999.", new[] { "THERE", "WERE", "25", "KIDS", "IN", "1999" })]
		[TestCase("well-known", new[] { "WELLKNOWN" })]
		[TestCase("", new string[0])]
		public void TextToWords_RemovesPunctuationAndUppercases(string sentence, string[] expected)
		{
			Assert.That(BasicFSGRecognizer.TextToWords(sentence), Is.EqualTo(expected));
		}

		[TestCase("well-known", new[] { "WELL-KNOWN" })]
		[TestCase("one - two", new[] { "ONE", "TWO" })]
		[TestCase("-dash dash-", new[] { "DASH", "DASH" })]
		public void TextToWords_KeepingHyphens(string sentence, string[] expected)
		{
			Assert.That(BasicFSGRecognizer.TextToWords(sentence, false), Is.EqualTo(expected));
		}

		[TestCase("hello & world")]
		[TestCase("cats + dogs = pets")]
		[TestCase("wait — what")]
		public void TextToWords_SymbolOnlyTokens_AreDropped(string sentence)
		{
			string[] words = BasicFSGRecognizer.TextToWords(sentence);

			Assert.That(words, Is.Not.Empty);
			Assert.That(words, Has.None.Empty);
		}

		/// <summary>
		/// GetWordCount documents that it equals ListenFor(sentence).Length, which is TextToWords(sentence).Length
		/// </summary>
		[TestCase("The dog ran.")]
		[TestCase("  extra   spaces  ")]
		[TestCase("woah...dude")]
		[TestCase("Peoples' 'cause")]
		[TestCase("There were 25 kids in 1999.")]
		[TestCase("well-known")]
		[TestCase("one - two")]
		[TestCase("line one<br>line two")]
		[TestCase("hello & world")]
		[TestCase("   ")]
		[TestCase("")]
		public void GetWordCount_MatchesTextToWords(string sentence)
		{
			Assert.That(BasicFSGRecognizer.GetWordCount(sentence), Is.EqualTo(BasicFSGRecognizer.TextToWords(sentence).Length));
		}

		[TestCase("THE DOG RAN", new[] { "THE", "DOG", "RAN" })]
		[TestCase("  THE   DOG  ", new[] { "THE", "DOG" })]
		[TestCase("ONE - TWO", new[] { "ONE", "TWO" })]
		[TestCase("ONE\nTWO", new[] { "ONE", "TWO" })]
		[TestCase("", new string[0])]
		public void SplitThisString_SplitsHypothesisIntoWords(string hypothesis, string[] expected)
		{
			Assert.That(Hypothesis.SplitThisString(hypothesis), Is.EqualTo(expected));
		}
	}
}
