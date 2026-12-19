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
#if UNITY_EDITOR_OSX
#define USE_SPHINXALL
#elif UNITY_EDITOR_WIN
#define USE_WIN_DLL
#elif UNITY_ANDROID || UNITY_STANDALONE_OSX
#define USE_SPHINXALL
#elif UNITY_STANDALONE_WIN || UNITY_WP8
#define USE_WIN_DLL
#elif UNITY_IOS
#define USE_IOS_INTERNAL
#else
#define UNSUPPORTED_PLATFORM
#endif

using System;

namespace Rrtf.Sphinx.SphinxNative
{
    /// <summary>
    /// Conversions for C "long", which is 32 bits on Windows and pointer-sized on Mac, iOS and Android (including armv7).
    /// C# has no type that matches it everywhere, so a DllImport declares a C long as IntPtr in the sphinxall and
    /// __Internal branches and as int in the Windows branch, and its public wrapper converts with these.
    /// The branches here match the DllImport branches (the Windows one is the #else, so unsupported platforms still compile),
    /// so a declaration of the wrong type is a compile error.
    /// </summary>
    internal static class NativeLongConverter
    {
#if USE_SPHINXALL || USE_IOS_INTERNAL
        public static IntPtr ToNativeLong(int value) { return new IntPtr(value); } // sign-extends, so -1 stays -1
        public static long ToLong(IntPtr value) { return value.ToInt64(); } // sign-extends on 32-bit armv7
#else
        public static int ToNativeLong(int value) { return value; }
        public static long ToLong(int value) { return value; }
#endif
    }
}
