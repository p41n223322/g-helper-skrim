# Changelog

All notable changes to **GHelper SkriM** are recorded here, newest first. The SkriM version numbers are independent of upstream G-Helper releases; all versions below build on G-Helper v0.291.

[Latest release](https://github.com/p41n223322/g-helper-skrim/releases/latest) · [All releases](https://github.com/p41n223322/g-helper-skrim/releases) · [Project overview](README.md)

## [0.291.13](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.13) — 2027-01-01

- Added Fans and Monitoring tabs beside CPU and GPU. Kept the shared fan graphs and mode selector.
- Added numeric editing, validation and separate CPU and GPU preset libraries with preview before applying.
- Show temperatures, power, clocks, firmware limit readings and fan speeds where supported.

## [0.291.12](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.12) — 2027-01-01

- Edit speeds in estimated RPM using each fan’s calibration. The chart and numeric inputs match the original fan graphs.
- Step directly between OFF and the first available speed. Existing presets retain their original values.

## [0.291.11](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.11) — 2027-01-01

- Added a larger fan curve editor with draggable points, numeric temperature and duty, estimated RPM and the firmware floor.
- Preview named cooling presets across available fans, revert individual drafts, and save to the current mode. Mode changes invalidate stale drafts.
- Choose curve, marker, floor edge and floor fill colors per fan.

## [0.291.10](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.10) — 2027-01-01

- Click the update-ready arrow to restart GHelper. The new process waits for the old instance to exit before initializing hardware.
- Keep parent repaints out of child controls and repaint themed checkbox backgrounds to address hover artifacts.
- Allow for delayed GitHub latest-release redirects in the post-release check.

## [0.291.9](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.9) — 2027-01-01

**Simpler theme editing**

- Added deletion of saved palettes and theme collections; built-in palettes and applied themes remain unaffected.
- Added separate checkbox border, checked fill and checkmark colors, plus per-window font family selection with preview and saved palettes.
- Automatically upgrades existing nine-color themes without losing their saved colors.
- Removed the redundant default button, Undo, automatic theme backups, and confirmation/save-before-apply prompts. Load the GHelper default palette to restore default appearance.
- Moved the main theme shortcut to a small ★ directly below Extra, aligned to the right.
- Added Windows tests for legacy themes, checkbox rendering, font restoration, library deletion, bulk actions and shortcut placement.

## [0.291.8](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.8) — 2027-01-01

**Theme library and navigation**

### Changed

- Replaced external file-picker dialogs for saving and loading themes with an in-app library of named palettes and whole-app collections.
- Built-in palettes and user-created palettes appear in the same selector; **Load** fills the color editor without immediately applying the draft.
- Added a dedicated Themes entry below Laptop Keyboard in the main window, with a compact ★ shortcut in other supported windows.
- Preserved per-window overrides, live previews, confirmation prompts and bulk-change backups.

### Fixed

- Removed the Save/Open file-dialog path associated with reported freezes during palette and collection operations.
- Extended Windows UI regression tests for named palette and collection operations and added a test timeout.

## [0.291.7](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.7) — 2027-01-01

**Independent window themes**

### Added

- Central theme editor with individually configurable palettes for 11 GHelper windows.
- Nine editable color roles: window, text, buttons, secondary surfaces, borders, selection, chart, grid and accent.
- GHelper default, Midnight, Violet and Daylight presets, hex color editing, color picker and live preview.
- Ability to save and load individual palettes or collections of all window overrides.
- Apply a palette to all windows, reset all windows to defaults, and undo the last bulk change; destructive changes require confirmation and offer a backup.
- Local JSON storage for themes, separate from performance and device settings.
- Windows tests for palette persistence, isolation between windows and bulk restoration.

### Changed

- Updated custom UI controls and dynamically created controls to respect per-window colors.

## [0.291.6](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.6) — 2027-01-01

**Frequency panel integration and migration cleanup**

### Changed

- Moved the CPU frequency limits button below the CPU power-limit controls in Fans + Power.
- Aligned the frequency button and panel with existing GHelper controls.
- Includes the migration improvements originally intended for 0.291.5, detailed below.

## 0.291.5 — 2027-01-01 (unpublished)

**Legacy preset migration**

This development version was not published as a downloadable release. Its changes shipped in 0.291.6.

- Renamed the legacy migration action to **Import missing presets**.
- Import now fills only missing AC and battery presets and preserves existing values, including explicit unlimited (0) targets.
- Hides legacy import when no suitable old configuration exists or all six presets have already been configured.
- Added automated tests for missing-preset migration and preservation of existing settings.

## [0.291.4](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.4) — 2026-12-31

**Frequency editor layout**

### Fixed

- Corrected the profile table so Silent, Balanced and Turbo appear under Profile, with the three frequency limits in their corresponding columns.
- Improved spacing, alignment and readability at larger Windows font sizes.

### Changed

- Redesigned the AC/Battery selector, preset list, editor and monitoring status.
- Kept the selected preset independent of the currently active performance profile.
- Added Windows UI layout regression tests and generated UI previews for CI.

## [0.291.3](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.3) — 2026-12-31

**Update reliability**

### Changed

- Changed update discovery to fetch a manifest directly from the latest GitHub Release instead of repeatedly using the REST API.
- Added the workflow-generated `skrim-update.json` manifest containing the repository identity, tag, file size and SHA-256 digest.
- Validates the pinned release repository, numeric repository ID, manifest, executable digest and version before installation.

### Fixed

- Added manual-check cooldown and server-requested retry backoff to avoid repeated rate-limit failures.
- Added a write-access check before downloading an update and a more useful error for unwritable installation folders.
- Expanded automated tests for manifest parsing, release validation, backoff and portable executable replacement.

## [0.291.2](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.2) — 2026-12-31

**CPU frequency limit integration**

### Added

- Integrated the standalone Power Profile Manager functionality into **Fans + Power → CPU → CPU frequency limits**.
- Independent Silent, Balanced and Turbo presets for AC and battery, each with MAX, MAX1 and MAX2 frequency fields in MHz.
- Saved targets, live Windows configuration readout, preset editor and reset controls. Zero means unlimited.
- Automatic reapplication of configured limits when the profile settles or Windows settings drift.
- Optional HWiNFO shared-memory clock monitoring and retries on sustained above-target readings.
- Tray background monitoring, error logging, retry backoff and protection against simultaneous writes from the standalone manager.
- Migration of older standalone Power Profile Manager presets, plus synthetic guard and preset tests.

Frequency limits are optional; no target is enabled by default. Windows and firmware ultimately control actual CPU clock behavior.

## [0.291.1](https://github.com/p41n223322/g-helper-skrim/releases/tag/skrim-v0.291.1) — 2026-12-31

**First SkriM release**

### Added

- Independent SkriM update channel and version label, based on the original G-Helper v0.291 source.
- Automatic background checks and downloads for newer stable SkriM releases.
- Portable executable replacement while the existing process remains running, with a previous-version backup and update-ready indicator.
- GitHub Actions workflow for building and publishing Windows x64 release binaries, and automated release-policy tests.

## Upstream baseline — G-Helper v0.291

Imported the original [G-Helper v0.291](https://github.com/seerge/g-helper/tree/v0.291) source as the foundation for this project. The upstream project provides the original ASUS hardware controls, performance modes, fan curves, GPU controls, lighting, hotkeys and battery management. Its release history is maintained [upstream](https://github.com/seerge/g-helper/releases).
