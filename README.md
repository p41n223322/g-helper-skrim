# GHelper SkriM

Unofficial Windows x64 modification of [G-Helper v0.291](https://github.com/seerge/g-helper/tree/v0.291). See [original documentation](docs/README.md) and [license](LICENSE). The upstream project does not publish or sign these builds.

## Update channel

Use the GHelper.exe from this repository's stable SkriM releases with .NET 10 Desktop Runtime x64. Keep the executable in a trusted directory writable only by trusted users. Back up your settings and quit the original app before switching. Both versions use the same configuration. Do not run them together.

The first check runs on opening the settings window or within 45 seconds of launch. Checks repeat every 12 hours with a one-hour retry after ordinary failures. Click the version to check now, subject to a one-minute cooldown and any server-requested backoff. The existing skip_updates option disables scheduled checks.

Only newer stable skrim-vX.Y.Z releases from this repository are eligible. Starting with 0.291.3, the updater retrieves skrim-update.json directly from the latest GitHub Release without the REST API. It validates the exact repository and release tag, verifies the numeric repository ID in the GitHub CDN redirect, then verifies length, SHA-256 from the workflow-generated manifest, and executable version. This trusts GitHub and the repository maintainers. There is no independent code-signing certificate. Protect write access and review workflow changes.

A curved arrow means the new build is ready for the next start. An exclamation mark indicates a failed check or installation. An access error can mean GHelper.exe is installed in a folder that the process cannot write to. Use a dedicated trusted folder instead of the root of C:. To roll back, exit, disable automatic updates with skip_updates set to 1 in the GHelper configuration and restore GHelper.exe.previous as GHelper.exe.

## Development

Run dotnet run --project tests/UpdateTests.csproj with .NET SDK 10. Run SkriM release on the public repository's default branch with an increasing three-part version. The workflow injects the repository name and ID. Local builds without these values ignore updates.

Before general use, test consecutive releases on Windows in a separate trusted folder, check that the first process remains running, restart, verify the displayed version and test restoring the backup. No user configurations or performance logs belong in this repository.

## Window themes (0.291.8)

Use ★ Themes below Laptop Keyboard or the ★ in the corner of another window. Choose a window on the left, then pick a preset, click a color or type #RRGGBB. Changes stay in the preview until applied. A blue dot marks a saved override. The editor keeps its own colors for recovery.

- Choose a built-in or named palette and click Load to fill the draft. Save palette stores it by name in Themes\Palettes (*.palette.json).
- Save all / Load all use named collections of applied overrides in Themes\Collections (*.themes.json). Windows without overrides follow GHelper defaults.
- Apply to all copies the current draft. Bulk actions ask for confirmation, offer an extra export, and keep one automatic backup for Undo last bulk change.
- Settings live in %AppData%\GHelper\Themes. Themes do not include device or performance settings. Status colors and system dialogs may retain their original colors.

## CPU frequency limits (0.291.2)

Open Fans + Power → CPU → CPU frequency limits. AC and Battery each have a separate set of Silent, Balanced and Turbo targets, with MAX, MAX1 and MAX2 in MHz. Zero is unlimited. The selected editor profile is independent of the currently active profile; the Windows readout shows the active plan for the selected power source.

No targets are enabled by default. If migrating from Power Profile Manager 1.4, disable its startup and quit it; use Import missing presets to read its saved INI. The button appears only when the old INI exists and some of the six presets are missing from a readable configuration. Import preserves saved limits, including explicit zeros. Once all six presets exist, the button disappears. The module saves its own file under %AppData%\GHelper\frequency-limits.json and never modifies the old INI. Save / Apply stores the selected preset; Reset all AC/DC sets all three presets for the displayed source to zero. Unconfigured presets and custom profiles are left alone.

Monitoring continues while GHelper is in the tray. It only writes to the original Windows Balanced plan and pauses if the standalone manager is running. It never changes power plans, overlays, boost, wattage or fan curves. It waits for the profile to settle, verifies the three Windows settings, and retries on sustained clock excursions if HWiNFO Shared Memory Support is on and MAX and MAX1 are equal and positive. HWiNFO is optional. The diagnostic line and the existing GHelper log report guard actions, including backoff and failed read-back. Physical clock enforcement depends on CPU and OS behavior.

The module is tested with synthetic data; validation on the actual laptop is still required.
