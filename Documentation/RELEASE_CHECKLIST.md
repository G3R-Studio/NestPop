# INNEST — release candidate checklist (1.0.0)

## Android signing and build (Windows)
1. Keep the upload keystore outside the Git repository. Create it using Unity Player Settings > Publishing Settings > Keystore Manager if needed. Back it up securely. Do not send passwords in chat, commit files, or store secrets in scripts.
2. Install Android API 36 SDK and Android Build Support for Unity 6000.6.1f1.
3. Launch Unity directly from a local PowerShell session with process-only environment variables: INNEST_KEYSTORE (absolute path), INNEST_KEYSTORE_PASSWORD, INNEST_KEY_ALIAS, INNEST_KEY_PASSWORD. Enter passwords interactively, never as literal shell commands in history.
4. Run INNEST > Android > Release Preflight to check local prerequisites. Then use INNEST > Android > Build Signed Release AAB. Debug APK remains available separately. Archive any previous output you need before rebuilding: the script deletes the previous artifact at the target path. A cancelled or failed build is not a valid new release. The signed candidate is Builds/Android/INNEST-1.0.0-release-candidate.aab. Version code 17; increase for every subsequent uploaded release.
5. Inspect AAB signature, manifest, ABI, target SDK 36, permissions, native library 16 KB page alignment, bundletool validation and installation of generated APKs. Keep mapping and native symbols privately for crash investigation.
6. Upload to internal testing in Play Console; use Play App Signing. Debug-signed APK may need uninstall before installing a differently signed version. Preserve data first if needed.

## Publication gates
- Run the complete current EditMode suite and real Android smoke tests, including resume, daily/sprint, audio, haptics, two languages, safe area and sustained play.
- Verify actual binary and engine/SDK network/data behavior; complete Data safety form truthfully, not from assumptions. Verify backup behavior and permissions.
- Complete and host the privacy policy at a public URL; add in-app access before release.
- Verify publisher identity/contact and trademark availability for INNEST in intended territories; no clearance is claimed.
- Prepare actual screenshots, icon and feature graphic per STORE_LISTING.md.
- Complete content rating, target audience, ads declaration, app access, support contact, pricing/distribution and other Play Console declarations.
- Personal Play accounts created after 13 Nov 2023: closed test with at least 12 continuously opted-in testers for 14 days before applying for production access, where applicable.
- No production submission until gates pass.

## iOS (separate, not built on Windows)
- macOS/Xcode or supported Mac build environment, Apple Developer account, signing, bundle identifier, App Store Connect/TestFlight.
- Verify current SDK submission requirements, safe area, iOS haptics (not implemented), privacy manifests/required-reason APIs, app privacy answers, in-app privacy link, screenshots and review.
- iOS build and submission remain unverified.

## Official references
- https://support.google.com/googleplay/android-developer/answer/11926878
- https://support.google.com/googleplay/android-developer/answer/14151465
- https://support.google.com/googleplay/android-developer/answer/9866151
- https://developer.android.com/guide/practices/page-sizes
- https://developer.apple.com/app-store/review/guidelines/
- https://developer.apple.com/app-store/app-privacy-details/
