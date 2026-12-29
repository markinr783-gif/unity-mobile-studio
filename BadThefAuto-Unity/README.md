# Bad Thef Auto — Unity Android port

This is the separate Unity project track. The existing Kotlin/OpenGL Android app remains untouched until the Unity build is proven stable.

## Project
- Unity Editor: 6000.3.0f1
- Target: Android APK, landscape
- Application ID: `com.markin.badthefauto.city`
- Initial version: 0.15.0 (version code 21)
- Build entry point: `BuildScript.BuildAndroid`

## Cloud build
GitHub Actions workflow: `.github/workflows/unity-android.yml`

Add these repository Actions secrets before running the workflow:
- `UNITY_LICENSE` — Unity license file contents (serial/activation details as required by Unity licensing)
- `UNITY_EMAIL`
- `UNITY_PASSWORD`

Do not commit license files, passwords, or activation credentials. The first cloud build cannot authenticate until the required secrets are configured.

## Current milestone
A generated 3D city block, third-person capsule controller, follow camera, and basic touch movement controls. This is a technical foundation, not the finished story game.
