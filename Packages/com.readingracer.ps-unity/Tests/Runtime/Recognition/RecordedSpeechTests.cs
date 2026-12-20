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
using System.Linq;
using NUnit.Framework;
using Rrtf.Sphinx;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Plays the recordings in Tests/Audio into a recognizer the same way the mic does, and checks what it heard.
	/// Progress is how far through the sentence the reader got, reading the words in order.
	/// </summary>
	[Category("Recognition")]
	[PrebuildSetup(typeof(TestRecordings))]
	[PostBuildCleanup(typeof(TestRecordings))]
	public class RecordedSpeechTests
	{
		private const string BARN_SENTENCE = "The dog ran to the big red barn.";
		private const string FOX_SENTENCE = "The quick fox jumped over the dinosaur.";

		private BasicFSGRecognizer _recognizer;
		private LogMath _logMath;

		/// <summary>
		/// A new decoder every test: the decoder's noise normalization (CMN) carries over from one recording to the next,
		/// so a shared decoder would make results depend on test order.
		/// </summary>
		[UnitySetUp]
		public IEnumerator SetUp()
		{
			yield return RecognitionTestData.WaitForModelPaths();

			_recognizer = RecognitionTestData.CreateRecognizer();
			if (_logMath == null)
				_logMath = new LogMath();
		}

		[TearDown]
		public void TearDown()
		{
			_recognizer?.stopRecognizing();
		}

		[OneTimeTearDown]
		public void OneTimeTearDown()
		{
			RecognitionTestData.DestroyWorker();
			SpeechRecognizer.UseMicrophone = true;
		}

		private RecognitionTestData.Result Recognize(string fileName, string sentence, int startIndex = 0, bool isCloze = false)
		{
			return RecognitionTestData.Recognize(_recognizer, fileName, sentence, startIndex, 0.5, isCloze);
		}

		#region reading the sentence

		[Test]
		public void FullSentence_IsReadToTheEnd()
		{
			RecognitionTestData.Result result = Recognize("01_full_sentence.wav", BARN_SENTENCE);

			Assert.That(result.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), result.ToString());
		}

		/// <summary>
		/// In this recording DINOSAUR is heard as its halves, START_DINOSAUR END_DINOSAUR, not the whole word,
		/// so progress stops just before it
		/// </summary>
		[Test]
		public void SecondSentence_IsFollowed()
		{
			RecognitionTestData.Result result = Recognize("13_second_sentence.wav", FOX_SENTENCE);

			Assert.That(result.ProgressFrom(0), Is.EqualTo(6), result.ToString());
		}

		[Test]
		public void RepeatingWords_StillReadsToTheEnd()
		{
			RecognitionTestData.Result result = Recognize("07_repeat.wav", BARN_SENTENCE);

			Assert.That(result.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), result.ToString());
		}

		[Test]
		public void StartIndex_ListensFromThatWord()
		{
			RecognitionTestData.Result result = Recognize("06_start_index.wav", BARN_SENTENCE, startIndex: 5);

			Assert.That(result.ProgressFrom(5), Is.EqualTo(8), result.ToString());
		}

		/// <summary>
		/// 25 is in the dictionary. 1999 is not, so its pronunciations come from the number rules.
		/// Only the numbers are checked: in this recording KIDS is heard as one of its distractors.
		/// </summary>
		[Test]
		public void Numbers_AreHeard()
		{
			RecognitionTestData.Result result = Recognize("09_numbers.wav", "There were 25 kids in 1999.");

			Assert.That(result.FinalWords, Does.Contain("25").And.Contain("1999"), result.ToString());
		}

		/// <summary>
		/// PICCOLO is not in the dictionary, so its pronunciation comes from the letter to sound rules
		/// </summary>
		[Test]
		public void WordNotInTheDictionary_IsHeard()
		{
			RecognitionTestData.Result result = Recognize("10_unknown_word.wav", "Piccolo the cat sat.");

			Assert.That(result.ProgressFrom(0), Is.EqualTo(4), result.ToString());
		}

		[Test]
		public void Cloze_HearsTheWordThatWasSaid_AndNoOthers()
		{
			RecognitionTestData.Result result = Recognize("12_cloze_single_word.wav", "dog barn red cat", isCloze: true);

			Assert.That(result.FinalWords, Does.Contain("BARN"), result.ToString());
			Assert.That(result.FinalWords.Intersect(new[] { "DOG", "RED", "CAT" }), Is.Empty, result.ToString());
		}

		#endregion

		#region not reading the sentence

		[Test]
		public void StoppingMidway_DoesNotGoPastWhereTheReaderStopped()
		{
			RecognitionTestData.Result result = Recognize("02_stop_midway.wav", BARN_SENTENCE);

			Assert.That(result.ProgressFrom(0, RecognitionTestData.BARN_FIRST_THE, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(5), result.ToString());
		}

		[Test]
		public void WrongWord_IsNotAccepted()
		{
			RecognitionTestData.Result result = Recognize("03_wrong_word.wav", BARN_SENTENCE);

			Assert.That(result.FinalWords, Does.Not.Contain("RED"), result.ToString());
			Assert.That(result.ProgressFrom(0), Is.EqualTo(6), result.ToString());
		}

		[Test]
		public void PartOfAWord_IsNotAccepted()
		{
			RecognitionTestData.Result result = Recognize("11_partial_word.wav", "The dinosaur ate leaves.");

			Assert.That(result.ProgressFrom(0), Is.LessThanOrEqualTo(1), result.ToString());
		}

		/// <summary>
		/// START_DINOSAUR is in the dictionary, so "dino" should be heard as the start of the word
		/// </summary>
		[Test]
		public void PartOfAWord_IsHeardAsItsStartWord()
		{
			RecognitionTestData.Result result = Recognize("11_partial_word.wav", "The dinosaur ate leaves.");

			Assert.That(result.FinalWords, Does.Contain("START_DINOSAUR"), result.ToString());
		}

		/// <summary>
		/// Both sentences start with THE, so the first word is often matched. A stray match after that is allowed too,
		/// but reading a different sentence must not get far.
		/// </summary>
		[TestCase("04_wrong_sentence.wav", BARN_SENTENCE)]
		[TestCase("13_second_sentence.wav", BARN_SENTENCE)]
		[TestCase("01_full_sentence.wav", FOX_SENTENCE)]
		public void DifferentSentence_IsNotRead(string fileName, string sentence)
		{
			RecognitionTestData.Result result = Recognize(fileName, sentence);

			Assert.That(result.ProgressFrom(0), Is.LessThanOrEqualTo(2), result.ToString());
		}

		[Test]
		public void Silence_HearsNothing()
		{
			RecognitionTestData.Result result = Recognize("05_silence.wav", BARN_SENTENCE);

			Assert.That(result.FinalWords.Intersect(result.SearchWords), Is.Empty, result.ToString());
			Assert.That(result.PartialNewSpeech, Is.Empty, result.ToString());
		}

		#endregion

		#region events

		/// <summary>
		/// Follows along with partial hypotheses like the FollowAlong sample.
		/// Played in real time because the decoder holds back new speech that arrives too quickly.
		/// </summary>
		[UnityTest]
		public IEnumerator FollowAlong_FullSentence_PartialHypothesesReachTheEnd()
		{
			yield return FollowAlong("01_full_sentence.wav");
		}

		[UnityTest]
		public IEnumerator FollowAlong_RepeatingWords_PartialHypothesesReachTheEnd()
		{
			yield return FollowAlong("07_repeat.wav");
		}

		private IEnumerator FollowAlong(string fileName)
		{
			RecognitionTestData.Result result = new RecognitionTestData.Result();
			yield return RecognitionTestData.RecognizeInRealTime(_recognizer, fileName, BARN_SENTENCE, result);

			Assert.That(result.FollowAlongProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8),
				result + " partials: " + string.Join(" | ", result.PartialNewSpeech));
		}

		[Test]
		public void Events_SpeechBeginsBeforeItEnds_AndFinalComesLast()
		{
			RecognitionTestData.Result result = Recognize("01_full_sentence.wav", BARN_SENTENCE);

			int begins = result.Events.IndexOf(SpeechEventArgs.SpeechEventType.SpeechBegins);
			int ends = result.Events.IndexOf(SpeechEventArgs.SpeechEventType.SpeechEnds);

			Assert.That(begins, Is.GreaterThanOrEqualTo(0), "no SpeechBegins");
			Assert.That(ends, Is.GreaterThan(begins), "no SpeechEnds after SpeechBegins");
			Assert.That(result.Events.Last(), Is.EqualTo(SpeechEventArgs.SpeechEventType.FinalHypothesisFound));
			Assert.That(result.Events.Count(e => e == SpeechEventArgs.SpeechEventType.FinalHypothesisFound), Is.EqualTo(1));
		}

		#endregion

		#region FSG from file vs from memory

		/// <summary>
		/// PS_UNITY_USE_FSG_FILE switches ListenFor to write the FSG to a file and have sphinxbase parse it.
		/// Builds use the in memory parser. Both must give the same results for the same FSG.
		/// </summary>
		[TestCase("01_full_sentence.wav")]
		[TestCase("03_wrong_word.wav")]
		[TestCase("04_wrong_sentence.wav")]
		[TestCase("08_slow_reading.wav")]
		public void FsgFromFile_And_FsgFromMemory_HearTheSame(string fileName)
		{
			// ListenFor adds every word the FSG uses to the dictionary
			string[] words = _recognizer.ListenFor(BARN_SENTENCE, 0);
			Decoder decoder = _recognizer.DecoderForTesting;
			string fsg = BasicFSGRecognizer.BuildFsg(words, 0, 0.5, word => decoder.LookUpWord(word) != null);

			string path = RecognitionTestData.TempFilePath(".fsg");
			System.IO.File.WriteAllText(path, fsg);

			int weight = InitModelPaths.DefaultLanguageModelWeight;
			Assert.That(_recognizer.AddFSGModel(FsgModel.CreateFromFile(path, _logMath, weight), "fsgFromFile"), "from file");
			string fromFile = RecognitionTestData.RecognizeWithSearch(_recognizer, fileName, "fsgFromFile").FinalHypothesis;

			// a second new decoder, so the first decode's noise normalization (CMN) doesn't change what the second one hears
			_recognizer.stopRecognizing();
			_recognizer = RecognitionTestData.CreateRecognizer();
			_recognizer.ListenFor(BARN_SENTENCE, 0);
			Assert.That(_recognizer.AddFSGModel(FsgModel.CreatefromString(fsg, _logMath, weight), "fsgFromMemory"), "from memory");
			string fromMemory = RecognitionTestData.RecognizeWithSearch(_recognizer, fileName, "fsgFromMemory").FinalHypothesis;

			Assert.That(fromMemory, Is.EqualTo(fromFile));
		}

		#endregion
	}
}
