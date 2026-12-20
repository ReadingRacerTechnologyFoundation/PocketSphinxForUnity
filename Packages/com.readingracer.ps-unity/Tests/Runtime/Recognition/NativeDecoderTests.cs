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
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rrtf.Sphinx;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Calls into the native pocketsphinx libraries with the real model data, without any audio.
	/// Catches a missing or broken native plugin, a wrong P/Invoke signature, or FSGs and words the decoder rejects.
	/// </summary>
	[Category("Native")]
	public class NativeDecoderTests
	{
		private Decoder _decoder;
		private BasicFSGRecognizer _recognizer;
		private LogMath _logMath;

		/// <summary>
		/// Loading the models is slow, so it's done once for the fixture, on the first test
		/// </summary>
		[UnitySetUp]
		public IEnumerator SetUp()
		{
			yield return RecognitionTestData.WaitForModelPaths();

			if (_recognizer == null)
			{
				_recognizer = RecognitionTestData.CreateRecognizer();
				_decoder = new Decoder(RecognitionTestData.CreateConfig());
				_logMath = new LogMath();
			}
		}

		[OneTimeTearDown]
		public void OneTimeTearDown()
		{
			RecognitionTestData.DestroyWorker();
			SpeechRecognizer.UseMicrophone = true;
		}

		#region model paths

		[Test]
		public void ModelPaths_PointAtTheModelFiles()
		{
			Assert.That(File.Exists(InitModelPaths.DictionaryPath), InitModelPaths.DictionaryPath);
			Assert.That(File.Exists(Path.Combine(InitModelPaths.AccousticModelFolder, "mdef")), InitModelPaths.AccousticModelFolder);
		}

		/// <summary>
		/// Android can't read files inside the apk, so InitModelPaths copies the models out to the cache folder
		/// </summary>
		[Test]
		[UnityPlatform(RuntimePlatform.Android)]
		public void ModelPaths_Android_AreCopiedOutOfTheApk()
		{
			Assert.That(InitModelPaths.ModelFolder, Does.StartWith(Application.temporaryCachePath));
			Assert.That(File.Exists(InitModelPaths.DictionaryPath), InitModelPaths.DictionaryPath);
			Assert.That(new FileInfo(InitModelPaths.DictionaryPath).Length, Is.GreaterThan(0), "dictionary copied empty");
			Assert.That(File.Exists(Path.Combine(InitModelPaths.AccousticModelFolder, "mdef")), InitModelPaths.AccousticModelFolder);
		}

		#endregion

		#region Decoder

		[Test]
		public void Decoder_LoadsTheModels()
		{
			Assert.That(_decoder.RawDecoder.IsNull(), Is.False);
		}

		[Test]
		public void LookUpWord_WordInTheDictionary_ReturnsItsPhones()
		{
			Assert.That(_decoder.LookUpWord("DOG"), Is.EqualTo("D AO G"));
		}

		[Test]
		public void LookUpWord_WordNotInTheDictionary_ReturnsNull()
		{
			Assert.That(_decoder.LookUpWord("PICCOLO"), Is.Null);
		}

		[Test]
		public void AddWord_WithoutPhones_UsesLetterToSound()
		{
			Assert.That(_decoder.AddWord("ZORBIX"), Is.True);
			Assert.That(_decoder.LookUpWord("ZORBIX"), Is.Not.Null.And.Not.Empty);
		}

		[Test]
		public void AddWord_WithPhones_UsesThosePhones()
		{
			Assert.That(_decoder.AddWord("ZEEBO", "Z IY B OW"), Is.True);
			Assert.That(_decoder.LookUpWord("ZEEBO"), Is.EqualTo("Z IY B OW"));
		}

		[Test]
		public void AddWord_UnknownPhone_IsRejected()
		{
			Assert.That(_decoder.AddWord("ZEEBOP", "Z IY QQ"), Is.False);
			Assert.That(_decoder.LookUpWord("ZEEBOP"), Is.Null);
		}

		[TestCase("THE DOG", "THE DOG RAN", "RAN")]
		[TestCase("THE DOG", "THE CAT RAN", "CAT RAN")]
		[TestCase("THE", "THE", "")]
		[TestCase("", "THE DOG", "THE DOG")]
		[TestCase("THE DOG RAN", "THE DOG", "")]
		public void SpeechAfterDivergencePoint(string lastHypothesis, string newHypothesis, string expected)
		{
			Assert.That(_decoder.SpeechAfterDivergencePoint(lastHypothesis, newHypothesis), Is.EqualTo(expected));
		}

		#endregion

		#region FsgModel

		[Test]
		public void FsgModel_FromString_And_FromFile_BothLoad()
		{
			string fsg = BasicFSGRecognizer.BuildFsg(new[] { "THE", "DOG", "RAN" }, 0, 0.5, word => false);

			Assert.That(FsgModel.CreatefromString(fsg, _logMath, 1).RawModel.IsNull(), Is.False, "from string");
			Assert.That(FsgModel.CreateFromFile(WriteTempFile(fsg), _logMath, 1).RawModel.IsNull(), Is.False, "from file");
		}

		[Test]
		public void FsgModel_FromString_WithoutFinalNewline_DoesNotThrow()
		{
			string fsg = BasicFSGRecognizer.BuildFsg(new[] { "THE", "DOG", "RAN" }, 0, 0.5, word => false).TrimEnd('\n');

			FsgModel model = null;
			Assert.DoesNotThrow(() => model = FsgModel.CreatefromString(fsg, _logMath, 1));
			Assert.That(model.RawModel.IsNull(), Is.False);
		}

		[Test]
		public void FsgModel_Cloze_FromString_And_FromFile_BothLoad()
		{
			string fsg = BasicFSGRecognizer.BuildClozeFsg(new[] { "DOG", "CAT", "RED" }, 0.5);

			Assert.That(FsgModel.CreatefromString(fsg, _logMath, 1).RawModel.IsNull(), Is.False, "from string");
			Assert.That(FsgModel.CreateFromFile(WriteTempFile(fsg), _logMath, 1).RawModel.IsNull(), Is.False, "from file");
		}

		#endregion

		#region ListenFor

		[TestCase("The dog ran to the big red barn.")]
		[TestCase("Dog")]
		[TestCase("A")]
		[TestCase("I like to eat green apples.")]
		[TestCase("There were 25 kids in 1999.")]
		[TestCase("Piccolo the cat sat.")]
		[TestCase("Zorbix and Quibble went to Xanadu.")]
		[TestCase("Hello & goodbye")]
		public void ListenFor_SetsUpTheSearch(string sentence)
		{
			string[] words = _recognizer.ListenFor(sentence, 0);

			Assert.That(words, Is.EqualTo(BasicFSGRecognizer.TextToWords(sentence)));
			_recognizer.EnableMicAndRecognize();
			Assert.That(_recognizer.IsListening, Is.True);
			_recognizer.stopRecognizing();
		}

		/// <summary>
		/// NOT SUPPORTED: words that mix letters and digits. toPhoneme throws, and ListenFor passes the exception on.
		/// </summary>
		[Test]
		public void ListenFor_MixedLettersAndDigits_Throws()
		{
			LogAssert.ignoreFailingMessages = true; //toPhoneme logs errors before throwing. reset after each test
			Assert.That(() => _recognizer.ListenFor("My MP3 player", 0), Throws.Exception);
			Assert.That(_recognizer.IsListening, Is.False);
		}

		/// <summary>
		/// A sentence with no words can't make an FSG. ListenFor should report it and return null
		/// rather than build a search with startIndex -1.
		/// </summary>
		[TestCase(null)]
		[TestCase("")]
		[TestCase("   ")]
		[TestCase("& — ... !? \"\" ()")]
		public void ListenFor_SentenceWithNoWords_ReturnsNull(string sentence)
		{
			LogAssert.Expect(LogType.Error, new Regex("no words"));

			Assert.That(_recognizer.ListenFor(sentence, 0), Is.Null);
			Assert.That(_recognizer.IsListening, Is.False);

			// the recognizer still works afterwards
			Assert.That(_recognizer.ListenFor("The dog ran.", 0), Is.EqualTo(new[] { "THE", "DOG", "RAN" }));
		}

		[TestCase(-5)]
		[TestCase(99)]
		public void ListenFor_StartIndexOutOfRange_IsClamped(int startIndex)
		{
			Assert.That(_recognizer.ListenFor("The dog ran.", startIndex), Is.Not.Null);
			Assert.That(_recognizer.WordIndex, Is.InRange(0, 2));
		}

		[Test]
		public void ListenFor_Cloze_SetsUpTheSearch()
		{
			string[] words = _recognizer.ListenFor("dog barn red cat", 0, 0, 0.5, true);

			Assert.That(words, Is.EqualTo(new[] { "DOG", "BARN", "RED", "CAT" }));
		}

		[Test]
		public void ListenFor_AddsUnknownWords_AndTheirDistractors()
		{
			_recognizer.ListenFor("Piccolo the cat sat.", 0);
			Decoder decoder = _recognizer.DecoderForTesting;

			Assert.That(decoder.LookUpWord("PICCOLO"), Is.Not.Null, "PICCOLO");
			foreach (string distractor in new[]
			{
				BasicFSGRecognizer.calculateNonsenseWord("PICCOLO"),
				BasicFSGRecognizer.calculateSemiWord("PICCOLO"),
				BasicFSGRecognizer.calculateMaybeYesWord("PICCOLO"),
				BasicFSGRecognizer.calculateMaybeYesNewVowelsWord("PICCOLO")
			})
			{
				Assert.That(decoder.LookUpWord(distractor), Is.Not.Null, distractor);
			}
		}

		/// <summary>
		/// PICCOLO is not in the dictionary and has enough phonemes for calculated START_ and END_ words.
		/// KNOWN BEHAVIOR, kept on purpose: the calculated START_ pronunciation starts with "START_PICCOLO\t",
		/// which ps_add_word rejects, so only END_PICCOLO is added. See startWordCalculatePronunciation.
		/// If this test starts failing, recognition of unknown long words has changed: recheck clip 10.
		/// </summary>
		[Test]
		public void ListenFor_UnknownLongWord_GetsEndWordButNotCalculatedStartWord()
		{
			string[] words = _recognizer.ListenFor("Piccolo the cat sat.", 0);
			Decoder decoder = _recognizer.DecoderForTesting;

			Assert.That(decoder.LookUpWord("START_PICCOLO"), Is.Null, "START_PICCOLO");
			Assert.That(decoder.LookUpWord("END_PICCOLO"), Is.Not.Null, "END_PICCOLO");

			string fsg = BasicFSGRecognizer.BuildFsg(words, 0, 0.5, word => decoder.LookUpWord(word) != null);
			Assert.That(fsg, Does.Not.Contain(" START_PICCOLO\n"));
		}

		#endregion

		#region SpeechRecognizer

		/// <summary>
		/// The constructor reuses a GameObject named like the worker. It must check that object for the worker component
		/// </summary>
		[Test]
		public void Constructor_ObjectNamedLikeTheWorkerWithoutAWorker_DoesNotThrow()
		{
			RecognitionTestData.DestroyWorker();
			GameObject impostor = new GameObject(SpeechRecognizer.WORKER_NAME);
			try
			{
				BasicFSGRecognizer recognizer = null;
				Assert.DoesNotThrow(() => recognizer = RecognitionTestData.CreateRecognizer());
				Assert.That(recognizer.ListenFor("The dog ran.", 0), Is.Not.Null);
				recognizer.EnableMicAndRecognize();
				Assert.That(recognizer.IsListening, Is.True);
				recognizer.stopRecognizing();
			}
			finally
			{
				Object.DestroyImmediate(impostor);
				RecognitionTestData.DestroyWorker();
				// the fixture's recognizer shares the static worker, so give it a fresh one
				_recognizer = RecognitionTestData.CreateRecognizer();
			}
		}

		#endregion

		private static string WriteTempFile(string contents)
		{
			string path = RecognitionTestData.TempFilePath(".fsg");
			File.WriteAllText(path, contents);
			return path;
		}
	}
}
