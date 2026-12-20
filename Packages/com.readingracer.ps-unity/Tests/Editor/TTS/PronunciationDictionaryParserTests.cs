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
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Dictionary file format cases that TTSTextTests can't cover: line endings, blank lines,
	/// malformed lines and duplicates.
	/// </summary>
	public class PronunciationDictionaryParserTests
	{
		[Test]
		public void WindowsLineEndings_GiveTheSameEntriesAsUnix()
		{
			Dictionary<string, string> unix = TTS.ParsePronunciationDictionary("dog dawg\ncat kat\n");
			Dictionary<string, string> windows = TTS.ParsePronunciationDictionary("dog dawg\r\ncat kat\r\n");

			CollectionAssert.AreEquivalent(unix, windows);
			Assert.That(windows["CAT"], Is.EqualTo("kat")); //no trailing \r
		}

		[Test]
		public void BlankLinesAndSurroundingWhitespace_AreIgnored()
		{
			Dictionary<string, string> dict = TTS.ParsePronunciationDictionary("  dog   dawg  \n\n\r\n   \n\tcat\tkat");

			Assert.That(dict.Count, Is.EqualTo(2));
			Assert.That(dict["DOG"], Is.EqualTo("dawg"));
			Assert.That(dict["CAT"], Is.EqualTo("kat"));
		}

		[Test]
		public void WordWithoutPronunciation_IsSkippedWithWarning()
		{
			LogAssert.Expect(LogType.Warning, new Regex("dog"));

			Dictionary<string, string> dict = TTS.ParsePronunciationDictionary("dog\ncat kat");

			Assert.That(dict.ContainsKey("DOG"), Is.False);
			Assert.That(dict["CAT"], Is.EqualTo("kat"));
		}

		[Test]
		public void DuplicateWord_KeepsFirstPronunciationWithWarning()
		{
			LogAssert.Expect(LogType.Warning, new Regex("DOG"));

			Dictionary<string, string> dict = TTS.ParsePronunciationDictionary("dog first\nDog second");

			Assert.That(dict.Count, Is.EqualTo(1));
			Assert.That(dict["DOG"], Is.EqualTo("first"));
		}
	}
}
