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
			SpeechConfig.ResetSettings();
		}

		[TearDown]
		public void TearDown()
		{
			SpeechConfig.ResetSettings();
		}

		[Test]
		public void SampleRate_DefaultsTo16000()
		{
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetSampleRate(), Is.EqualTo(16000));
		}

		[Test]
		public void SampleRate_RoundTrips()
		{
			SpeechConfig.SetSampleRate(8000);
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetSampleRate(), Is.EqualTo(8000));
		}

		[Test]
		public void String_RoundTrips()
		{
			SpeechConfig.SetString("-rawlogdir", "some/folder");
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetString("-rawlogdir"), Is.EqualTo("some/folder"));
		}

		[Test]
		public void ModelPaths_RoundTrip()
		{
			RecognitionTestData.RequireModelData();
			SpeechConfig.SetDictionary(InitModelPaths.DictionaryPath);
			SpeechConfig.SetAcousticModel(InitModelPaths.AccousticModelFolder);
			SpeechConfig config = SpeechConfig.GenerateConfigWithCurrentSettings();

			Assert.That(config.GetString("-dict"), Is.EqualTo(InitModelPaths.DictionaryPath));
			Assert.That(config.GetString("-hmm"), Is.EqualTo(InitModelPaths.AccousticModelFolder));
		}

		[TestCase(12345)]
		[TestCase(0)]
		[TestCase(-7)]
		[TestCase(int.MaxValue)]
		public void Integer_RoundTrips(int value)
		{
			SpeechConfig.SetInteger("-maxwpf", value);
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetInteger("-maxwpf"), Is.EqualTo(value));
		}

		[TestCase(2.5f)]
		[TestCase(0.0f)]
		[TestCase(-1.25f)]
		[TestCase(1e-20f)]
		public void Float_RoundTrips(float value)
		{
			SpeechConfig.SetFloat("-vad_threshold", value);
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetFloat("-vad_threshold"), Is.EqualTo(value).Within(System.Math.Abs(value) * 1e-6f));
		}

		[TestCase("-remove_silence", true)]
		[TestCase("-remove_silence", false)]
		[TestCase("-bestpath", true)]
		[TestCase("-bestpath", false)]
		public void Boolean_RoundTrips(string key, bool value)
		{
			SpeechConfig.SetBoolean(key, value);
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetBoolean(key), Is.EqualTo(value));
		}

		[Test]
		public void KeywordThreshold_RoundTrips()
		{
			SpeechConfig.SetKeywordThreshold(1e-20f);
			Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetFloat("-kws_threshold"), Is.EqualTo(1e-20f).Within(1e-26f));
		}

		[Test]
		public void GenerateConfig_StartsTheNextConfigFresh()
		{
			SpeechConfig.SetInteger("-maxwpf", 12345);
			SpeechConfig first = SpeechConfig.GenerateConfigWithCurrentSettings();
			SpeechConfig second = SpeechConfig.GenerateConfigWithCurrentSettings();

			Assert.That(first.GetInteger("-maxwpf"), Is.EqualTo(12345));
			Assert.That(second.GetInteger("-maxwpf"), Is.Not.EqualTo(12345));
		}

		[Test]
		public void UseFileSettings_ReadsTheFile()
		{
			string path = RecognitionTestData.WriteTempFile(".cfg", "-vad_threshold 3.5\n-maxwpf 7\n-bestpath no\n");

			SpeechConfig.UseFileSettings(path);
			SpeechConfig config = SpeechConfig.GenerateConfigWithCurrentSettings();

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
				SpeechConfig.CreateRawLog(folder);
				Assert.That(SpeechConfig.GenerateConfigWithCurrentSettings().GetString("-rawlogdir"), Is.EqualTo(path));
			}
			finally
			{
				if (Directory.Exists(path))
					Directory.Delete(path, true);
			}
		}
	}
}
