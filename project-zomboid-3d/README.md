# Последние дни: Эпидемия (3D Android prototype)

A standalone Unity 3D survival prototype inspired by the systems-driven zombie survival genre. This is an original project and does not use Project Zomboid assets or code.

## Requirements
- Unity 2022.3 LTS
- Android Build Support (SDK, NDK and OpenJDK modules)
- Android device with OpenGL ES 3.0-capable GPU recommended

## Open
Open the `project-zomboid-3d` folder in Unity Hub. The prototype creates its test world at runtime, so no imported asset packs or manually-authored scene are required.

## Android build

### Build from Unity Editor
1. In Unity Hub, install Unity **2022.3.62f3** with Android Build Support (SDK, NDK and OpenJDK).
2. Open **File → Build Settings**, choose **Android**, then **Switch Platform**.
3. Confirm `Assets/Scenes/Bootstrap.unity` is enabled in Build Settings.
4. Press **Build** to create the APK.

### Build in Unity Build Automation (cloud)

There are two cloud build paths. **Unity Build Automation** is the phone-friendly option: it runs the Unity Editor on Unity's cloud machines, so you do not need Unity Hub or a local `.ulf` license file on your Android phone. Alternatively, the repository includes a manual GitHub Actions workflow for users who have a Unity license secret configured.

One-time setup in [Unity Dashboard](https://dashboard.unity.com/):

1. Open **Development → Build Automation → Get started**.
2. In **Source control**, connect the public Git repository `https://github.com/markinr783-gif/unity-mobile-studio.git`. Select GitHub if you want to authorize through GitHub, or use the manual Git setup for the public repository.
3. Create a build configuration with these exact values:
   - **Target name:** `LastDays-Android`
   - **Branch:** `feature/project-zomboid-android`
   - **Project subfolder path:** `project-zomboid-3d`
   - **Unity version:** `2022.3.62f3` (manual selection; auto-detection previously returned a GitHub Contents 404 for this nested project)
   - **Platform:** Android
   - **Build output:** APK (leave **Build app bundles (.aab)** disabled)
   - **Signing:** leave the custom keystore disabled for a test build so Unity uses debug signing.
4. Save the configuration, then open **Build history** and press **Build**.

The scene `Assets/Scenes/Bootstrap.unity` is already listed in `ProjectSettings/EditorBuildSettings.asset`. The app identifier is `com.riverton.lastdays`, and the Android target SDK is set to API 34 by the editor setup script.

After the first successful cloud build, the APK will be available from the build result in Unity Dashboard. You can enable **Auto-build** later to build after future Git commits. Check **Manage organization → Usage allowance** before repeated builds; Unity DevOps has a shared free allowance, and additional build minutes or artifact storage may be billed.

This Unity Dashboard route is independent of GitHub Actions. If you prefer GitHub Actions, configure the `UNITY_LICENSE` repository secret and run **Actions → Last Days - Android APK → Run workflow**. The workflow builds a Release ARM64/IL2CPP APK, removes any stale APK before building, checks the APK archive and required ARM64 libraries, then uploads the artifact for 30 days.

## Prototype controls
- Main menu: press **НАЧАТЬ ИГРУ** to begin.
- Left virtual stick: move.
- Right side swipe: rotate camera in third-person mode.
- **КАМЕРА: 3D / ИЗОМЕТРИЯ**: switch between third-person and isometric views.
- RUN: toggle sprint.
- ATTACK: melee strike.
- Desktop testing: WASD / arrow keys and right mouse drag.

## Current prototype content

- Runtime-generated 3D town with walk-in interiors, school survivor camp, pharmacy, hospital, underground service tunnel, industrial fuel depot, old bus station and northern radio relay station.
- Third-person and isometric survivor controls, virtual joystick, camera touch input and responsive mobile HUD.
- Persistent infected AI with line-of-sight checks, sound investigation, crowd separation, melee damage and stealth.
- Survival stats for health, hunger, thirst and stamina, with food, water, medicine and ammunition pickups.
- Searchable mission objects, persistent loot state, saved player position and campaign progress.
- Playable story chains for the campaign prologue and chapters 1–10: first radio contact, survivor camp, pharmacy, red zone, hospital evidence, underground tunnel, industrial fuel recovery, bus repair, Lena's radio signal recovery and the northern checkpoint evacuation.
- Android-friendly runtime geometry and quality settings; optional imported character prefabs use primitive fallback models if missing.

## Current development status

All ten chapter chains are wired to world triggers, searchable objectives, HUD navigation and PlayerPrefs save/load. Chapter 7's alarm emits sound pulses until the panel is disabled. Chapter 8 restores the evacuation bus by finding its battery, two engine parts and a route sheet. Chapter 9 powers the radio relay, recovers Lena's signal and obtains the beacon coordinates. Chapter 10 now builds the northern checkpoint, requires the player to restore its generator, fire a signal flare and open the animated evacuation gate; the completed campaign state is saved.

Chapter 10 has a playable finale, but fully authored cutscenes, branching dialogue, long-term choice consequences and the four alternative campaign endings are not yet implemented. The C# syntax and mission-progression checks run in GitHub Actions; they do not replace opening the project in Unity Editor and testing the build on a physical Android device.

## Story continuation

The first campaign outline is in [`STORY_RU.md`](STORY_RU.md). A complete ten-chapter sequel, **«Последние дни II — Северный рубеж»**, with branching outcomes and carry-over choices, is documented in [`STORY_SEQUEL_RU.md`](STORY_SEQUEL_RU.md). These are narrative design documents; the sequel missions are not yet implemented in gameplay.

## Android APK release build

The Android release entry point is `Assets/Editor/AndroidBuild.cs`. It builds the enabled scenes as a standalone ARM64 APK using IL2CPP and writes:

`Build/Android/LastDays-Android.apk`

To run the GitHub Actions workflow, add a valid Unity license file as the repository Actions secret `UNITY_LICENSE`, then open **Actions → Last Days - Android APK → Run workflow**. The workflow caches Unity's Library folder and uploads the APK as a 30-day artifact. It does not claim that a device test has passed; install and test the artifact on a physical Android device before release.
