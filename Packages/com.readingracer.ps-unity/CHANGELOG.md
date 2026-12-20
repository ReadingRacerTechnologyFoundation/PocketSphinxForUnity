# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this package adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-20

First public release.

### Added

- Offline speech recognition using Carnegie Mellon University's PocketSphinx, with C# wrappers for PocketSphinx and SphinxBase.
- Word-by-word recognition with Finite State Grammars (FSGs), including follow-along and cloze grammars.
- Bundled adult and child acoustic models, copied into `StreamingAssets` automatically on first import.
- Multi-platform text to speech on Windows, macOS, Android and iOS.
- Microphone capture and volume helpers.
- Sample scenes for sentence recognition, random word recognition and text to speech, importable from the Samples tab of the Package Manager.
- Edit mode and play mode tests, including recognition tests against recorded speech.

### Changed

- Relicensed from LGPL-3.0-or-later to BSD-2-Clause. Versions published before 1.0.0 remain under LGPL-3.0-or-later.

### Supported platforms

- Windows (64-bit), macOS, Android (ARMv7 and ARM64) and iOS.
- Unity 6000.3.17f1 or later.

[1.0.0]: https://github.com/ReadingRacerTechnologyFoundation/PocketSphinxForUnity/releases/tag/v1.0.0
