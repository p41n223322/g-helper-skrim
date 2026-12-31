# GHelper SkriM

Unofficial Windows x64 modification of [G-Helper v0.291](https://github.com/seerge/g-helper/tree/v0.291). See [original documentation](docs/README.md) and [license](LICENSE). The upstream project does not publish or sign these builds.

## Update channel

Use the GHelper.exe from this repository's stable SkriM releases with .NET 10 Desktop Runtime x64. Keep the executable in a trusted directory writable only by trusted users. Back up your settings and quit the original app before switching. Both versions use the same configuration. Do not run them together.

The first check runs on opening the settings window or within 45 seconds of launch. Checks repeat every 12 hours with a one-hour retry after failure. Click the version to check now. The existing skip_updates option disables scheduled checks.

Only newer stable skrim-vX.Y.Z releases from this repository are eligible. The updater checks the numeric repository ID, asset URL, GitHub Actions uploader, SHA-256 from the release API, length and executable version. This trusts GitHub and the repository maintainers. There is no independent code-signing certificate. Protect write access and review workflow changes.

A curved arrow means the new build is ready for the next start. An exclamation mark indicates a failed check or installation. To roll back, exit, disable automatic updates with skip_updates set to 1 in the GHelper configuration and restore GHelper.exe.previous as GHelper.exe.

## Development

Run dotnet run --project tests/UpdateTests.csproj with .NET SDK 10. Run SkriM release on the public repository's default branch with an increasing three-part version. The workflow injects the repository name and ID. Local builds without these values ignore updates.

Before general use, test consecutive releases on Windows in a separate trusted folder, check that the first process remains running, restart, verify the displayed version and test restoring the backup. No user configurations or performance logs belong in this repository.
