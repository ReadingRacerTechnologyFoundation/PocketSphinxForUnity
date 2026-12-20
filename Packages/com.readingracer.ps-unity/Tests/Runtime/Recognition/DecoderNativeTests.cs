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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rrtf.Sphinx;
using Rrtf.Sphinx.SphinxNative;
using UnityEngine;
using UnityEngine.TestTools;
using Decoder = Rrtf.Sphinx.Decoder;

namespace Rrtf.Tests
{
	/// <summary>
	/// Calls the rest of the native wrappers with real data: results after decoding (segments, n-best, frames),
	/// saving and loading dictionaries, and decoding a raw audio file through the C FILE helpers.
	/// Pointers and structs crossing into native code are where Mono and IL2CPP differ most.
	/// </summary>
	[Category("Native")]
	[PrebuildSetup(typeof(TestRecordings))]
	[PostBuildCleanup(typeof(TestRecordings))]
	public class DecoderNativeTests
	{
		private const string BARN_SENTENCE = "The dog ran to the big red barn.";

		private BasicFSGRecognizer _recognizer;

		[UnitySetUp]
		public IEnumerator SetUp()
		{
			yield return RecognitionTestData.WaitForModelPaths();

			// a new decoder every test: the decoder's noise normalization (CMN) carries over from one recording to the next,
			// so a shared decoder would make results depend on test order
			_recognizer = RecognitionTestData.CreateRecognizer();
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

		private ps_decoder_t Raw => _recognizer.DecoderForTesting.RawDecoder;

		#region after decoding

		[Test]
		public void FramesSearched_MatchTheRecordingLength()
		{
			short[] samples = RecognitionTestData.LoadWav("01_full_sentence.wav");
			RecognitionTestData.Recognize(_recognizer, "01_full_sentence.wav", BARN_SENTENCE);

			// 100 frames a second
			int maxFrames = samples.Length / 160 + 1;
			Assert.That(_recognizer.DecoderForTesting.NumberOfFramesSearched(), Is.InRange(1, maxFrames));
		}

		[Test]
		public void InSpeech_IsFalseAfterSilence()
		{
			RecognitionTestData.Recognize(_recognizer, "05_silence.wav", BARN_SENTENCE);

			Assert.That(_recognizer.DecoderForTesting.NewSpeechDetected(), Is.False);
		}

		[Test]
		public void Segmentation_ListsTheHypothesisWordsInOrder()
		{
			RecognitionTestData.Result result = RecognitionTestData.Recognize(_recognizer, "01_full_sentence.wav", BARN_SENTENCE);

			List<string> words = new List<string>();
			int lastStart = -1;
			ps_seg_t segment = PS_Segmentation.ps_seg_iter(Raw);
			Assert.That(segment.IsNull(), Is.False, "no segmentation");

			for (int i = 0; !segment.IsNull(); i++)
			{
				Assert.That(i, Is.LessThan(1000), "segmentation never ended");

				string word = PS_Segmentation.ps_seg_word(segment);
				int start = 0, end = 0;
				PS_Segmentation.ps_seg_frames(segment, ref start, ref end);
				int acoustic = 0, language = 0, backoff = 0;
				PS_Segmentation.ps_seg_prob(segment, ref acoustic, ref language, ref backoff);

				Assert.That(end, Is.GreaterThanOrEqualTo(start), word);
				Assert.That(start, Is.GreaterThanOrEqualTo(lastStart), word);
				lastStart = start;

				if (!IsFiller(word))
					words.Add(WithoutAlternateMarker(word));

				// pocketsphinx advances the iterator in place and returns the same pointer, then frees it and returns NULL at the end
				segment = PS_Segmentation.ps_seg_next(segment);
			}

			Assert.That(words, Is.EqualTo(result.FinalWords), result.ToString());
		}

		/// <summary>
		/// Uses a short phrase and recording: n-best first builds the lattice, and pocketsphinx's FSG lattice builder
		/// (fsg_search_lattice) slows down sharply as the grammar and recording grow. The full barn sentence took minutes.
		/// </summary>
		[Test]
		public void NBest_StartsWithAHypothesis()
		{
			// 06_start_index.wav is just "big red barn"
			RecognitionTestData.Recognize(_recognizer, "06_start_index.wav", "Big red barn.");

			ps_nbest_t nbest = PS_nbest.ps_nbest(Raw);
			Assert.That(nbest.IsNull(), Is.False, "no n-best list");

			List<string> hypotheses = new List<string>();
			for (int i = 0; i < 5; i++)
			{
				nbest = PS_nbest.ps_nbest_next(nbest);
				if (nbest.IsNull())
					break;

				int score = 0;
				hypotheses.Add(PS_nbest.ps_nbest_hyp(nbest, ref score));

				ps_seg_t segment = PS_nbest.ps_nbest_seg(nbest);
				if (!segment.IsNull())
					PS_Segmentation.ps_seg_free(segment);
			}
			if (!nbest.IsNull())
				PS_nbest.ps_nbest_free(nbest);

			Assert.That(hypotheses, Is.Not.Empty);
			Assert.That(hypotheses[0], Is.Not.Null.And.Not.Empty);
		}

		[Test]
		public void Probability_CanBeRead()
		{
			RecognitionTestData.Recognize(_recognizer, "01_full_sentence.wav", BARN_SENTENCE);

			Assert.DoesNotThrow(() => PocketSphinx.ps_get_prob(Raw));
		}

		#endregion

		#region decoder state

		[Test]
		public void Config_IsTheOneTheDecoderWasMadeWith()
		{
			cmd_ln_t config = PocketSphinx.ps_get_config(Raw);

			Assert.That(config.IsNull(), Is.False);
			Assert.That(SB_CmdLn.cmd_ln_str_r(config, "-hmm"), Is.EqualTo(InitModelPaths.AccousticModelFolder));
			Assert.That(SB_CmdLn.cmd_ln_str_r(config, "-dict"), Is.EqualTo(InitModelPaths.DictionaryPath));
		}

		[Test]
		public void FeatureExtraction_Exists()
		{
			Assert.That(PocketSphinx.ps_get_fe(Raw).IsNull(), Is.False, "fe");
			Assert.That(PocketSphinx.ps_get_feat(Raw).IsNull(), Is.False, "feat");
		}

		[Test]
		public void StartStream_Succeeds()
		{
			Assert.That(PocketSphinx.ps_start_stream(Raw), Is.True);
		}

		[Test]
		public void GetSearchModel_OfTheWrongKind_IsNull()
		{
			_recognizer.ListenFor(BARN_SENTENCE, 0);
			Assert.That(_recognizer.AddKeyphrase("BIG RED BARN", "kwsOnly"), Is.True);

			Assert.That(PS_Search.ps_get_lm(Raw, "DefaultFsgListenFor").IsNull(), Is.True, "an FSG search has no language model");
			Assert.That(PS_Search.ps_get_fsg(Raw, "kwsOnly").IsNull(), Is.True, "a keyphrase search has no FSG");
		}

		#endregion

		#region dictionaries

		[Test]
		public void SavedDictionary_LoadsIntoAnotherDecoder()
		{
			Decoder saver = new Decoder(RecognitionTestData.CreateConfig());
			Assert.That(saver.AddWord("PICCOLO"), Is.True);
			string path = RecognitionTestData.TempFilePath(".dic");
			Assert.That(saver.SaveDictionaryToFile(path), Is.True);
			Assert.That(File.ReadAllText(path), Does.Contain("PICCOLO"));

			Decoder loader = new Decoder(RecognitionTestData.CreateConfig());
			Assert.That(loader.LookUpWord("PICCOLO"), Is.Null);
			Assert.That(loader.LoadNewDictionary(path), Is.True);
			Assert.That(loader.LookUpWord("PICCOLO"), Is.Not.Null);
			Assert.That(loader.LookUpWord("DOG"), Is.Not.Null);
		}

		[Test]
		public void LoadNewDictionary_WithFillerDictionary()
		{
			Decoder decoder = new Decoder(RecognitionTestData.CreateConfig());
			string filler = Path.Combine(InitModelPaths.AccousticModelFolder, "noisedict");

			Assert.That(decoder.LoadNewDictionary(InitModelPaths.DictionaryPath, filler), Is.True);
			Assert.That(decoder.LookUpWord("DOG"), Is.Not.Null);
		}

		[Test]
		public void Reinitialize_Decoder_KeepsTheDictionary()
		{
			Decoder decoder = new Decoder(RecognitionTestData.CreateConfig());

			Assert.That(decoder.Reinitialize(RecognitionTestData.CreateConfig()), Is.True);
			Assert.That(decoder.LookUpWord("DOG"), Is.EqualTo("D AO G"));
		}

		#endregion

		#region raw files and C FILE helpers

		[Test]
		public void DecodeRaw_FromACFile_HearsTheSentence()
		{
			short[] samples = RecognitionTestData.LoadWav("01_full_sentence.wav");
			string path = WriteRawFile(samples);
			string[] words = _recognizer.ListenFor(BARN_SENTENCE, 0);
			Assert.That(PS_Search.ps_set_search(Raw, "DefaultFsgListenFor"), Is.True);

			FILE file = CFile.fopen_rbMode(path);
			Assert.That(file.IsNull(), Is.False, "fopen failed");
			try
			{
				Assert.That(PocketSphinx.ps_decode_raw(Raw, file, -1), Is.EqualTo(samples.Length));
			}
			finally
			{
				Assert.That(CFile.fclose_easy(file), Is.EqualTo(0), "fclose failed");
			}

			int score = 0;
			string hypothesis = PocketSphinx.ps_get_hyp(Raw, ref score) ?? "";
			Assert.That(RecognitionTestData.Progress(words, 0, Hypothesis.SplitThisString(hypothesis), RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), hypothesis);
		}

		[Test]
		public void DecodeRawEasy_FromAPath_HearsTheSentence()
		{
			short[] samples = RecognitionTestData.LoadWav("01_full_sentence.wav");
			string path = WriteRawFile(samples);
			string[] words = _recognizer.ListenFor(BARN_SENTENCE, 0);
			Assert.That(PS_Search.ps_set_search(Raw, "DefaultFsgListenFor"), Is.True);

			Assert.That(PocketSphinx.ps_decode_raw_easy(Raw, path, -1), Is.EqualTo(samples.Length));

			int score = 0;
			string hypothesis = PocketSphinx.ps_get_hyp(Raw, ref score) ?? "";
			Assert.That(RecognitionTestData.Progress(words, 0, Hypothesis.SplitThisString(hypothesis), RecognitionTestData.BARN_SECOND_THE), Is.EqualTo(8), hypothesis);
		}

		[Test]
		public void CFile_ReadsTheFileToTheEnd()
		{
			short[] samples = RecognitionTestData.LoadWav("01_full_sentence.wav");
			FILE file = CFile.fopen_rbMode(WriteRawFile(samples));
			Assert.That(file.IsNull(), Is.False, "fopen failed");

			short[] buffer = new short[1000];
			GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
			try
			{
				Assert.That(CFile.fread_easy(handle.AddrOfPinnedObject(), sizeof(short), buffer.Length, file), Is.EqualTo(buffer.Length));
				Assert.That(buffer, Is.EqualTo(samples.Take(buffer.Length).ToArray()));
				Assert.That(CFile.feof_easy(file), Is.EqualTo(0), "end of file too early");

				int total = buffer.Length;
				int read;
				while ((read = CFile.fread_easy(handle.AddrOfPinnedObject(), sizeof(short), buffer.Length, file)) > 0)
					total += read;

				Assert.That(total, Is.EqualTo(samples.Length));
				Assert.That(CFile.feof_easy(file), Is.Not.EqualTo(0), "not at the end of the file");
			}
			finally
			{
				handle.Free();
				CFile.fclose_easy(file);
			}
		}

		[Test]
		public void CFile_MissingFile_IsReported()
		{
			LogAssert.Expect(LogType.Error, new Regex("fopen_rbMode failed"));

			Assert.That(CFile.fopen_rbMode(RecognitionTestData.TempFilePath(".raw")).IsNull(), Is.True);
		}

		#endregion

		private static string WriteRawFile(short[] samples)
		{
			byte[] bytes = new byte[samples.Length * sizeof(short)];
			Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
			string path = RecognitionTestData.TempFilePath(".raw");
			File.WriteAllBytes(path, bytes);
			return path;
		}

		/// <summary>
		/// silence, sentence start and end, and noise words
		/// </summary>
		private static bool IsFiller(string word)
		{
			return string.IsNullOrEmpty(word) || word[0] == '<' || word[0] == '[' || word[0] == '+' || word == "(NULL)";
		}

		/// <summary>
		/// segments name the pronunciation used, like THE(2)
		/// </summary>
		private static string WithoutAlternateMarker(string word)
		{
			int paren = word.IndexOf('(');
			return paren > 0 ? word.Substring(0, paren) : word;
		}
	}
}
