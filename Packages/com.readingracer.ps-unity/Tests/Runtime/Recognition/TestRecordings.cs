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
using UnityEngine.TestTools;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

namespace Rrtf.Tests
{
	/// <summary>
	/// Copies the recordings in Tests/Audio into Assets/Resources/ps-unity-tests before a test run, and deletes them after.
	/// Runs before PlayMode tests in the editor and before a test player is built, so every platform loads them with Resources.Load.
	/// They are copied as .bytes so Unity imports them as TextAssets and leaves the audio untouched.
	/// </summary>
	public class TestRecordings : IPrebuildSetup, IPostBuildCleanup
	{
		/// <summary>
		/// The Resources.Load path of the recordings
		/// </summary>
		public const string RESOURCES_FOLDER = "ps-unity-tests";

		/// <summary>
		/// Where the copies go. The editor's build check refuses to build a normal player while this exists
		/// </summary>
		public const string ASSET_FOLDER = "Assets/Resources/" + RESOURCES_FOLDER;

		public void Setup()
		{
#if UNITY_EDITOR
			DeleteCopies();

			string source = Path.Combine(RecognitionTestData.PackageRoot, "Tests", "Audio");
			Directory.CreateDirectory(ASSET_FOLDER);
			foreach (string wav in Directory.GetFiles(source, "*.wav"))
				File.Copy(wav, Path.Combine(ASSET_FOLDER, Path.GetFileNameWithoutExtension(wav) + ".bytes"));

			AssetDatabase.Refresh();
#endif
		}

		public void Cleanup()
		{
#if UNITY_EDITOR
			DeleteCopies();
			AssetDatabase.Refresh();
#endif
		}

#if UNITY_EDITOR
		private static void DeleteCopies()
		{
			if (AssetDatabase.IsValidFolder(ASSET_FOLDER))
			{
				AssetDatabase.DeleteAsset(ASSET_FOLDER);
			}
			else if (Directory.Exists(ASSET_FOLDER))
			{
				Directory.Delete(ASSET_FOLDER, true);
				File.Delete(ASSET_FOLDER + ".meta");
			}
		}
#endif
	}
}
