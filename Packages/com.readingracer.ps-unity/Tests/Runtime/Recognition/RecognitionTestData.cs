/*
 * Copyright (c) 2026 Reading Racer Technology Foundation
 *
 * This file is part of ReadingRacerTechnologyFoundation/PocketSphinxForUnity
 *
 * SPDX-License-Identifier: BSD-2-Clause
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
using System.Text;
using NUnit.Framework;
using Rrtf.Sphinx;
using UnityEngine;

namespace Rrtf.Tests
{
	/// <summary>
	/// Finds the model data the same way a game does (InitModelPaths), loads the test recordings,
	/// and plays recordings into a recognizer the same way the mic does.
	/// </summary>
	internal static class RecognitionTestData
	{
		public const int SAMPLE_RATE = 16000;

		/// <summary>
		/// samples per chunk fed to the decoder. 32ms, about what the mic gives per frame
		/// </summary>
		public const int CHUNK_SIZE = 512;

		/// <summary>
		/// Android copies the models out of the apk first, which can take a while on slow devices
		/// </summary>
		public const float MODEL_PATHS_TIMEOUT_SECONDS = 120;

#if UNITY_EDITOR
		public static string PackageRoot
		{
			get
			{
				UnityEditor.PackageManager.PackageInfo info =
					UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BasicFSGRecognizer).Assembly);
				return info != null ? info.resolvedPath : Path.GetFullPath("Packages/com.readingracer.ps-unity");
			}
		}
#endif

		#region setup

		/// <summary>
		/// Sets up the model paths like a game does, and waits for them.
		/// In the editor they are set when play mode starts. In players InitModelPaths has to Start, and on Android it extracts the models from the apk.
		/// </summary>
		public static IEnumerator WaitForModelPaths()
		{
			if (!InitModelPaths.ArePathsFixed && UnityEngine.Object.FindAnyObjectByType<InitModelPaths>() == null)
				new GameObject("InitModelPaths (test)").AddComponent<InitModelPaths>();

			float start = Time.realtimeSinceStartup;
			while (!InitModelPaths.ArePathsFixed)
			{
				if (Time.realtimeSinceStartup - start > MODEL_PATHS_TIMEOUT_SECONDS)
					Assert.Fail($"InitModelPaths didn't finish within {MODEL_PATHS_TIMEOUT_SECONDS} seconds");
				yield return null;
			}
		}

		/// <summary>
		/// Marks the test inconclusive instead of failing when the models aren't in StreamingAssets.
		/// Call after WaitForModelPaths.
		/// </summary>
		public static void RequireModelData()
		{
			if (!File.Exists(InitModelPaths.DictionaryPath) || !Directory.Exists(InitModelPaths.AccousticModelFolder))
				Assert.Ignore("Model data not found at " + InitModelPaths.ModelFolder + ". Run the ps-unity setup so the models are copied to StreamingAssets.");
		}

		/// <summary>
		/// The same settings as the samples' CreateConfig, using the acoustic model InitModelPaths picked
		/// </summary>
		/// <param name="configure">extra SpeechConfig settings, applied last</param>
		public static SpeechConfig CreateConfig(Action<SpeechConfig.Builder> configure = null)
		{
			RequireModelData();

			SpeechConfig.Builder builder = new SpeechConfig.Builder()
				.SetDictionary(InitModelPaths.DictionaryPath)
				.SetAcousticModel(InitModelPaths.AccousticModelFolder)
				.SetFloat("-vad_threshold", 2.0f)
				.SetBoolean("-remove_silence", true)
				.SetFloat("-fillprob", 1e-3f);
			configure?.Invoke(builder);
			return builder.Build();
		}

		/// <summary>
		/// Creates a recognizer that never starts the mic. Audio only comes from SpeechRecognizer.ProcessAudio
		/// </summary>
		/// <param name="configure">extra SpeechConfig settings, applied last</param>
		public static BasicFSGRecognizer CreateRecognizer(Action<SpeechConfig.Builder> configure = null)
		{
			BasicFSGRecognizer recognizer = new BasicFSGRecognizer(InitModelPaths.DefaultLanguageModelWeight, CreateConfig(configure));
			recognizer.DisableMicrophoneForTesting();
			return recognizer;
		}

		/// <summary>
		/// Writes a temporary file that works on every platform and returns its path
		/// </summary>
		public static string WriteTempFile(string extension, string contents)
		{
			string path = TempFilePath(extension);
			File.WriteAllText(path, contents);
			return path;
		}

		public static void DestroyWorker()
		{
			GameObject worker = GameObject.Find(SpeechRecognizer.WORKER_NAME);
			if (worker != null)
				UnityEngine.Object.DestroyImmediate(worker);
		}

		/// <summary>
		/// A path for a temporary file that works on every platform
		/// </summary>
		public static string TempFilePath(string extension)
		{
			return Path.Combine(Application.temporaryCachePath, "ps-unity-test-" + Guid.NewGuid().ToString("N") + extension);
		}

		#endregion

		#region recordings

		/// <summary>
		/// Loads a 16khz 16 bit mono PCM wav that TestRecordings copied into Resources
		/// </summary>
		public static short[] LoadWav(string fileName)
		{
			string resource = TestRecordings.RESOURCES_FOLDER + "/" + Path.GetFileNameWithoutExtension(fileName);
			TextAsset asset = Resources.Load<TextAsset>(resource);
			Assert.That(asset, Is.Not.Null, $"missing recording Resources/{resource}. TestRecordings copies Tests/Audio there before the tests run");

			byte[] bytes = asset.bytes;
			Resources.UnloadAsset(asset);

			Assert.That(Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("RIFF"), fileName);
			Assert.That(Encoding.ASCII.GetString(bytes, 8, 4), Is.EqualTo("WAVE"), fileName);

			int position = 12;
			bool hasFormat = false;
			while (position + 8 <= bytes.Length)
			{
				string id = Encoding.ASCII.GetString(bytes, position, 4);
				int size = BitConverter.ToInt32(bytes, position + 4);
				int data = position + 8;

				if (id == "fmt ")
				{
					Assert.That(BitConverter.ToInt16(bytes, data), Is.EqualTo(1), fileName + " must be PCM");
					Assert.That(BitConverter.ToInt16(bytes, data + 2), Is.EqualTo(1), fileName + " must be mono");
					Assert.That(BitConverter.ToInt32(bytes, data + 4), Is.EqualTo(SAMPLE_RATE), fileName + " must be 16khz");
					Assert.That(BitConverter.ToInt16(bytes, data + 14), Is.EqualTo(16), fileName + " must be 16 bit");
					hasFormat = true;
				}
				else if (id == "data")
				{
					Assert.That(hasFormat, fileName + " has no fmt chunk before its data");
					size = Math.Min(size, bytes.Length - data);
					short[] samples = new short[size / 2];
					Buffer.BlockCopy(bytes, data, samples, 0, samples.Length * 2);
					return samples;
				}

				position = data + size + (size & 1);
			}

			Assert.Fail(fileName + " has no data chunk");
			return null;
		}

		#endregion

		#region recognizing

		/// <summary>
		/// What the recognizer heard while a recording was played into it
		/// </summary>
		public class Result
		{
			public string[] SearchWords = new string[0];
			public string FinalHypothesis = "";
			public readonly List<string> PartialNewSpeech = new List<string>();
			public readonly List<SpeechEventArgs.SpeechEventType> Events = new List<SpeechEventArgs.SpeechEventType>();

			public string[] FinalWords => Hypothesis.SplitThisString(FinalHypothesis ?? "");

			/// <summary>
			/// How far through SearchWords the final hypothesis got, reading in order from startIndex.
			/// Words that aren't the next expected word (distractors, START_ words, other words) are passed over.
			/// </summary>
			/// <param name="skippedIndexes">search words that count as read even if they weren't heard</param>
			public int ProgressFrom(int startIndex, params int[] skippedIndexes) => Progress(SearchWords, startIndex, FinalWords, skippedIndexes);

			/// <summary>
			/// The same, but following along with partial hypotheses like the FollowAlong sample does
			/// </summary>
			public int FollowAlongProgressFrom(int startIndex, params int[] skippedIndexes) =>
				Progress(SearchWords, startIndex, PartialNewSpeech.SelectMany(speech => Hypothesis.SplitThisString(speech)).ToArray(), skippedIndexes);

			public override string ToString() => $"heard \"{FinalHypothesis}\" listening for \"{string.Join(" ", SearchWords)}\"";

			internal void Handle(SpeechRecognizer sender, SpeechEventArgs e)
			{
				Events.Add(e.EventType);
				if (e.EventType == SpeechEventArgs.SpeechEventType.PartialHypothesisFound)
					PartialNewSpeech.Add(e.Hyp.NewSpeech);
				else if (e.EventType == SpeechEventArgs.SpeechEventType.FinalHypothesisFound)
					FinalHypothesis = e.Hyp.FullHypothesis ?? "";
			}
		}

		/// <summary>
		/// The second THE in "The dog ran to the big red barn." Short words said quickly between others are often missed
		/// by the recognizer, so the tests reading this sentence don't require it.
		/// </summary>
		public const int BARN_SECOND_THE = 4;

		/// <summary>
		/// The first THE in "The dog ran to the big red barn." The stop-midway recording loses it, so that test doesn't require it.
		/// </summary>
		public const int BARN_FIRST_THE = 0;

		/// <param name="skippedIndexes">search words that count as read even if they weren't heard</param>
		public static int Progress(string[] searchWords, int startIndex, IEnumerable<string> heard, params int[] skippedIndexes)
		{
			int SkipOver(int i)
			{
				while (Array.IndexOf(skippedIndexes, i) >= 0)
					i++;
				return i;
			}

			int index = SkipOver(startIndex);
			foreach (string word in heard)
			{
				if (index < searchWords.Length && word == searchWords[index])
					index = SkipOver(index + 1);
			}
			return index;
		}

		/// <summary>
		/// Listens for sentence while playing a whole recording into the recognizer at once
		/// </summary>
		public static Result Recognize(BasicFSGRecognizer recognizer, string fileName, string sentence,
			int startIndex = 0, double forgiveness = 0.5, bool isCloze = false)
		{
			short[] samples = LoadWav(fileName);
			Result result = new Result();
			result.SearchWords = recognizer.ListenFor(sentence, InitModelPaths.DefaultLanguageModelWeight, startIndex, forgiveness, isCloze);
			Assert.That(result.SearchWords, Is.Not.Null, "ListenFor failed");

			recognizer.SpeechChanged += result.Handle;
			try
			{
				recognizer.EnableMicAndRecognize();
				Assert.That(recognizer.IsListening, "recognizer didn't start listening");
				Feed(samples, 0, samples.Length);
			}
			finally
			{
				recognizer.stopRecognizing();
				recognizer.SpeechChanged -= result.Handle;
			}

			return result;
		}

		/// <summary>
		/// Plays a whole recording into a search that was already added
		/// </summary>
		public static Result RecognizeWithSearch(SpeechRecognizer recognizer, string fileName, string searchName)
		{
			short[] samples = LoadWav(fileName);
			Result result = new Result();

			recognizer.SpeechChanged += result.Handle;
			try
			{
				recognizer.StartRecognizing(searchName);
				Assert.That(recognizer.IsListening, "recognizer didn't start listening");
				Feed(samples, 0, samples.Length);
			}
			finally
			{
				recognizer.stopRecognizing();
				recognizer.SpeechChanged -= result.Handle;
			}

			return result;
		}

		/// <summary>
		/// Listens for sentence while playing a recording in real time, a frame at a time, like the mic does.
		/// Partial hypotheses depend on wall clock time, so following along needs this.
		/// </summary>
		public static IEnumerator RecognizeInRealTime(BasicFSGRecognizer recognizer, string fileName, string sentence, Result result)
		{
			short[] samples = LoadWav(fileName);
			result.SearchWords = recognizer.ListenFor(sentence, InitModelPaths.DefaultLanguageModelWeight, 0, 0.5, false);
			Assert.That(result.SearchWords, Is.Not.Null, "ListenFor failed");

			recognizer.SpeechChanged += result.Handle;
			recognizer.EnableMicAndRecognize();
			Assert.That(recognizer.IsListening, "recognizer didn't start listening");

			float start = Time.realtimeSinceStartup;
			int fed = 0;
			while (fed < samples.Length)
			{
				int due = Math.Min(samples.Length, (int)((Time.realtimeSinceStartup - start) * SAMPLE_RATE));
				Feed(samples, fed, due - fed);
				fed = due;
				yield return null;
			}

			recognizer.stopRecognizing();
			recognizer.SpeechChanged -= result.Handle;
		}

		private static readonly short[] _chunk = new short[CHUNK_SIZE];

		private static void Feed(short[] samples, int offset, int count)
		{
			int end = offset + count;
			for (int i = offset; i < end; i += CHUNK_SIZE)
			{
				int n = Math.Min(CHUNK_SIZE, end - i);
				Array.Copy(samples, i, _chunk, 0, n);
				SpeechRecognizer.ProcessAudio(_chunk, n);
			}
		}

		#endregion
	}
}
