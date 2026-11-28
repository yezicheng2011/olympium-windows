# Third-Party Notices — Olympium for Windows

## First-Party Code
All first-party VB.NET source code and packaging scripts in this repository are licensed under **Apache License, Version 2.0** ([LICENSE](LICENSE), [NOTICE](NOTICE)).

## Third-Party Components & External Runtimes

| Component | Role on Windows | License | Distribution / Link Model |
| :--- | :--- | :--- | :--- |
| **.NET 8 Runtime & Base Class Library** | Executes `OlympiumWindows.exe` (`win-x64` / `win-x86` / `win-arm64`) | **MIT** | Bundled when published `--self-contained true` |
| **Microsoft Win32 APIs** (`user32.dll`, `shell32.dll`, `reg.exe`, `msiexec.exe`) | Native dialogs, Explorer file associations, `.msi` installer | Microsoft Windows OS (Proprietary) | Dynamically invoked Windows OS components; not redistributed |
| **WSL2 / WSLg** (`wsl.exe`, user-installed) | Linux & cross-arch GUI bridge on Windows | Microsoft WSL / MIT (WSLg) / GPL-2.0 (WSL2 Linux kernel) | Invoked externally via `wsl.exe`; not bundled |
| **QEMU** (`qemu-user-static` inside WSL2, user-installed) | Cross-arch `x86`/`x86_64`/`arm32`/`arm64` execution | **GPL-2.0-only** | Runs inside user's WSL2 distro |
| **dpkg / rpm2cpio / GNU cpio** (inside WSL2, user-installed) | Confined `.deb` / `.rpm` extraction | **GPL-2.0-or-later** / **GPL-3.0-or-later** | Runs inside user's WSL2 distro |
| **Darling** (inside WSL2, user-installed) | macOS Intel / Universal2 / ARM64 execution bridge | **GPL-3.0-only** (+ **APSL-2.0** / BSD / MIT submodules) | Runs inside user's WSL2 distro |
| **Android Platform Tools (`adb`) & `scrcpy`** (user-installed) | Slim Android `.apk` install, clipboard sync, AppWidget query & screen mirror | **Apache-2.0** | Invoked as external processes |
| **microG Services Core (`GmsCore`)** | Open-source GMS APIs for Android runtime (no proprietary Play Store bundled) | **Apache-2.0** | Optional APK staged/installed via ADB |
| **OpenHarmony `hdc`** (user-installed) | Slim OpenHarmony `.hap` install | **Apache-2.0** | Invoked as external process |

> **Compliance Note**: Every distributed `Olympium-Windows-*.zip` includes `LICENSE`, `NOTICE`, and `THIRD_PARTY_NOTICES.md`. No GPL binaries are bundled in the Windows release archive.
