# GHelper SkriM

**A lightweight ASUS laptop control utility, customized for the ROG Strix SCAR 18.**

[![Latest release](https://img.shields.io/github/v/release/p41n223322/g-helper-skrim?label=release&color=3478C8)](https://github.com/p41n223322/g-helper-skrim/releases/latest)
[![Windows x64](https://img.shields.io/badge/Windows-x64-3478C8)](#getting-started)
[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-2E8B57)](LICENSE)

[Download latest release](https://github.com/p41n223322/g-helper-skrim/releases/latest) · [Changelog](CHANGELOG.md) · [Issues](https://github.com/p41n223322/g-helper-skrim/issues) · [Original G-Helper](https://github.com/seerge/g-helper)

GHelper SkriM is an independent, experimental modification of [G-Helper v0.291](https://github.com/seerge/g-helper/tree/v0.291) by [seerge](https://github.com/seerge). It started as a small CPU frequency limit utility and is evolving into a single place to manage performance, cooling and appearance, without needing several overlapping background utilities.

The goal is not to chase maximum benchmark scores. It is to make the hardware easier to tune for everyday use, gaming and quiet operation, while retaining the simplicity of the original portable application.

## Target hardware

| Component | Primary development and testing platform |
| --- | --- |
| Laptop | ASUS ROG Strix SCAR 18 (G835LX) |
| CPU | Intel Core Ultra 9 275HX |
| GPU | NVIDIA GeForce RTX 5090 Laptop GPU |
| Operating system | Windows 11, x64 |
| Lid display | ASUS AniMe Vision |

This is the hardware we are developing around. Other ASUS models may retain their original G-Helper functionality, but the SkriM-specific behavior has not been validated across the wider ASUS range. Hardware tuning support depends on the laptop, BIOS, drivers and Windows power management.

## What makes the SkriM edition different?

| Feature | Description |
| --- | --- |
| CPU frequency presets | Independent Silent, Balanced and Turbo limits for AC power and battery. |
| Frequency guard | Checks Windows frequency limits, reapplies them when needed, and optionally monitors HWiNFO clock readings. |
| Window themes | Independent color palettes, live previews, a named palette library, whole-app theme collections, checkbox colors and fonts. |
| Automatic updates | Separate SkriM release channel, verified update assets and a rollback backup. |
| Original G-Helper functions | Existing performance modes, fan curves, CPU/GPU power controls, GPU modes, display controls, battery charge limits, keyboard lighting and more (hardware-dependent). |

## Getting started

1. Back up your existing G-Helper settings and fully exit G-Helper, including any older SkriM or standalone Power Profile Manager instance.
2. Install the **.NET 10 Desktop Runtime (x64)** if it is not already installed.
3. Download `GHelper.exe` from the [latest SkriM release](https://github.com/p41n223322/g-helper-skrim/releases/latest).
4. Place it in a dedicated, trusted folder that your account can write to, not directly in the root of `C:\`.
5. Launch it and configure the features you need. Keep the executable in that folder for automatic updates.

There is no installer. This edition uses the same standard G-Helper configuration, with additional separate files for SkriM-specific settings. Do not run both editions together.

> **Experimental software:** these are unofficial builds, not published or signed by the upstream developer or ASUS. Keep backups. Start from known-good hardware settings and validate changes on your own system.

## Planned development

- [x] Restart into an installed update directly from the update-ready indicator.
- [x] Add precise CPU and GPU editing, monitoring and a fan curve editor.
- [ ] Develop a more capable AniMe Vision editor with image, GIF and video conversion, preview and animation editing.
- [ ] Continue improving layout, theme coverage and hardware-specific controls based on testing.

These are plans, not currently available features. See the [version-by-version changelog](CHANGELOG.md) for what has actually shipped.

## Fans + Power

The mode selector and original graphs stay visible across CPU, GPU, Fans and Monitoring. Advanced remains available on supported machines. Click **Edit CPU limits & presets…** or **Edit GPU limits & presets…** to enter numbers. The inherited sliders still act immediately as before.

- Save named CPU and GPU presets separately. Load previews them. Reset edits restores the opening values. Saving to a mode with Apply Power Limits off leaves it off.
- GPU power includes the base wattage. Dynamic Boost is a separate allowance. The maximum clock limit selects Default. Clock offsets can affect system stability.
- Monitoring refreshes every two seconds while visible. ACPI A3/A0 are firmware readbacks on supported Intel systems. NVIDIA enforced power comes from NVML device 0, intended for the single NVIDIA GPU in the target laptop. Actual power draw depends on the workload. A dash indicates missing data.

## Fan curve editor

Open **Fans + Power → Edit fan curves…**. Choose a fan and drag the eight points or enter °C and estimated RPM (200 RPM steps, 0 = OFF). Dragging respects Clamp to Grid. Numeric inputs allow precise temperatures outside grid slots. RPM uses the same calibration as the original chart. Existing presets keep their firmware values. The shaded floor comes from firmware when available.

**Save preset** stores all fans under a name. Using an existing name replaces it. **Load** previews the set, **Revert fan** restores the selected fan to its opening state, and **Cancel** discards drafts. **Save colors** persists chart styling independently. Colors apply across performance modes. Inactive curves stay gray in Fans + Power.

Saving to the current mode sends changed curves through GHelper when **Apply Fan Curve** is enabled. The editor checks temperature order, non-decreasing speed and the high-temperature minimum. Edited curves must end at 90 °C or higher and at least 36% duty. The firmware and actual fan response vary by model. Files live under `%AppData%\GHelper\FanCurves`.

## Update channel

The first check runs on opening the settings window or within 45 seconds of launch. Checks repeat every 12 hours with a one-hour retry after ordinary failures. Click the version to check now, subject to a one-minute cooldown and any server-requested backoff. The existing skip_updates option disables scheduled checks.

Only newer stable skrim-vX.Y.Z releases from this repository are eligible. Starting with 0.291.3, the updater retrieves skrim-update.json directly from the latest GitHub Release without the REST API. It validates the exact repository and release tag, verifies the numeric repository ID in the GitHub CDN redirect, then verifies length, SHA-256 from the workflow-generated manifest, and executable version. This trusts GitHub and the repository maintainers. There is no independent code-signing certificate. Protect write access and review workflow changes.

From 0.291.10, click the curved arrow next to the version to restart GHelper into the verified update. Older builds require a manual restart. An exclamation mark indicates a failed check or installation. An access error can mean GHelper.exe is installed in a folder that the process cannot write to. Use a dedicated trusted folder instead of the root of C:. To roll back, exit, disable automatic updates with skip_updates set to 1 in the GHelper configuration and restore GHelper.exe.previous as GHelper.exe.

## Window themes (0.291.9)

Use ★ below Extra in the main window or the ★ in the corner of another window. Choose a window on the left, then pick a preset, choose a font family, click a color or type #RRGGBB. Changes stay in the preview until applied. A blue dot marks a saved color or font override. The editor keeps its own colors for recovery.

- Choose a built-in or named palette and click Load to fill the draft. Save palette stores it by name in Themes\Palettes (*.palette.json).
- Save all / Load all use named collections of applied overrides in Themes\Collections (*.themes.json). Windows without overrides follow GHelper defaults.
- Delete palette / Delete collection remove the selected user-created library entry without changing applied themes. Built-in palettes cannot be deleted.
- Apply to all and Load all act immediately. There are no confirmation prompts or automatic theme backups; save a named collection yourself if you want to restore the previous appearance. Save under the same name to replace an existing entry.
- Select and load GHelper default, then apply to one or all windows to restore the original appearance.
- Checkbox border, checked fill and checkmark are separate color roles. The font family applies to normal text controls, preserving their original sizes and styles when supported. Existing nine-color palettes are upgraded automatically.
- Settings live in %AppData%\GHelper\Themes. Themes do not include device or performance settings. Status colors and system dialogs may retain their original colors.

## CPU frequency limits (0.291.2)

Open Fans + Power → CPU → CPU frequency limits. AC and Battery each have a separate set of Silent, Balanced and Turbo targets, with MAX, MAX1 and MAX2 in MHz. Zero is unlimited. The selected editor profile is independent of the currently active profile; the Windows readout shows the active plan for the selected power source.

No targets are enabled by default. If migrating from Power Profile Manager 1.4, disable its startup and quit it; use Import missing presets to read its saved INI. The button appears only when the old INI exists and some of the six presets are missing from a readable configuration. Import preserves saved limits, including explicit zeros. Once all six presets exist, the button disappears. The module saves its own file under %AppData%\GHelper\frequency-limits.json and never modifies the old INI. Save / Apply stores the selected preset; Reset all AC/DC sets all three presets for the displayed source to zero. Unconfigured presets and custom profiles are left alone.

Monitoring continues while GHelper is in the tray. It only writes to the original Windows Balanced plan and pauses if the standalone manager is running. It never changes power plans, overlays, boost, wattage or fan curves. It waits for the profile to settle, verifies the three Windows settings, and retries on sustained clock excursions if HWiNFO Shared Memory Support is on and MAX and MAX1 are equal and positive. HWiNFO is optional. The diagnostic line and the existing GHelper log report guard actions, including backoff and failed read-back. Physical clock enforcement depends on CPU and OS behavior.

The module is tested with synthetic data; validation on the actual laptop is still required.

## Development

Run dotnet run --project tests/UpdateTests.csproj with .NET SDK 10. Run SkriM release on the public repository's default branch with an increasing three-part version. The workflow injects the repository name and ID. Local builds without these values ignore updates.

Before general use, test consecutive releases on Windows in a separate trusted folder, check that the first process remains running, restart, verify the displayed version and test restoring the backup. No user configurations or performance logs belong in this repository.

Update the changelog with each release, recording new features, fixes, and any known limitations. See [CHANGELOG.md](CHANGELOG.md) for the format and the previously published releases.

## Credits and license

Based on [G-Helper](https://github.com/seerge/g-helper), created by seerge and its contributors. The original source baseline is v0.291; the preserved upstream [documentation](docs/README.md) includes more details about standard functionality and supported devices.

Distributed under the [GNU General Public License v3.0](LICENSE). The G-Helper and ASUS names identify the upstream project and target hardware respectively; this modification is not affiliated with or endorsed by them.
