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
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
#define CANARY_WINDOWS
#elif UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR) || (UNITY_ANDROID && !UNITY_EDITOR)
#define CANARY_SPHINXALL
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Rrtf.Tests
{
	/// <summary>
	/// Every native function the package declares for this platform must exist in its library.
	/// P/Invoke only looks a function up the first time it's called, so without this a misspelled entry point,
	/// or a function missing from one platform's binary, only shows up when a user happens to call it on that platform.
	///
	/// The canary tests declare a function that does NOT exist, and pass only if that is caught.
	/// They prove the checks can fail: if Marshal.Prelink doesn't really look functions up on a platform,
	/// the prelink canary fails instead of EveryEntryPoint silently passing.
	/// </summary>
	[Category("Native")]
	public class NativeBindingTests
	{
#if CANARY_WINDOWS
		private const string SPHINX_LIBRARY = "pocketsphinx.dll";
#elif CANARY_SPHINXALL
		private const string SPHINX_LIBRARY = "sphinxall";
#endif

#if CANARY_WINDOWS || CANARY_SPHINXALL
		/// <summary>
		/// Made to fail: this function is not in the library
		/// </summary>
		[DllImport(SPHINX_LIBRARY, EntryPoint = "ps_unity_canary_entry_point_that_does_not_exist", CallingConvention = CallingConvention.Cdecl)]
		private static extern int MissingEntryPoint();
#endif

		[Test]
		public void Canary_CallingAMissingEntryPoint_Throws()
		{
#if CANARY_WINDOWS || CANARY_SPHINXALL
			Assert.Throws<EntryPointNotFoundException>(() => MissingEntryPoint());
#else
			Assert.Ignore("iOS links the native library statically, so a missing function fails the Xcode build instead");
#endif
		}

		[Test]
		public void Canary_PrelinkCatchesAMissingEntryPoint()
		{
			IgnoreWhereThereIsNoPrelink();
#if CANARY_WINDOWS || CANARY_SPHINXALL
			Assert.Throws<EntryPointNotFoundException>(() => Marshal.Prelink(CanaryMethod),
				"Marshal.Prelink doesn't look up entry points on this platform, so EveryEntryPoint_IsFoundInItsLibrary can't be trusted here");
#else
			Assert.Ignore("iOS links the native library statically, so a missing function fails the Xcode build instead");
#endif
		}

		[Test]
		public void EveryEntryPoint_IsFoundInItsLibrary()
		{
			IgnoreWhereThereIsNoPrelink();
#if CANARY_WINDOWS || CANARY_SPHINXALL
			try
			{
				Marshal.Prelink(CanaryMethod);
				Assert.Inconclusive("Marshal.Prelink doesn't look up entry points on this platform. See Canary_PrelinkCatchesAMissingEntryPoint");
			}
			catch (EntryPointNotFoundException)
			{
				// Prelink works here, so its results below mean something
			}
#endif
			List<MethodInfo> natives = NativeMethods().ToList();
			Assert.That(natives, Is.Not.Empty, "found no native functions in the package");

			List<string> failures = new List<string>();
			foreach (MethodInfo method in natives)
			{
				try
				{
					Marshal.Prelink(method);
				}
				catch (Exception e)
				{
					failures.Add($"{method.DeclaringType.Name}.{method.Name}: {e.GetType().Name} {e.Message}");
				}
			}

			Assert.That(failures, Is.Empty, $"{failures.Count} of {natives.Count} native functions failed to bind:\n" + string.Join("\n", failures));
		}

		/// <summary>
		/// IL2CPP doesn't implement Marshal.Prelink (it throws NotSupportedException), so the binding checks can only run under Mono.
		/// The editor runs them against the same native libraries, so an IL2CPP player loses no coverage of the binaries.
		/// </summary>
		private static void IgnoreWhereThereIsNoPrelink()
		{
#if ENABLE_IL2CPP
			Assert.Ignore("IL2CPP doesn't support Marshal.Prelink. Run these in the editor or a Mono player to check the native bindings.");
#endif
		}

		/// <summary>
		/// Every extern method compiled into the package for this platform, including the TTS plugins
		/// </summary>
		private static IEnumerable<MethodInfo> NativeMethods()
		{
			const BindingFlags ALL = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

			return typeof(BasicFSGRecognizer).Assembly.GetTypes()
				.SelectMany(type => type.GetMethods(ALL))
				.Where(method => (method.Attributes & MethodAttributes.PinvokeImpl) != 0);
		}

#if CANARY_WINDOWS || CANARY_SPHINXALL
		private static MethodInfo CanaryMethod =>
			typeof(NativeBindingTests).GetMethod(nameof(MissingEntryPoint), BindingFlags.Static | BindingFlags.NonPublic);
#endif
	}
}
