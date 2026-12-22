/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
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

using UnityEngine;
using System;

/**
 * Speech Recognizer is a Unity PocketSphinx framework for speech recognition.
 * To use create a SpeechRecognizer using a SpeechConfig made by SpeechConfig.Builder.
 * To Recieve events from it pass functions to SpeechChanged. This is a delegate function of type
 * SpeechEventHandler. SpeechEventArgs will contain the hypothesis (if any) and the eventType.
 *
 * Add any number of searches then start them with startListening. Only one search can be active at a time.
 *
 * RecognitionWorker manages listening to the DEFAULT microphone. It is not reccomended you start/stop the mic while
 * using SpeechRecognizer. Do not touch the worker in the unity scene.
 *
 * Feel free to inherit from SpeechRecognizer for more complex behavior. Make sure to override OnSpeechChanged.
 * Created by Rodrigo Cano 10/2/2014
 **/
namespace Rrtf.Sphinx
{
    using System.IO;
    using SphinxNative;

	/// <summary>
	/// Speech config. A finished set of PocketSphinx options used to create a SpeechRecognizer or Decoder.
	/// Create one with SpeechConfig.Builder:
	/// <code>
	/// SpeechConfig config = new SpeechConfig.Builder()
	///     .SetDictionary(InitModelPaths.DictionaryPath)
	///     .SetAcousticModel(InitModelPaths.AccousticModelFolder)
	///     .Build();
	/// </code>
	/// The native config is freed by the finalizer once nothing uses this object. Decoders keep their own
	/// reference to it, so a config can be dropped as soon as the recognizer is created, and one config
	/// can be used by several recognizers. Avoid creating a recognizer from a shared config while another
	/// recognizer using that config is being garbage collected.
	/// </summary>
	public sealed class SpeechConfig
	{
		//The native config. Only use it while this object is still referenced (see GC.KeepAlive),
		//otherwise the finalizer can free it while native code is using it.
		internal readonly cmd_ln_t Config;

		private SpeechConfig(cmd_ln_t config)
		{
			this.Config = config;
		}

		~SpeechConfig()
		{
			//frees only this object's reference. Decoders made with this config keep their own.
			if(!Config.IsNull())
				SB_CmdLn.cmd_ln_free_r(Config);
		}

		/// <summary>
		/// Builds a SpeechConfig. Call the setters, then Build. Each builder builds one SpeechConfig;
		/// using it after Build throws. A builder is not thread safe, use it from one thread.
		/// A builder that is never built frees its native config in its finalizer.
		/// </summary>
		public sealed class Builder
		{
			private cmd_ln_t currentConfig;

			/// <summary>
			/// Starts a config with PocketSphinx's default settings
			/// </summary>
			public Builder() : this(SB_CmdLn.cmd_ln_init())
			{
			}

			private Builder(cmd_ln_t config)
			{
				this.currentConfig = config;
			}

			~Builder()
			{
				//only frees a config that was never built. Build hands it to the SpeechConfig.
				if(!currentConfig.IsNull())
					SB_CmdLn.cmd_ln_free_r(currentConfig);
			}

			/// <summary>
			/// Starts a config with the settings in a PocketSphinx config file. Can call other setters after this.
			/// </summary>
			/// <param name="path">The file Path.</param>
			/// <exception cref="ArgumentException">the file could not be read or parsed</exception>
			public static Builder FromFile(string path)
			{
				cmd_ln_t config = SB_CmdLn.cmd_ln_parse_file_r(cmd_ln_t.CreateNull(),
				                                               PocketSphinx.ps_argugments(),
				                                               path, false);
				if(config.IsNull())
					throw new ArgumentException("Could not read the PocketSphinx config file: " + path, nameof(path));

				return new Builder(config);
			}

			/// <summary>
			/// Creates the SpeechConfig with the current settings. Can only be called once per builder.
			/// </summary>
			/// <returns>The config with the current settings.</returns>
			/// <exception cref="InvalidOperationException">Build was already called</exception>
			public SpeechConfig Build()
			{
				ThrowIfBuilt();
				SpeechConfig config = new SpeechConfig(currentConfig);
				currentConfig = cmd_ln_t.CreateNull();
				return config;
			}

			/// <summary>
			/// Sets the acoustic model (hmm).
			/// </summary>
			/// <param name="modelPath">hmm Model folder path.</param>
			public Builder SetAcousticModel(string modelPath)
			{
				ThrowIfBuilt();
				if(!System.IO.Directory.Exists(modelPath))
				{
					Debug.LogError("ERROR: Acoustic Model folder does not exist: " + modelPath);
					return this;
				}
				Debug.Log("ps-unity using am model: " + modelPath);
				SB_CmdLn.cmd_ln_set_str_r (currentConfig, "-hmm", modelPath);
				return this;
			}

			/// <summary>
			/// Sets the Dictionary.
			/// </summary>
			/// <param name="dicPath">path to the dict file</param>
			public Builder SetDictionary(string dicPath)
			{
				ThrowIfBuilt();
				if(!System.IO.File.Exists(dicPath))
				{
					Debug.LogError("ERROR: dict file does not exist: " + dicPath);
					return this;
				}
				Debug.Log("ps-unity using dictionary Path: " + dicPath);
				SB_CmdLn.cmd_ln_set_str_r (currentConfig, "-dict", dicPath);
				return this;
			}

			/// <summary>
			/// Sets the sample rate.
			/// </summary>
			/// <param name="rate">AKA frequency</param>
			public Builder SetSampleRate(int rate)
			{
				ThrowIfBuilt();
				if(rate < 1)
				{
					Debug.LogError("ERROR: Attempting to set a samplerate less than 1");
					return this;
				}
				//-samprate is a float option. Setting it as an int writes into the wrong part of sphinxbase's value union
				SB_CmdLn.cmd_ln_set_float_r(currentConfig,"-samprate",rate);
				return this;
			}

			/// <summary>
			/// Creates the raw log in the folder of the Applications persistant data path.
			/// Does nothing on mobile.
			/// </summary>
			/// <param name="folderName">Folder name.</param>
			public Builder CreateRawLog(string folderName)
			{
				ThrowIfBuilt();
				#if UNITY_IOS || UNITY_ANDROID || UNITY_WP8
				Debug.Log("Cannot create raw file on mobile");
				#else

				string path = Application.persistentDataPath + "/" + folderName + "/";
				if(!System.IO.Directory.Exists(path))
					System.IO.Directory.CreateDirectory(path);

				Debug.Log("Writing raw to " + path);

				SB_CmdLn.cmd_ln_set_str_r(currentConfig,"-rawlogdir",path);
				#endif
				return this;
			}

			/// <summary>
			/// Creates the log file. Outputs in debug its location.
			/// Does nothing on mobile.
			/// </summary>
			public Builder CreateLogFile()
			{
				ThrowIfBuilt();
				#if UNITY_IOS || UNITY_ANDROID || UNITY_WP8
				Debug.Log("Cannot create log file on mobile");
				#else

				Debug.Log("ps setting up ps logs");
				string path = Path.Combine(Application.persistentDataPath,"SphinxLogs");
				if(!System.IO.Directory.Exists(path))
					System.IO.Directory.CreateDirectory(path);

				path = Path.Combine(path, $"Sphinx_{DateTime.Now:yyyyMMdd_HHmmss}.log");

				Debug.Log("Writing PocketSphinx logs to " + path);

				SB_CmdLn.cmd_ln_set_str_r(currentConfig,"-logfn",path);
				#endif
				return this;
			}

			/// <summary>
			/// Sets the keyword threshold. Make it very small to easily allow words through
			/// such as 1e-60.
			/// </summary>
			/// <param name="threshold">Threshold. Should be less than less than 1 but greater than zero</param>
			public Builder SetKeywordThreshold(float threshold)
			{
				ThrowIfBuilt();
				if(threshold < 0 || threshold > 1)
				{
					Debug.LogError("threshhold must be in range [0,1]. Normally very small. set ignored");
					return this;
				}
				SB_CmdLn.cmd_ln_set_float_r(currentConfig,"-kws_threshold",threshold);
				return this;
			}

			/// <summary>
			/// Sets a boolean value. ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING.
			/// </summary>
			/// <param name="key">Key.</param>
			/// <param name="value">value <c>true</c> value.</param>
			public Builder SetBoolean(string key, bool value)
			{
				ThrowIfBuilt();
				SB_CmdLn.cmd_ln_set_boolean(currentConfig,key,value);
				return this;
			}

			/// <summary>
			/// Sets an int value. ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING.
			/// </summary>
			/// <param name="key">Key.</param>
			/// <param name="value">Value.</param>
			public Builder SetInteger(string key, int value)
			{
				ThrowIfBuilt();
				SB_CmdLn.cmd_ln_set_int_r(currentConfig,key,value);
				return this;
			}

			/// <summary>
			/// Sets a float value. ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING.
			/// </summary>
			/// <param name="key">Key.</param>
			/// <param name="value">Value.</param>
			public Builder SetFloat(string key, float value)
			{
				ThrowIfBuilt();
				SB_CmdLn.cmd_ln_set_float_r(currentConfig,key,value);
				return this;
			}

			/// <summary>
			/// Sets the a string value. ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING.
			/// </summary>
			/// <param name="key">Key.</param>
			/// <param name="value">Value.</param>
			public Builder SetString(string key, string value)
			{
				ThrowIfBuilt();
				SB_CmdLn.cmd_ln_set_str_r(currentConfig,key,value);
				return this;
			}

			private void ThrowIfBuilt()
			{
				if(currentConfig.IsNull())
					throw new InvalidOperationException("This SpeechConfig.Builder was already built. Create a new builder for another config.");
			}
		}

		/// <summary>
		/// Gets the sample rate of this speech config
		/// </summary>
		/// <returns>The sample rate. AKA frequency</returns>
		public int GetSampleRate()
		{
			int rate = (int)SB_CmdLn.cmd_ln_float_r (Config, "-samprate");
			GC.KeepAlive(this);
			return rate;
		}

		/// <summary>
		/// ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING. THIS WILL CRASH THINGS.
		/// Gets the boolean value associated with the key.
		/// </summary>
		/// <returns><c>true</c>, if boolean was gotten, <c>false</c> otherwise.</returns>
		/// <param name="key">Key.</param>
		public bool GetBoolean(string key)
		{
			bool value = SB_CmdLn.cmd_ln_bool_r(Config, key);
			GC.KeepAlive(this);
			return value;
		}

		/// <summary>
		/// ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING. THIS WILL CRASH THINGS.
		/// Gets the integer associated with the key.
		/// </summary>
		/// <returns>The integer.</returns>
		/// <param name="key">Key.</param>
		public int GetInteger(string key)
		{
			int value = Convert.ToInt32(SB_CmdLn.cmd_ln_int_r(Config,key));
			GC.KeepAlive(this);
			return value;
		}

		/// <summary>
		/// ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING. THIS WILL CRASH THINGS.
		/// Gets the float associated with the key.
		/// </summary>
		/// <returns>The float.</returns>
		/// <param name="key">Key.</param>
		public float GetFloat(string key)
		{
			float value = (float)SB_CmdLn.cmd_ln_float_r(Config,key);
			GC.KeepAlive(this);
			return value;
		}

		/// <summary>
		/// ONLY USE THIS IF YOU KNOW WHAT YOU ARE DOING. THIS WILL CRASH THINGS.
		/// Gets the string associated with the key.
		/// </summary>
		/// <returns>The string.</returns>
		/// <param name="key">Key.</param>
		public string GetString(string key)
		{
			string value = SB_CmdLn.cmd_ln_str_r(Config,key);
			GC.KeepAlive(this);
			return value;
		}
	}
}
