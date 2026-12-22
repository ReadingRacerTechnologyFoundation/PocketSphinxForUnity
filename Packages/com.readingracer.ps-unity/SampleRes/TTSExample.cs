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
using Rrtf;
using UnityEngine;
using UnityEngine.UI;

namespace Rrtf.Samples
{
    public class TTSExample : MonoBehaviour
    {
        [SerializeField]
        private Text _word;

        [SerializeField]
        private Text _sentence;

        public void SpeakNoLookupTable()
        {
            //will pass the entire string as is to TTS
            TTS.Speak(_word.text, true);
        }

        public void SpeakWithLookupTable()
        {
            //will use the lookup table
            TTS.Speak(_word.text, false);
        }

        public void UseSpeakSentence()
        {
            //this will attempt to find words
            //that exist in the lookup table in the string
            TTS.SpeakSentence(_sentence.text);
        }

        public void UseSpeakWithNoLookupOnSentence()
        {
            //this will pass the string directly to TTS
            TTS.Speak(_sentence.text, true);
        }

        public void UseSpeakWithLookupOnSentence()
        {
            //this will pass the string directly to TTS
            TTS.Speak(_sentence.text, false);
        }
    }
}
