# Builds RrtfTTS.dll (x64, Release) and copies it into Plugins/Windows.
# Needs Visual Studio (or Build Tools) with the C++ desktop workload and a Windows 10/11 SDK.
# Close Unity first: the Editor keeps the DLL locked once it has loaded it.

$ErrorActionPreference = 'Stop'

$here = $PSScriptRoot
$buildDir = Join-Path $here 'build'
$pluginDir = Resolve-Path (Join-Path $here '..\Plugins\Windows')

# Use cmake from PATH, otherwise the copy that ships with Visual Studio.
$cmake = (Get-Command cmake -ErrorAction SilentlyContinue).Source
if (-not $cmake) {
	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if (-not (Test-Path $vswhere)) { throw 'cmake not found and Visual Studio is not installed.' }
	$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
	if (-not $vs) { throw 'No Visual Studio install with the C++ x64 tools was found.' }
	$cmake = Join-Path $vs 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
	if (-not (Test-Path $cmake)) { throw "cmake not found at $cmake" }
}

& $cmake -S $here -B $buildDir -A x64
if ($LASTEXITCODE -ne 0) { throw 'CMake configure failed.' }

& $cmake --build $buildDir --config Release
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$dll = Join-Path $buildDir 'Release\RrtfTTS.dll'
Copy-Item $dll $pluginDir -Force
Write-Host "Copied RrtfTTS.dll to $pluginDir"
