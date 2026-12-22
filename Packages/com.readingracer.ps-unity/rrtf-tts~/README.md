# rrtf-tts: Windows text to speech

Source for `Plugins/Windows/RrtfTTS.dll`, the native plugin that gives the `TTS` component speech on Windows (Editor and standalone x64 builds).

Unity ignores this folder because its name ends in `~`, so nothing here is imported into a project. Only the built DLL in `Plugins/Windows` is used.

## How it works

The DLL uses the Windows speech API, `Windows.Media.SpeechSynthesis`:

- `SpeechSynthesizer` turns text into a WAV stream, using a US English voice.
- `MediaPlayer` plays that stream. The audio goes straight to the default output device, not through Unity's audio system, the same way the Mac, iOS and Android TTS work.
- Synthesis is asynchronous, so no call blocks Unity's main thread.
- A new speak cuts off whatever is still playing.

On the C# side, `Scripts/Core/TTS/WindowsSpeechSynthesizer.cs` calls the DLL, and `TTS.cs` uses it when running on Windows.

## Exported functions

All functions are plain C exports. Functions that return `int32_t` return an HRESULT, where 0 means success.

| Function | What it does |
|---|---|
| `int32_t rrtf_tts_init()` | Creates the synthesizer and player. Safe to call more than once. Returns 1 (`S_FALSE`) if it started but no US English voice is installed, in which case the system voice is used. |
| `int32_t rrtf_tts_speak(const wchar_t* text)` | Stops anything being spoken and speaks `text`. Returns immediately. |
| `void rrtf_tts_stop()` | Stops speaking immediately. |
| `int32_t rrtf_tts_is_speaking()` | 1 from a speak until the speech finishes, fails or is stopped; otherwise 0. |

## Requirements

To build:

- Windows 10 or 11
- Visual Studio 2022 or later, or the Visual Studio Build Tools, with:
  - the **Desktop development with C++** workload
  - a **Windows 10 or 11 SDK** (10.0.17134 or later), which includes the C++/WinRT headers
  - **C++ CMake tools for Windows**, unless CMake is already on your `PATH`

To run: Windows 10 version 1803 or later, with a US English voice installed (Windows includes one by default).

## Building

1. **Close Unity.** Once the Editor has loaded `RrtfTTS.dll`, it keeps the file locked and the copy step fails.
2. From this folder, run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```

   The script:
   - uses CMake from your `PATH`, or else finds the copy that ships with Visual Studio.
   - configures and builds a 64-bit Release DLL in `build/`.
   - copies `build/Release/RrtfTTS.dll` to `../Plugins/Windows/RrtfTTS.dll`, replacing the old one.

3. Reopen Unity and test with the TTS sample scene (`Samples~/SampleScenes/TTS.unity`).

The `build/` folder is git-ignored. Delete it if a build gets into a bad state, for example after moving this folder. CMake records full paths, so a moved `build/` folder won't work.

### Building by hand

To build without the script, for example from an IDE:

```powershell
cmake -S . -B build -A x64
cmake --build build --config Release
```

Then copy `build/Release/RrtfTTS.dll` to `../Plugins/Windows/` yourself.

### Build settings

`CMakeLists.txt` builds with:

- C++20, with C++/WinRT from the Windows SDK, linked against `windowsapp.lib`.
- The static C runtime (`/MT`), so the DLL doesn't need the Visual C++ redistributable on players' machines. Its only dependencies are Windows system DLLs.

## Plugin import settings

`Plugins/Windows/RrtfTTS.dll.meta` sets the DLL to load in the **Windows Editor** and **Windows Standalone x64**, and nowhere else. Rebuilding replaces only the DLL, so these settings are kept. Don't delete the `.meta` file: it holds the plugin's GUID and import settings.
