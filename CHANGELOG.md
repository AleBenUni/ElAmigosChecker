# Changelog

All notable changes to **ElAmigosChecker** are documented in this file.

## [1.0.1] - 2026-12-18

### Added
- Custom multi-resolution application icon (`src/app.ico`) embedded directly into `ElAmigosChecker.exe`.
- Integrated dark `WindowChrome` title bar preserving native Windows 11 minimize/maximize animations.
- Custom dark `ScrollBar` styling across the UI.
- Optional `tag` input on GitHub Actions `workflow_dispatch` to publish releases manually from the Actions tab.

### Fixed
- Replaced `DockPanel` with 2-row `Grid` columns in header and footer so status summary and selected path text never overlap with buttons.
- Upgraded GitHub Actions workflow to Node 24 (`actions/checkout@v6`, `actions/upload-artifact@v6`).

## [1.0.0] - 2026-12-17

### Added
- Native C# + WPF (.NET Framework 4.8) single-executable application (`ElAmigosChecker.exe`) with zero external dependencies.
- Multi-path and multi-PC portable configuration (`installPaths`, `installerPaths`, per-PC `manualVersionsByPc`).
- Grouped duplicate installations into a single row with `[N]` badge and expandable inline copies drawer.
- Version detection via `*.xxh128` game markers, Windows Registry (`Uninstall` keys), and manual overrides.
- Cache-first `elamigos.site` catalog sync with HTTP `ETag` / `304 Not Modified` support.
- Bilingual `IT / EN` interface with dark theme, status filters, search, batch Registry sync, and CSV export.

[1.0.1]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/AleBenUni/ElAmigosChecker/releases/tag/v1.0.0
