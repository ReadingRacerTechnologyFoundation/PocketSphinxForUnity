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
using System.Collections;
using System.IO;
using NUnit.Framework;
using Rrtf.Sphinx;
using Rrtf.Sphinx.SphinxNative;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rrtf.Tests
{
	/// <summary>
	/// Builds configs and reads every value back. Strings, ints, floats and bools each cross into native code differently,
	/// and C's long is 32 bits on Windows but 64 bits on Mac, iOS and Android, so these round trips catch platform specific marshaling bugs.
	/// </summary>
	[Category("Native")]
	public class SpeechConfigTests
	{
		[UnitySetUp]
		public IEnumerator SetUp()
		{
			yield return RecognitionTestData.WaitForModelPaths();
		}

		[Test]
		public void SampleRate_DefaultsTo16000()
		{
			Assert.That(new SpeechConfig.Builder().Build().GetSampleRate(), Is.EqualTo(16000));
		}

		[Test]
		public void SampleRate_RoundTrips()
		{
			Assert.That(new SpeechConfig.Builder().SetSampleRate(8000).Build().GetSampleRate(), Is.EqualTo(8000));
		}

		[Test]
		public void String_RoundTrips()
		{
			Assert.That(new SpeechConfig.Builder().SetString("-rawlogdir", "some/folder").Build().GetString("-rawlogdir"), Is.EqualTo("some/folder"));
		}

		[Test]
		public void ModelPaths_RoundTrip()
		{
			RecognitionTestData.RequireModelData();
			SpeechConfig config = new SpeechConfig.Builder()
				.SetDictionary(InitModelPaths.DictionaryPath)
				.SetAcousticModel(InitModelPaths.AccousticModelFolder)
				.Build();

			Assert.That(config.GetString("-dict"), Is.EqualTo(InitModelPaths.DictionaryPath));
			Assert.That(config.GetString("-hmm"), Is.EqualTo(InitModelPaths.AccousticModelFolder));
		}

		[TestCase(12345)]
		[TestCase(0)]
		[TestCase(-7)]
		[TestCase(int.MaxValue)]
		public void Integer_RoundTrips(int value)
		{
			Assert.That(new SpeechConfig.Builder().SetInteger("-maxwpf", value).Build().GetInteger("-maxwpf"), Is.EqualTo(value));
		}

		[TestCase(2.5f)]
		[TestCase(0.0f)]
		[TestCase(-1.25f)]
		[TestCase(1e-20f)]
		public void Float_RoundTrips(float value)
		{
			Assert.That(new SpeechConfig.Builder().SetFloat("-vad_threshold", value).Build().GetFloat("-vad_threshold"), Is.EqualTo(value).Within(System.Math.Abs(value) * 1e-6f));
		}

		[TestCase("-remove_silence", true)]
		[TestCase("-remove_silence", false)]
		[TestCase("-bestpath", true)]
		[TestCase("-bestpath", false)]
		public void Boolean_RoundTrips(string key, bool value)
		{
			Assert.That(new SpeechConfig.Builder().SetBoolean(key, value).Build().GetBoolean(key), Is.EqualTo(value));
		}

		[Test]
		public void KeywordThreshold_RoundTrips()
		{
			Assert.That(new SpeechConfig.Builder().SetKeywordThreshold(1e-20f).Build().GetFloat("-kws_threshold"), Is.EqualTo(1e-20f).Within(1e-26f));
		}

		[Test]
		public void Builders_AreIndependent()
		{
			SpeechConfig first = new SpeechConfig.Builder().SetInteger("-maxwpf", 12345).Build();
			SpeechConfig second = new SpeechConfig.Builder().Build();

			Assert.That(first.GetInteger("-maxwpf"), Is.EqualTo(12345));
			Assert.That(second.GetInteger("-maxwpf"), Is.Not.EqualTo(12345));
		}

		[Test]
		public void Build_CanOnlyBeCalledOnce()
		{
			SpeechConfig.Builder builder = new SpeechConfig.Builder();
			builder.Build();

			Assert.That(() => builder.Build(), Throws.InvalidOperationException);
			Assert.That(() => builder.SetInteger("-maxwpf", 1), Throws.InvalidOperationException);
		}

		/// <summary>
		/// Configs and unbuilt builders are freed by their finalizers. Collecting them must not crash,
		/// and a config must stay readable after the builder that made it is collected.
		/// </summary>
		[Test]
		public void Finalizers_FreeConfigsSafely()
		{
			new SpeechConfig.Builder().SetInteger("-maxwpf", 1);
			new SpeechConfig.Builder().Build();
			SpeechConfig kept = new SpeechConfig.Builder().SetInteger("-maxwpf", 42).Build();

			System.GC.Collect();
			System.GC.WaitForPendingFinalizers();

			Assert.That(kept.GetInteger("-maxwpf"), Is.EqualTo(42));
		}

		[Test]
		public void FromFile_ReadsTheFile()
		{
			string path = RecognitionTestData.WriteTempFile(".cfg", "-vad_threshold 3.5\n-maxwpf 7\n-bestpath no\n");

			SpeechConfig config = SpeechConfig.Builder.FromFile(path).Build();

			Assert.That(config.GetFloat("-vad_threshold"), Is.EqualTo(3.5f).Within(1e-6f));
			Assert.That(config.GetInteger("-maxwpf"), Is.EqualTo(7));
			Assert.That(config.GetBoolean("-bestpath"), Is.False);
		}

		[Test]
		public void ParseArguments_ReadsTheArguments()
		{
			// like a C main's argv, the first entry is the program name and is skipped
			string[] arguments = { "pocketsphinx", "-samprate", "8000", "-maxwpf", "9" };
			cmd_ln_t config = SB_CmdLn.cmd_ln_parse_r(cmd_ln_t.CreateNull(), PocketSphinx.ps_argugments(), arguments.Length, arguments, false);

			Assert.That(config.IsNull(), Is.False);
			Assert.That(SB_CmdLn.cmd_ln_float_r(config, "-samprate"), Is.EqualTo(8000.0));
			Assert.That(SB_CmdLn.cmd_ln_int_r(config, "-maxwpf"), Is.EqualTo(9));
			Assert.That(SB_CmdLn.cmd_ln_free_r(config), Is.GreaterThanOrEqualTo(0));
		}

		/// <summary>
		/// default_search_args_easy only fills in -hmm, -lm and -dict when they are unset and the old hub4/cmu07a model layout exists.
		/// Our models don't use that layout, so it must keep what was set.
		/// </summary>
		[Test]
		public void DefaultSearchArgs_KeepsModelsAlreadySet()
		{
			RecognitionTestData.RequireModelData();
			cmd_ln_t config = SB_CmdLn.cmd_ln_init();
			SB_CmdLn.cmd_ln_set_str_r(config, "-hmm", InitModelPaths.AccousticModelFolder);
			SB_CmdLn.cmd_ln_set_str_r(config, "-dict", InitModelPaths.DictionaryPath);
			SB_CmdLn.default_search_args_easy(InitModelPaths.ModelFolder, config);

			Assert.That(SB_CmdLn.cmd_ln_str_r(config, "-hmm"), Is.EqualTo(InitModelPaths.AccousticModelFolder));
			Assert.That(SB_CmdLn.cmd_ln_str_r(config, "-dict"), Is.EqualTo(InitModelPaths.DictionaryPath));
			SB_CmdLn.cmd_ln_free_r(config);
		}

		[Test]
		public void PrintHelp_WritesTheHelpToAFile()
		{
			string path = RecognitionTestData.WriteTempFile(".txt", "");

			Assert.That(SB_CmdLn.cmd_ln_print_help_easy(SB_CmdLn.cmd_ln_init(), path, PocketSphinx.ps_argugments()), Is.GreaterThanOrEqualTo(0));
			Assert.That(File.ReadAllText(path), Does.Contain("-hmm"));
		}

		/// <summary>
		/// The first call makes the folder. It must also set -rawlogdir, not stop there.
		/// </summary>
		[Test]
		[UnityPlatform(exclude = new[] { RuntimePlatform.Android, RuntimePlatform.IPhonePlayer })]
		public void CreateRawLog_SetsTheRawLogFolder()
		{
			string folder = "ps-unity-test-" + System.Guid.NewGuid().ToString("N");
			string path = Application.persistentDataPath + "/" + folder + "/";
			try
			{
				Assert.That(new SpeechConfig.Builder().CreateRawLog(folder).Build().GetString("-rawlogdir"), Is.EqualTo(path));
			}
			finally
			{
				if (Directory.Exists(path))
					Directory.Delete(path, true);
			}
		}
	}
}
