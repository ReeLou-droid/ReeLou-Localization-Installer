# Code signing policy

**Status: application preparation.** Free code signing from SignPath Foundation is sought; no certificate has been issued and no release is signed yet. This repository publishes only open-source installer code, documentation and original illustration, not translation data or proprietary game files.

- Project owner / maintainer and signing approver: ReeLou-droid.
- Changes from other contributors must be reviewed before release. Each eventual signing request requires approval by the project owner. Account MFA and SignPath origin verification must be enabled.
- All signing artifacts must originate from the exact published source and a verifiable hosted CI build. Product name: ReeLou Localization Installer. Version: identical metadata per build.
- The program does not transfer information to other networked systems. An update-checking feature, if introduced in the future, must be documented and under user control.
- Windows security features must remain enabled; no unsigned dependencies or workarounds are used.

Reference: https://signpath.org/terms and https://docs.signpath.io/trusted-build-systems/github .