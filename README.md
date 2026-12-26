# ReeLou Localization Installer
Open-source unofficial Windows installer engine for community game localizations (first supported target: Warhammer 40,000: Rogue Trader). MIT license applies only to the installer source, associated documentation and original decorative artwork in this repository. Game files, localization catalogs, translations, font assets and game binaries are **not included** and are not licensed by this repository. This project is not affiliated with Owlcat Games or Games Workshop.

## v1.0.0.351 (Rogue Trader)
- Finds Steam libraries and supports manual folder selection against a verified Steam manifest.
- Refuses incompatible Steam build, game version, depot and unrecognized file hashes.
- Validates the separate authorized payload; backs up and replaces only the four known localization-related files. Preserves unrelated files and mods.
- Recovers interrupted transactions and restores exact pre-install files, with integrity checks.
- No network access, telemetry, dynamic downloads, or security-setting changes.

## Build and verification
On Windows, run `./Build.ps1` from PowerShell. The .NET Framework 4 compiler included with Windows builds the executable and runs the synthetic test suite. No third-party packages are necessary. The build directory contains the EXE and local test output. The release executable expects the separate authorized `payload` directory alongside it. The payload is intentionally absent from this repository and must be obtained from its authorized distributor.

The current candidate is unsigned. Do not disable Smart App Control, import untrusted signing certificates or bypass Windows protections to run it. A trusted signature has not yet been granted.

## Code signing policy
See [CODE_SIGNING.md](CODE_SIGNING.md) for signing status and release responsibilities. The free SignPath Foundation application is planned, not approved yet.

## Privacy and safety
The program operates on user-selected local directories; it does not transmit information to other networked systems. It verifies files before changing them and asks for confirmation before replacing or restoring game files. Exit the game before performing an installation. If the game updates, wait for an installer/payload release that explicitly supports the new build. Future update integration requires agreement with the localization distributor and will validate release metadata, compatibility and payload integrity before offering installation.