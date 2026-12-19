/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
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
// Which TTS implementation this file compiles. Exactly one (or none) is defined.
//  TTS_ANDROID - Android device: UnityTextToSpeech.java through AndroidJavaObject
//  TTS_IOS     - iOS device: ttsViewController.mm (AVSpeechSynthesizer)
//  TTS_MAC     - Mac Editor or Mac build: MacSpeechSynthesizer.cs (AVSpeechSynthesizer)
//  TTS_WINDOWS - Windows Editor or Windows build: WindowsSpeechSynthesizer.cs (Windows.Media.SpeechSynthesis via RrtfTTS.dll)
#if UNITY_ANDROID && !UNITY_EDITOR
#define TTS_ANDROID
#elif UNITY_IOS && !UNITY_EDITOR
#define TTS_IOS
#elif UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
#define TTS_MAC
#elif UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
#define TTS_WINDOWS
#endif
using UnityEngine;
using System;
using System.Collections.Generic;
#if TTS_IOS
using System.Runtime.InteropServices;
#endif

namespace Rrtf
{
	//this class can only be attached to the TTS gameobject prefab
	//Make sure this is set high on the script order
	public class TTS : MonoBehaviour
	{

		public static bool IsSpeaking { get; private set; }
		public static bool IsMuted { get; set; }

		public static bool IsLoggingTTS;

		[Tooltip("Log TTS Msgs for debugging")]
		[SerializeField]
		private bool _isLoggingTTS = false;

		private const string DONE_MSG = "DONE";
		private const string BEGIN_MSG = "BEGIN";
		//pronunciation dictionary
		private static Dictionary<string, string> dict = null;

		[SerializeField, Tooltip("Resource Path to a pronounciation dictionary")]
		private string _dictionaryPath = "";

		private static string _lastLoadedDictPath = string.Empty;

		/// <summary>For tests: the Resources path Awake loads the dictionary from. Set it before Awake.</summary>
		internal string DictionaryPath
		{
			get { return _dictionaryPath; }
			set { _dictionaryPath = value; }
		}

#if TTS_ANDROID || TTS_IOS
	private const string UTTERANCE_STATE_CHANGED_METHOD_NAME = "UtteranceStateChanged";
#endif

#if TTS_ANDROID
	private static AndroidJavaObject javaTTSObj;

	private const float ANDROID_SPEECH_RATE = .8f;


	private void SetSpeechRate(float speechRate)
	{
		javaTTSObj.Call("setSpeechRate",speechRate);
	}
#elif TTS_IOS
	[DllImport("__Internal")]
	private static extern void TextToSpeech(string text);
	
	[DllImport("__Internal")]
	private static extern void initTTS(float speechRate, string gameObjectName, string functionName);
	
	private static bool isTTSInitialized;
	private const float IOS_SPEECH_RATE = 0.04f;
	
	static TTS()
	{
		isTTSInitialized = false;
	}
#elif TTS_MAC
		private const float MAC_SPEECH_RATE = 0.435f; //same rate iOS uses

		//Update runs even when Time.timeScale is 0, so pausing the game does not freeze IsSpeaking
		private void Update()
		{
			if (IsSpeaking && !MacSpeechSynthesizer.IsSpeaking)
			{
				IsSpeaking = false;
			}
		}

		private void OnDestroy()
		{
			MacSpeechSynthesizer.Stop();
			IsSpeaking = false;
		}
#elif TTS_WINDOWS
		//Update runs even when Time.timeScale is 0, so pausing the game does not freeze IsSpeaking
		private void Update()
		{
			if (IsSpeaking && !WindowsSpeechSynthesizer.IsSpeaking)
			{
				IsSpeaking = false;
			}
		}

		private void OnDestroy()
		{
			WindowsSpeechSynthesizer.Stop();
			IsSpeaking = false;
		}
#endif
		// Use this for initialization
		void Awake()
		{
			IsSpeaking = false;
			IsMuted = false;
			IsLoggingTTS = _isLoggingTTS;


#if TTS_ANDROID
		javaTTSObj = new AndroidJavaObject("com.seashells.unitytts.UnityTextToSpeech",gameObject.name,
		                                   UTTERANCE_STATE_CHANGED_METHOD_NAME);

		SetSpeechRate(ANDROID_SPEECH_RATE);
#elif TTS_IOS
		if(isTTSInitialized) return;
		
		initTTS(IOS_SPEECH_RATE,gameObject.name,UTTERANCE_STATE_CHANGED_METHOD_NAME);
		
		isTTSInitialized = true;
#elif TTS_MAC
			MacSpeechSynthesizer.Rate = MAC_SPEECH_RATE;
			MacSpeechSynthesizer.Init();
#elif TTS_WINDOWS
			WindowsSpeechSynthesizer.Init();
#endif

			if (dict == null || _lastLoadedDictPath != _dictionaryPath) LoadPronunciationDictionary(_dictionaryPath);
		}

		/// <summary>
		/// Loads the pronunciation dictionary from a TextAsset at resourcePath (relative to a Resources folder,
		/// without the extension). An empty path loads an empty dictionary.
		/// </summary>
		internal static void LoadPronunciationDictionary(string resourcePath)
		{
			resourcePath = resourcePath ?? string.Empty;
			_lastLoadedDictPath = resourcePath;

			if (resourcePath.Length == 0)
			{
				dict = new Dictionary<string, string>();
				return;
			}

			TextAsset textAsset = Resources.Load<TextAsset>(resourcePath);
			if (textAsset == null)
			{
				Debug.LogWarning($"TTS Pronunciation dictionary failed to load: add a Resources/{resourcePath}.txt file");
				dict = new Dictionary<string, string>();
				return;
			}

			dict = ParsePronunciationDictionary(textAsset.text);
		}

		/// <summary>
		/// Parses dictionary text: one "WORD pronunciation" entry per line. Words are uppercased; the
		/// pronunciation keeps its case. Blank lines are skipped; malformed and duplicate lines are
		/// skipped with a warning.
		/// </summary>
		internal static Dictionary<string, string> ParsePronunciationDictionary(string text)
		{
			string[] lines = (text ?? string.Empty).Split('\n');
			var result = new Dictionary<string, string>(lines.Length);

			foreach (string rawLine in lines)
			{
				string line = rawLine.Trim(); //also removes the \r of Windows line endings
				if (line.Length == 0) continue;

				string[] parts = line.Split((char[])null, 2);
				if (parts.Length != 2)
				{
					Debug.LogWarning("Line: --" + line + "-- contained no pronunciation");
					continue;
				}

				string word = parts[0].ToUpper(); //we only cap the word. the pronunciation is case dependent
				string pronunciation = parts[1].Trim();

				if (result.ContainsKey(word))
				{
					Debug.LogWarning("Pronunciation Dictionary contains multiple pronunciations for --" + word + "-- skipping extra pronunciations");
					continue;
				}

				result.Add(word, pronunciation);
			}

			return result;
		}

		/// <summary>For tests: replaces the dictionary. null returns TTS to its state before any Awake.</summary>
		internal static void SetDictionary(Dictionary<string, string> dictionary)
		{
			dict = dictionary;
			_lastLoadedDictPath = string.Empty;
		}

		public static string GetPronuciation(string word)
		{
			if (dict == null)
				throw new InvalidOperationException("TTS: a TTS component must Awake before TTS.GetPronuciation or TTS.Speak is called");

			string output;
			dict.TryGetValue(word, out output);

			if (string.IsNullOrEmpty(output)) return string.Empty;

			return output;
		}

		/// <summary>
		/// Speaks the sentence. Tokenizes the sentence so that the TTS dictionary will be used on it
		/// </summary>
		/// <param name="sentence">Sentence.</param>
		public static void SpeakSentence(string sentence)
		{
			string text = BuildSentence(sentence);
			if (text == null) return;

			TTS.Speak(text);
		}

		/// <summary>
		/// The text SpeakSentence passes to Speak: each word replaced by its pronunciation, or lowercased.
		/// Null if nothing should be spoken (muted or empty).
		/// </summary>
		internal static string BuildSentence(string sentence)
		{
			if (IsMuted || string.IsNullOrEmpty(sentence)) return null;

			string[] words = Rrtf.BasicFSGRecognizer.TextToWords(sentence);
			System.Text.StringBuilder sb = new System.Text.StringBuilder(sentence.Length);

			string txt;
			foreach (string word in words)
			{
				txt = TTS.GetPronuciation(word);
				if (string.IsNullOrEmpty(txt))
					txt = word.ToLower();

				sb.Append(txt).Append(' ');
			}

			return sb.ToString();
		}

		/// <summary>
		/// Speak the specified textToSpeak. Works best with single words. If using multiple words use SpeakSentence
		/// </summary>
		/// <param name="textToSpeak">Text to speak.</param>
		/// <param name="isExplicitPronunciation">If set to <c>true</c> is explicit pronunciation.</param>
		public static void Speak(string textToSpeak, bool isExplicitPronunciation = false)
		{
			if(IsLoggingTTS)
			{
				Debug.Log("TTS raw: " + textToSpeak);
			}
			textToSpeak = BuildSpeech(textToSpeak, isExplicitPronunciation);
			if (textToSpeak == null) return;
#if TTS_ANDROID
		textToSpeak = textToSpeak.ToLower();
		TTS.IsSpeaking = true;
		javaTTSObj.Call("speak",textToSpeak);
#elif TTS_IOS
		TTS.IsSpeaking = true;
		TextToSpeech(textToSpeak);
#elif TTS_MAC
			MacSpeechSynthesizer.Speak(textToSpeak);
			TTS.IsSpeaking = true;
#elif TTS_WINDOWS
			WindowsSpeechSynthesizer.Speak(textToSpeak);
			TTS.IsSpeaking = true;
#endif
		}

		/// <summary>
		/// The text Speak sends to the speech engine: the word's pronunciation if the dictionary has one,
		/// otherwise the text lowercased; or the text unchanged if isExplicitPronunciation.
		/// Null if nothing should be spoken (muted or empty).
		/// </summary>
		internal static string BuildSpeech(string textToSpeak, bool isExplicitPronunciation)
		{
			if (IsMuted || string.IsNullOrEmpty(textToSpeak)) return null;
			if (isExplicitPronunciation) return textToSpeak;

			string pronunciation = GetPronuciation(textToSpeak.ToUpper());
			return string.IsNullOrEmpty(pronunciation) ? textToSpeak.ToLower() : pronunciation;
		}

		private void UtteranceStateChanged(string msg)
		{
			if (msg == TTS.BEGIN_MSG)
			{
				Debug.Log("TTS UtteranceStateChanged - Begin Message");
			}
			else if (msg == TTS.DONE_MSG)
			{
				Debug.Log("TTS UtteranceStateChanged - Done Message");
			}
			else
			{
				Debug.Log("TTS UtteranceStateChanged - Unknown Message - " + msg);
			}
			IsSpeaking = (msg == TTS.BEGIN_MSG);
		}
	}
}