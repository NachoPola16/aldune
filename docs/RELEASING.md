# Publishing a version

> **Language:** the notes of each release and its title (“Aldune for Android x.y.z”) are written in **English**, like the README. The linked install guide is `https://github.com/NachoPola16/aldune#install` (anchor `#install`).

## Versions and tags

- The version lives in `src/Aldune/Aldune.csproj` (`Version`, `AssemblyVersion`, `FileVersion`).
- When a `v*` tag is pushed, `.github/workflows/release.yml` runs the tests, builds the portable and the
  installer (Inno Setup) and creates the GitHub Release with both.
- **Two jobs, with different permissions.** `build` (Windows) builds, tests, signs if applicable and uploads what is going to be published as the artifact
  `release-files`; it only has `contents: read` (and `actions: read`, which SignPath needs to read its artifacts). `publish` (Ubuntu)
  only downloads that artifact and runs `gh release create`; it is the only one with `contents: write` and it builds and installs nothing from third parties.
  That way a NuGet or Chocolatey package compromised during the build does not have at hand a token that can write to the repository.
  The release file names and `SHA256SUMS.txt` do not change. Inno Setup is installed with a pinned version and `--require-checksums`
  (Chocolatey refuses if the package carries no checksum for a non-HTTPS download; Inno Setup's is HTTPS).
- **CI** (`ci.yml`) has two jobs: `build-and-test` (Windows: .NET) and `android` (Ubuntu, JDK 21: `./gradlew test`, which includes the parity
  with `tests/vectors/`, and `:app:assembleDebug`). The Android one uses no emulator and signs nothing: the release APK is still built locally.
- **Pre-release**: the tag **must contain a hyphen** (`v0.99.0-rc1`); only then is it published as a
  pre-release. GitHub does not offer it as the latest version and the app's update notice
  ignores it. A tag without a hyphen (`v0.99.0`) comes out as a normal version and is offered to all users.
- **A pre-release carries a lower number than the final one** (`0.99.0` in the `.csproj`, tag
  `v0.99.0-rc1`, before `1.0.0`): the update notice compares numbers, so whoever
  installed the pre-release gets the notice for the final one.

**A 3.x.y release cut while `main` is already on the next major (3.4.0, 3.4.1).** `main` keeps the number of the version to come (4.0.0) and the release is cut from a
branch made from `main` where **only the numbers change**: `Version`/`AssemblyVersion`/`FileVersion` in `Aldune.csproj`, `versionName` and **`versionCode`** in
`android/app/build.gradle.kts`, and the «What's new» entry of the version to come renamed to the number being published (so whoever updates sees the news). The tag goes on that
commit (`git tag v3.4.1 <commit>`, then push the tag; the branch is not pushed). `versionCode` must be higher than every APK already published (3.4.0 used 24, 3.4.1 uses 25, 3.4.5 uses 26, 3.4.6 uses 27, 3.5.0 uses 28, 3.5.1 uses 29, 3.6.0 uses 30, 3.6.1 uses 31, 3.6.2 uses 32, 3.7.0 uses 33, 3.7.1 uses 34, 3.7.2 uses 35, 3.7.5 uses 36),
the final 4.0.0 needs **37 or more**. Its «What's new» entry lists what came after the last published version on each platform.

**3.5.1 is published** (2026-11-29, night): Windows `v3.5.1` (branch `release-3.5.1`, `f008751`) and Android `android-v3.5.1` (branch `release-android-3.5.1`, `da7ece6`, `versionCode` 29), cut from local branches (only the two tags were pushed; `main` is not). It holds the hooks fix, the per-note delete rule («delete after X», `completedTasks` 3 + `completedTasksDelay`), the editor and sync-reading fixes of the security review and the fix for the Android sync stuck on «Syncing…». It went out without trying the sync fix on the phone, the automatic deletion in the Android editor or the Moonlight close: if one fails, cut a 3.5.2 from these branches. The family has to update Windows and Android together (an older version that edits a note with the rule drops it). If `secret-guard` blocks the server update because the command names the `.env`, run `update-sync-server.sh` without `ALDUNE_ENV_FILE` (it uses the same file by default).
**3.7.2 (2026-12-21).** Windows `v3.7.2` and Android `android-v3.7.2` share commit `a15353c`.
Both clients now keep the history of earlier 3.x releases on `main`. For the next release, append each platform's new entry
there before branching. Check that the Android entry uses the published code, including when a release only changes one platform.
When both platforms ship together, point both tags at the same release commit and publish Windows first.
The Android release uses code 35.

**3.7.5 (2026-12-22).** Both tags share commit `86d7808`. Cut from `main` with everything in it (sync fixes and the dock designs), as a step before 4.0.0. Same procedure as 3.7.2:
one commit for both tags, Windows first. Android uses code 36 and development uses 37. In the next development version, list only
changes made since the last published version of each platform.

**3.7.6 (2026-12-22), Windows only.** Tag `v3.7.6` on the local branch `release-3.7.6`, one commit on top of `main` that only changes the numbers in
`Aldune.csproj`. Android stays at 3.7.5 (code 36): nothing changed there, nor in the sync server.

**3.7.7 (2026-12-23).** Windows `v3.7.7` and Android `android-v3.7.7` share one commit on `main`; no release branch, since `main` already carries the number. Android uses code 37.

**Every version carries its «What's new» entry** (from Windows 2.7.0 and Android 1.3.0 on). After an update the app shows, once, the news of the versions the person skipped (never on a fresh install); Settings → About reopens it. Before tagging, add the entry:
- Windows: the strings (all eight languages) in `src/Aldune/Resources/Strings.cs` (`WhatsNew<version><topic>`) and one line in `src/Aldune/Resources/WhatsNew.cs`.
- Android: rows `whatsnew_<version>_<topic>` in `android/strings.tsv` (then `python android/scripts/gen_strings.py`) and one line in `android/app/src/main/kotlin/app/aldune/ui/WhatsNew.kt`.
Two or three short lines per version, only what a person will notice (the full list is the GitHub release). `WhatsNewPlan` (Core and `android/text`, twin tests) decides what to list.

Steps:

```powershell
# 1. Version number in Aldune.csproj, tests green
dotnet test Aldune.slnx -c Release
# 2. Commit and push to main
git push origin main
# 3. Tag and follow the workflow until it finishes green
#    pre-release: git tag v0.99.0-rc1   (with a hyphen)
#    final:       git tag v1.0.0
git tag v1.0.0
git push origin v1.0.0
gh run watch
```

The Windows release carries six files (four before 3.6.0; the last two are the signed update manifest, see below): the installer, the x64 portable, the ARM64 portable and `SHA256SUMS.txt` (generated by the
`Generate checksums` step of the workflow, after signing if signing is active, with the SHA-256 of the other three). If the name or the
number of release files changes, the “Install” list of `README.md` and `README.es.md` has to be updated. A Windows tag with a hyphen
(`-rc`) publishes them too: delete it afterwards with `gh release delete <tag> --cleanup-tag`.

### Updating from inside the app (signed manifest)

From 3.6.0 the update notice has an **Update** button (installed copies only; a portable copy still opens the release page). It
downloads `Aldune-Setup-X.Y.Z.0.exe`, checks it against `update-manifest.json` + `update-manifest.sig` and runs it silently. Design and
trust model: `docs/specs/2026-12-09-in-app-update-design.md`.

- The workflow's `sign-manifest` job writes and signs the manifest with the repository secret **`UPDATE_SIGNING_KEY`** (PKCS#8 ECDSA
  P-256, base64) using `scripts/sign-update-manifest.ps1`. A **stable** tag fails if the secret is missing; a pre-release (hyphen)
  goes out without a manifest and the app falls back to the page.
- The app trusts only the public keys compiled into `UpdateManifest.TrustedKeys` (the active key and an **offline reserve**).
  The script refuses a secret that is not the private half of one of them. The reserve's private key is never put in GitHub.
- **Rotate or retire a key**: keep the new public key in `TrustedKeys`, remove the old one, publish a version signed with a key the
  *installed* version still trusts (the reserve), then move the secret. Whoever only has a version that trusts a compromised key
  must install the next one by hand from GitHub.
- **Manual settings (not in git)**: create the `release` environment (Settings → Environments; optionally require your approval),
  store the secret there or in the repository, and protect `v*` tags with a ruleset so only the owner can create them. Also limit the
  environment's «Deployment branches and tags» to those protected tags: the signing job runs the script of the tagged commit, so a
  tag pushed from a modified branch could otherwise print the key.
- Check a signed release locally: download its `Aldune-Setup-*.exe`, `update-manifest.json` and `update-manifest.sig`, and verify with
  `UpdateManifest.Verify` (the Core tests show how) or just let a 3.6.0 install update from it.

After every release the own sync server also has to be updated (see
`scripts/update-sync-server.sh` and `docs/SYNC.md`, “Updating the server from Git”).

## Android: signed APK

> **Unattended publishing (optional).** `guardar-clave-android.ps1` (next to the publishing scripts, outside the repository) stores the signing
> password once, encrypted for your Windows user with DPAPI, in `%USERPROFILE%\.aldune-keystore.dpapi`; the publishing script then runs without
> asking. Anything running as your user on that PC can decrypt it, so run it with `-Quitar` when you do not need it. The keystore itself still
> never leaves your machine.

Android **has no workflow**: the APK is built and signed locally and uploaded by hand to a GitHub Release. The tag is
`android-v0.1.0-rcN` (with a hyphen: it comes out as a pre-release) and it does not trigger the Windows workflow, which only looks at `v*`.

1. Version in `android/app/build.gradle.kts`: raise `versionCode` by 1 and change `versionName` (`0.1.0-rc10`). Commit and push
   to `main` (the APK comes from that tree: do not build with unpushed changes).
2. Tests: `./gradlew test` from `android/` (JDK 21; see `CONTRIBUTING.md`).
3. Build and sign, in PowerShell, from `android/`. The keystore (`.jks`) **is not in the repository** and neither is its
   password: they go in your password manager. The password is asked for with `Read-Host`, so it is not written in any
   file or in the history:

   ```powershell
   cd <repo>\android
   $env:JAVA_HOME = "C:\Program Files\Eclipse Adoptium\jdk-21.0.12.101-hotspot"
   $env:ALDUNE_KEYSTORE = "<real path of the keystore>.jks"      # it is not the debug.keystore in ~\.android
   $pw = Read-Host "Aldune signing password" -AsSecureString
   $env:ALDUNE_KEYSTORE_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($pw))
   # Only if they are not the usual ones: $env:ALDUNE_KEY_ALIAS (default "aldune") and $env:ALDUNE_KEY_PASSWORD (default, the keystore's)
   ./gradlew :app:assembleRelease
   Copy-Item app\build\outputs\apk\release\app-release.apk .\aldune-0.1.0-rcN.apk
   Remove-Item Env:ALDUNE_KEYSTORE_PASSWORD, Env:ALDUNE_KEYSTORE
   ```

   Without those variables the build comes out **unsigned** (`app-release-unsigned.apk`): that is what F-Droid and
   verification builds need, and it cannot be installed.
4. Verify before publishing:

   ```powershell
   (Get-FileHash .\aldune-0.1.0-rcN.apk -Algorithm SHA256).Hash.ToLower()
   & "$env:LOCALAPPDATA\Android\Sdk\build-tools\36.0.0\apksigner.bat" verify --verbose --print-certs .\aldune-0.1.0-rcN.apk
   ```

   It has to say `Verifies`, a single signer and the **usual certificate SHA-256 fingerprint**
   (`a10d33e76b3e3bc82333f44815824d54e6f99f6e7b2183cacae212c9dd348d37`). If it is another, it was signed with another key and Android will not
   install the APK over the previous version. `aapt2 dump badging` confirms `versionCode` and `versionName`.
5. Publish (it is an outward-facing action: confirm it): tag and pre-release with the APK attached and, in the notes, the APK's SHA-256 and
   the certificate fingerprint, so whoever downloads it can check them:

   ```powershell
   gh release create android-v0.1.0-rcN .\aldune-0.1.0-rcN.apk --target main --prerelease --title "Aldune for Android 0.1.0-rcN" --notes-file notes.md
   ```

**Stable Android version (`0.1.0`, without `-rcN`).** It is published the same way, but with tag `android-v0.1.0`, **without** `--prerelease` and with
`--latest=false`, and **after** the Windows one that is due: that way “the latest” (`releases/latest`) stays the Windows one and the
Windows apps keep notifying. Check at the end with `gh release list` that the “Latest” row is the Windows release (`v3.x`) and not the Android one:

```powershell
gh release create android-v0.1.0 .\aldune-0.1.0.apk --target main --latest=false --title "Aldune for Android 0.1.0" --notes-file notes.md
```

**Why the Android one comes out as a pre-release.** The Windows app looks for updates in `releases/latest`
(`ReleaseUpdateChecker`), which returns the latest version that is **not** a pre-release. If an Android release (tag
`android-v…`) were one, it would become “the latest” and the Windows apps would stop notifying about new versions until the next
Windows release. While the version is `0.1.0-rcN`, besides, “pre-release” is the honest label. When Android moves to a
stable version there are two ways out: publish it with `gh release create … --latest=false` (it is not marked as latest) or make the
checker look at the list of releases and only the `v*` tags (that requires a Windows version).

**Update from inside the app (4.0.0).** The notice's **Update** button installs the APK itself (design and trust model:
`docs/specs/2026-12-09-android-in-app-update-design.md`). For that the release must carry an asset named exactly `aldune-<version>.apk`
(GitHub then adds its SHA-256 `digest`, which the app compares); a differently named file only gets the release page. The publishing
script must never be run with `-PupdateTestBase` / `-PupdateTestApi`.

Pitfalls: the keystore path has to be the real one (an example `C:\PATH\...` fails in `validateSigningRelease`); the APK is
kept out of git (`.gitignore` ignores `android/*.apk`); and an Android-only version does not need to update the sync
server, which only changes with the Windows ones and the server.

### Dependency verification (Android)

`android/gradle/verification-metadata.xml` pins the SHA-256 of each Gradle dependency: if an artifact changes at its origin, the build
fails instead of putting it in the APK. When **adding or raising a dependency** (or the Android/Kotlin plugin) it has to be regenerated from `android/`:

```powershell
./gradlew --write-verification-metadata sha256 test :app:assembleDebug :app:assembleRelease :app:lintDebug
git checkout ../tests/vectors/kotlin-output.json   # the test regenerates the nonces
```

And review the XML diff (only the new components should appear). On .NET there is no reliable equivalent: CI fails if any dependency
has a known vulnerability (`dotnet list package --vulnerable --include-transitive`); NuGet lockfiles were tried and
were not satisfied in locked mode.

## Signing the executable with SignPath

> **Status (2026-09-28)**: the application to SignPath Foundation was **rejected** for lack of
> public visibility of the project (stars, forks, external references). It can be requested again
> later; until then the versions come out unsigned. When requesting again, restore the
> “Code signing policy” section of the READMEs (it is in git history, before 2026-09-28).

Without a signature, Windows SmartScreen warns about an “unknown publisher” when downloading the installer. SignPath
Foundation signs open-source projects for free, as long as they are built from the
public repository on GitHub Actions (so they can verify that what is signed comes from the published code).

The workflow is already prepared and **turns on by itself** when **all** of these variables and the
repository secret exist (GitHub → Settings → Secrets and variables → Actions). If any is missing, it
publishes unsigned.

| Type | Name | Value |
|---|---|---|
| Secret | `SIGNPATH_API_TOKEN` | API token of a SignPath CI user |
| Variable | `SIGNPATH_ORGANIZATION_ID` | Id of the organization in SignPath |
| Variable | `SIGNPATH_PROJECT_SLUG` | Project slug (for example `aldune`) |
| Variable | `SIGNPATH_POLICY_SLUG` | `release-signing` (or `test-signing` to try it) |
| Variable | `SIGNPATH_EXE_CONFIGURATION_SLUG` | Artifact configuration for `aldune.exe` |
| Variable | `SIGNPATH_SETUP_CONFIGURATION_SLUG` | Artifact configuration for the installer |

How to get them:

1. Apply for the free signing at <https://signpath.org/apply> with the public repository and the license
   (GPL-3.0). Check their current terms first (for example, what they ask for if the app is sold on
   another channel). What they require of the repository is already there: the “Code signing policy” section of the READMEs
   (attribution, roles and privacy), the option to turn off the new-version check, and the
   name and version in the metadata of the `.exe` and the installer. If the roles change (another
   person with commit or signing-approval permission), that section has to be updated. They ask for
   two-step verification on GitHub and on SignPath.
2. Once accepted, in SignPath: create the project, connect it to the GitHub repository as a
   *Trusted Build System*, create a CI user and its token, and the two artifact configurations
   (a single `.exe` for `aldune.exe` and another for the Inno Setup installer).
3. Put the values of the table in GitHub. The next tag already comes out signed.
