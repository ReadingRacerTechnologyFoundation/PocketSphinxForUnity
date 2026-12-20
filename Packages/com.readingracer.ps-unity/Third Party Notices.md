PocketSphinx Speech Recognition Engine
Original source available at https://github.com/cmusphinx/pocketsphinx

SphinxBase Support Library
Original source available at https://github.com/cmusphinx/sphinxbase

PocketSphinx and SphinxBase are distributed under the following license:

Copyright (c) 1999-2016 Carnegie Mellon University.  All rights
reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer. 

2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in
   the documentation and/or other materials provided with the
   distribution.

This work was supported in part by funding from the Defense Advanced 
Research Projects Agency and the National Science Foundation of the 
United States of America, and the CMU Sphinx Speech Consortium.

THIS SOFTWARE IS PROVIDED BY CARNEGIE MELLON UNIVERSITY ``AS IS'' AND 
ANY EXPRESSED OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, 
THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL CARNEGIE MELLON UNIVERSITY
NOR ITS EMPLOYEES BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT 
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, 
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY 
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT 
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE 
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

------------------------------------------------------------------------

English Text to Phoneme Conversion Code
Files: Scripts/Speech Recognition/EnglishPhonemes/English.cs and Phoneme.cs

This code passed through several hands before reaching this project:

1. Letter-to-sound rules from "Automatic Translation of English Text to
   Phonetics by Means of Letter-to-Sound Rules", NRL Report 7948, by
   H. S. Elovitz, R. Johnson, A. McHugh and J. E. Shore, Naval Research
   Laboratory, Washington, D.C., January 21, 1976 (NTIS document AD/A021 929).
   Believed to be a work of the United States Government and in the public
   domain.

2. C implementation by John A. Wasser, posted to the Usenet group net.sources
   on April 15, 1985 as "Final English-to-Phoneme version!". Wasser placed the
   code in the public domain, writing: "As before, this is all public domain
   and I make no copyright claims on it."
   Email: speech@John-Wasser.com
   Original source: http://www.John-Wasser.com/TextToSpeech/

3. Translated to Java by Olivier Sarrat.
   Email: olivier_sarrat@hotmail.com
   No license for this translation has been found.

4. Phoneme definitions changed from IPA symbols to CMU phoneme codes by a
   contributor identified only as "andersw" in the source comments.
   No license for these changes has been found.

5. Ported to C# by Rodrigo Cano in 2014, and adapted within
   PocketSphinxForUnity by The Reading Racer Technology Foundation.
   These portions are licensed under the BSD-2-Clause License.
   See LICENSE.txt for full terms.
