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
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rrtf.Sphinx;
using Rrtf.Sphinx.SphinxNative;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Creating recognizers, their shared worker, every kind of search they can add, and what happens when they're misused.
	/// </summary>
	[Category("Native")]
	[PrebuildSetup(typeof(TestRecordings))]
	[PostBuildCleanup(typeof(TestRecordings))]
	public class SpeechRecognizerTests
	{
		private const string BARN_SENTENCE = "The dog ran to the big red barn.";

		private BasicFSGRecognizer _recognizer;

		[UnitySetUp]
		public IEnumerator SetUp()
		{
			yield return RecognitionTestData.WaitForModelPaths();

			// a new decoder every test: the decoder's noise normalization (CMN) carries over from one recording to the next,
			// so a shared decoder would make results depend on test order.
			// keyword spotting only hears anything with a low threshold
			_recognizer = RecognitionTestData.CreateRecognizer(() => SpeechConfig.SetKeywordThreshold(1e-20f));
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

		#region construction

		[Test]
		public void NewRecognizer_IsReadyButNotListening()
		{
			Assert.That(_recognizer.DecoderForTesting.RawDecoder.IsNull(), Is.False, "no decoder");
			Assert.That(_recognizer.IsListening, Is.False);
			Assert.That(GameObject.Find(SpeechRecognizer.WORKER_NAME), Is.Not.Null, "no worker");
		}

		[Test]
		public void Recognizers_ShareOneWorker()
		{
			RecognitionTestData.CreateRecognizer();
			RecognitionTestData.CreateRecognizer();

			int workers = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == SpeechRecognizer.WORKER_NAME);
			Assert.That(workers, Is.EqualTo(1));
		}

		[Test]
		public void TwoRecognizers_ListeningAtOnce_BothHearTheRecording()
		{
			BasicFSGRecognizer other = RecognitionTestData.CreateRecognizer();
			RecognitionTestData.Result first = new RecognitionTestData.Result();
			RecognitionTestData.Result second = new RecognitionTestData.Result();
			short[] samples = RecognitionTestData.LoadWav("01_full_sentence.wav");

			first.SearchWords = _recognizer.ListenFor(BARN_SENTENCE, 0);
			second.SearchWords = other.ListenFor(BARN_SENTENCE, 0);
			_recognizer.SpeechChanged += first.Handle;
			other.SpeechChanged += second.Handle;
			try
			{
				_recognizer.EnableMicAndRecognize();
				other.EnableMicAndRecognize();
				SpeechRecognizer.ProcessAudio(samples, samples.Length);
			}
			finally
			{
				_recognizer.stopRecognizing();
				other.stopRecognizing();
				_recognizer.SpeechChanged -= first.Handle;
				other.SpeechChanged -= second.Handle;
			}

			Assert.That(first.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), "first " + first);
			Assert.That(second.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), "second " + second);
		}

		[Test]
		public void Reinitialize_KeepsWorking()
		{
			Assert.That(_recognizer.Reinitialize(RecognitionTestData.CreateConfig(() => SpeechConfig.SetKeywordThreshold(1e-20f))), Is.True);

			RecognitionTestData.Result result = RecognitionTestData.Recognize(_recognizer, "01_full_sentence.wav", BARN_SENTENCE);
			Assert.That(result.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), result.ToString());
		}

		/// <summary>
		/// The mic records at 16000, so any other sample rate is rejected before a decoder is made
		/// </summary>
		[Test]
		public void Constructor_WrongSampleRate_Throws()
		{
			Assert.That(() => RecognitionTestData.CreateRecognizer(() => SpeechConfig.SetSampleRate(8000)), Throws.ArgumentException);
		}

		[Test]
		public void Reinitialize_WrongSampleRate_ReturnsFalseAndKeepsWorking()
		{
			LogAssert.Expect(LogType.Error, new Regex("sample rate"));
			Assert.That(_recognizer.Reinitialize(RecognitionTestData.CreateConfig(() => SpeechConfig.SetSampleRate(8000))), Is.False);

			RecognitionTestData.Result result = RecognitionTestData.Recognize(_recognizer, "01_full_sentence.wav", BARN_SENTENCE);
			Assert.That(result.ProgressFrom(0, RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), result.ToString());
		}

		#endregion

		#region searches

		[Test]
		public void Keyphrase_IsSpotted()
		{
			Assert.That(_recognizer.AddKeyphrase("BIG RED BARN", "keyphrase"), Is.True);

			Assert.That(RecognitionTestData.RecognizeWithSearch(_recognizer, "01_full_sentence.wav", "keyphrase").FinalHypothesis,
				Does.Contain("BIG RED BARN"));
			Assert.That(RecognitionTestData.RecognizeWithSearch(_recognizer, "04_wrong_sentence.wav", "keyphrase").FinalHypothesis,
				Does.Not.Contain("BIG RED BARN"));
		}

		[Test]
		public void KeywordFile_IsSpotted()
		{
			string path = RecognitionTestData.WriteTempFile(".kws", "BIG RED BARN /1e-20/\nQUICK FOX /1e-20/\n");
			Assert.That(_recognizer.AddKWSFile(path, "keywordFile"), Is.True);

			Assert.That(RecognitionTestData.RecognizeWithSearch(_recognizer, "01_full_sentence.wav", "keywordFile").FinalHypothesis,
				Does.Contain("BIG RED BARN"));
			Assert.That(RecognitionTestData.RecognizeWithSearch(_recognizer, "13_second_sentence.wav", "keywordFile").FinalHypothesis,
				Does.Contain("QUICK FOX"));
		}

		[Test]
		public void JsgfGrammar_HearsTheSentence()
		{
			string path = RecognitionTestData.WriteTempFile(".gram",
				"#JSGF V1.0;\ngrammar barn;\npublic <sentence> = THE DOG RAN TO THE BIG RED BARN | THE QUICK FOX JUMPED OVER THE FENCE;\n");
			Assert.That(_recognizer.AddJSGFModel(path, "jsgf"), Is.True);

			Assert.That(RecognitionTestData.RecognizeWithSearch(_recognizer, "01_full_sentence.wav", "jsgf").FinalHypothesis,
				Is.EqualTo("THE DOG RAN TO THE BIG RED BARN"));
		}

		[Test]
		public void Searches_AreListed_AndTheCurrentOneIsKnown()
		{
			_recognizer.ListenFor(BARN_SENTENCE, 0);
			Assert.That(_recognizer.AddKeyphrase("BIG RED BARN", "listed"), Is.True);
			ps_decoder_t raw = _recognizer.DecoderForTesting.RawDecoder;

			List<string> names = new List<string>();
			ps_search_iter_t iterator = PS_Search.ps_search_iter(raw);
			for (int i = 0; !iterator.IsNull() && i < 100; i++)
			{
				names.Add(PS_Search.ps_search_iter_val(iterator));
				iterator = PS_Search.ps_search_iter_next(iterator);
			}
			if (!iterator.IsNull())
				PS_Search.ps_search_iter_free(iterator);

			Assert.That(names, Does.Contain("listed").And.Contain("DefaultFsgListenFor"));

			_recognizer.EnableMicAndRecognize();
			Assert.That(_recognizer.CurrentSearch, Is.EqualTo("DefaultFsgListenFor"));
			Assert.That(PS_Search.ps_get_search(raw), Is.EqualTo("DefaultFsgListenFor"));
			Assert.That(PS_Search.ps_get_fsg(raw, "DefaultFsgListenFor").IsNull(), Is.False);
			Assert.That(PS_Search.ps_get_kws(raw, "listed"), Does.Contain("BIG RED BARN"));
		}

		[Test]
		public void RemoveSearch_RemovesIt_ButNotTheOneInUse()
		{
			Assert.That(_recognizer.AddKeyphrase("BIG RED BARN", "removable"), Is.True);
			Assert.That(_recognizer.RemoveSearch("removable"), Is.True);
			Assert.That(_recognizer.RemoveSearch("removable"), Is.False, "removed twice");

			_recognizer.ListenFor(BARN_SENTENCE, 0);
			_recognizer.EnableMicAndRecognize();
			_recognizer.stopRecognizing();
			Assert.That(_recognizer.RemoveSearch(_recognizer.CurrentSearch), Is.False, "removed the current search");
		}

		/// <summary>
		/// The package doesn't ship a language model, so these can only check that a missing file is reported instead of crashing
		/// </summary>
		[Test]
		public void NGramAndAllphone_MissingFile_ReturnFalse()
		{
			LogAssert.Expect(LogType.Error, new Regex("ps_set_lm_file failed"));
			Assert.That(_recognizer.AddNGrameModel("does/not/exist.lm", "ngram"), Is.False);

			LogAssert.Expect(LogType.Error, new Regex("ps_set_allphone_file failed"));
			Assert.That(_recognizer.AddAllphone("does/not/exist.lm", "allphone"), Is.False);
		}

		#endregion

		#region misuse

		[Test]
		public void StartRecognizing_SearchThatDoesNotExist_DoesNotListen()
		{
			LogAssert.Expect(LogType.Error, new Regex("search that does not exist"));
			_recognizer.StartRecognizing("no such search");

			Assert.That(_recognizer.IsListening, Is.False);
		}

		/// <summary>
		/// Starting twice with the same search (a double tap) keeps listening instead of toggling off
		/// </summary>
		[Test]
		public void StartRecognizing_TwiceWithTheSameSearch_KeepsListening()
		{
			_recognizer.ListenFor(BARN_SENTENCE, 0);
			_recognizer.EnableMicAndRecognize();
			_recognizer.EnableMicAndRecognize();

			Assert.That(_recognizer.IsListening, Is.True);
			_recognizer.stopRecognizing();
		}

		[Test]
		public void StopRecognizing_WhenNotListening_DoesNothing()
		{
			Assert.DoesNotThrow(() => _recognizer.stopRecognizing());
			Assert.That(_recognizer.IsListening, Is.False);
		}

		[Test]
		public void ListenFor_WhileListening_StopsTheOldSearchFirst()
		{
			_recognizer.ListenFor(BARN_SENTENCE, 0);
			_recognizer.EnableMicAndRecognize();

			Assert.That(_recognizer.ListenFor("The quick fox jumped over the fence.", 0), Is.Not.Null);
			Assert.That(_recognizer.IsListening, Is.False);
		}

		#endregion
	}
}
