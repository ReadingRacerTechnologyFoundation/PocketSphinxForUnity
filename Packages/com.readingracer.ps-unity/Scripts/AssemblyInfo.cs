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
using System.Runtime.CompilerServices;

// Lets the package's tests use internal test hooks without making them public API.
[assembly: InternalsVisibleTo("com.readingracer.ps-unity.Tests.Editor")]
[assembly: InternalsVisibleTo("com.readingracer.ps-unity.Tests.Runtime")]
