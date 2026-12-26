# AiDeck: instructions for AI agents

AiDeck is a Windows app that keeps web and desktop AI apps in one window, with several accounts per site and the remaining quota shown on each. Free, MIT licensed, no server.

## Requirements

- 64-bit Windows 10 (1903 or later) or Windows 11
- .NET Framework 4.8 and the Microsoft Edge WebView2 Runtime (already present on most PCs)

macOS and Linux are not supported.

## Install (PowerShell, no administrator rights)

In a fork, change `$repo` to that repository's owner and name.

```powershell
$ErrorActionPreference = 'Stop'
$repo = 'jayjayhow0419/aideck'
$base = "https://github.com/$repo/releases/latest/download"
$dir  = Join-Path $env:TEMP 'aideck-setup'
New-Item -ItemType Directory -Force $dir | Out-Null
Invoke-WebRequest "$base/AiDeck-Setup.exe" -OutFile "$dir\AiDeck-Setup.exe" -UseBasicParsing
Invoke-WebRequest "$base/SHA256.txt" -OutFile "$dir\SHA256.txt" -UseBasicParsing

$want = ((Select-String -Path "$dir\SHA256.txt" -Pattern 'AiDeck-Setup\.exe').Line -split '\s+')[0]
$have = (Get-FileHash "$dir\AiDeck-Setup.exe" -Algorithm SHA256).Hash
if ($want -ne $have) { throw 'Checksum does not match. Do not run this file.' }

$p = Start-Process "$dir\AiDeck-Setup.exe" -ArgumentList '/S' -Wait -PassThru
"Exit code: $($p.ExitCode)"
```

- `/S` installs silently. To choose the folder, add `/D=C:\Some\Folder` as the last argument, without quotes.
- Default folder: `F:\AiDeck` if F: is a fixed drive, otherwise `%LOCALAPPDATA%\Programs\AiDeck`. An existing install is updated in place, and a running copy is closed first.
- Exit codes: `0` installed, `3` not 64-bit Windows, `4` .NET Framework 4.8 missing, `5` AiDeck could not be closed.
- The installer is not code-signed. If Windows or security software blocks it, tell the user and let them decide. Do not turn off or work around the protection.

## Start and check

```powershell
$folder = (Get-ItemProperty 'HKCU:\Software\AiDeck').InstallDir
Start-Process "$folder\AiDeck.exe"
```

If the window asks for WebView2, send the user to https://developer.microsoft.com/microsoft-edge/webview2/.

## Leave to the user

- Signing in to AI accounts. Do not ask for, type or store passwords or codes.
- The data folder (`%LOCALAPPDATA%\AiDeck`, or `AiDeck-UserData` at the root of the install drive when that is not C:). It holds the user's logins. Do not read, copy, upload or delete it.

## Other commands

- Close a running copy: `AiDeck.exe --quit`
- Update: run the installer again, or let the person click ☰ > Check for updates. `/S /RESTART` updates silently and reopens AiDeck
- Uninstall, keeping the user's data: `Uninstall.exe /S` in the install folder

## Build from source

.NET SDK 8 or later: `dotnet build -c Release` (output in `build/`). Installer: `makensis installer.nsi` with NSIS 3, run after the build and with an existing `dist/` folder. Before a release, change the version in `src/Program.cs`, `AiDeck.csproj` and `installer.nsi`; the app finds updates through the release tag `vX.Y.Z` and needs `AiDeck-Setup.exe` and `SHA256.txt` as assets. The files people download carry the version (`AiDeck-Setup-X.Y.Z.exe`, `AiDeck-Portable-X.Y.Z.zip`; update the links in both READMEs); `AiDeck-Setup.exe` is the same installer under a fixed name, for the in-app update of every version and for the script above. User-facing text lives in `src/Lang.cs` in five languages; keep them in step.
