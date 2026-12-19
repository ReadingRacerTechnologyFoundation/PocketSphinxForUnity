/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
 *
 * This file is part of ReadingRacerTechnologyFoundation/PocketSphinxForUnity
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 *
 * This software is distributed without any warranty.
 * See the LICENSE file in the project root for full terms.
 */
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Rrtf.Editor
{
    /// <summary>
    /// The package's tests copy their recordings into Assets/Resources/ps-unity-tests while they run, and delete them after.
    /// If a test run is interrupted the copies can be left behind, and anything in a Resources folder ships with the game.
    /// This stops a normal (non test) build while they are there.
    /// </summary>
    internal class TestRecordingsBuildCheck : IPreprocessBuildWithReport
    {
        /// <summary>
        /// Must match TestRecordings.ASSET_FOLDER in the runtime tests
        /// </summary>
        private const string TEST_RECORDINGS_FOLDER = "Assets/Resources/ps-unity-tests";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            bool isTestBuild = (report.summary.options & BuildOptions.IncludeTestAssemblies) != 0;
            if (isTestBuild || !Directory.Exists(TEST_RECORDINGS_FOLDER))
                return;

            throw new BuildFailedException(
                $"[ps-unity] {TEST_RECORDINGS_FOLDER} was left behind by an interrupted test run. " +
                "It only holds test recordings and would ship with your game. Delete the folder and build again.");
        }
    }
}
