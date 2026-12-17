# ElAmigos Version Checker

A lightweight, portable, zero-dependency Windows GUI utility (**C# + WPF**, ~70 KB `.exe`) that compares your **installed apps**, **saved installers/updates**, **Windows Registry**, and the latest versions on `elamigos.site`.

> **Italiano:** Utility Windows nativa in **C# + WPF** (~70 KB, zero dipendenze esterne, usa il `.NET Framework 4.8` già integrato in Windows 10/11) per confrontare **app installate**, **installer/update salvati**, **Registro di Windows** e ultime versioni su `elamigos.site`.

---

## Features / Funzionalità

- **Native WPF UI (`ElAmigosChecker.exe`, ~70 KB)** — Crisp Windows ClearType typography, zero console/cmd flash, instant cache-first startup, HTTP `ETag / 304 Not Modified` caching.
- **Multi-path & Multi-PC ready** — Configure multiple install folders and multiple installer folders via **Paths / Percorsi**. Safe to sync via OneDrive/Dropbox (`manualVersionsByPc` stored per PC name).
- **Grouped duplicate installs** — Always 1 clean row per game; if a game is installed in multiple folders on the same PC, shows a `[N]` badge and an inline expandable drawer to open/sync each copy independently.
- **Smart version engine** — Handles `*.xxh128` markers, Windows Registry, installer `.iso`/update names (including hotfixes like `H1`), date vs semver vs Steam Build ID format checks (`Format mismatch`), and `[Hypervisor]` tags.
- **Registry sync** — Highlights stale `Uninstall` registry keys in orange and updates one or all of them without affecting uninstallers.
- **Bilingual UI (`EN / IT`)** — Auto-detects Windows language with a 1-click toggle.

## Quick Start / Avvio rapido

1. Download `ElAmigosChecker.exe` from Releases (or double-click `build.cmd` to compile in 1 second using Windows built-in `csc.exe`).
2. Double-click `ElAmigosChecker.exe`.
3. On first launch, add your **Installed app folders** and **Installer folders** in the **Paths / Percorsi** dialog.

### Build from Source (No SDK / Visual Studio required!)
Windows 10 and 11 include `csc.exe` out of the box:
```cmd
build.cmd
```
*(Produces `ElAmigosChecker.exe` in ~1 second with zero temporary build folders.)*
