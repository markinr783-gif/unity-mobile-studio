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

The recommended phone-friendly build path is **Unity Build Automation**. It runs the Unity Editor on Unity's cloud machines, so you do not need Unity Hub or a local `.ulf` license file on your Android phone.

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

This cloud path replaces the old GitHub Actions/GameCI workflow because that workflow required a Unity Personal `.ulf` license secret, which is not practical to create from a phone.

## Prototype controls
- Main menu: press **НАЧАТЬ ИГРУ** to begin.
- Left virtual stick: move.
- Right side swipe: rotate camera in third-person mode.
- **КАМЕРА: 3D / ИЗОМЕТРИЯ**: switch between third-person and isometric views.
- RUN: toggle sprint.
- ATTACK: melee strike.
- Desktop testing: WASD / arrow keys and right mouse drag.

## Included in this first playable slice
- Runtime-generated 3D town block with houses, road, trees and abandoned cars.
- Third-person survivor controller and mobile HUD.
- Basic infected AI that chases and attacks nearby player.
- Health, hunger, thirst and stamina simulation.
- Collectible food, water, medkit and ammo.
- First story objective: gather food and water, then reach the radio mast.

## Roadmap
1. Add proper character and infected models, animation controller and sound.
2. Add inventory, item interaction, loot containers and crafting.
3. Add firearms, ammunition, stealth and zombie hearing/visibility.
4. Add safehouse construction, sleep, weather and day/night cycle.
5. Expand the campaign with survivor NPCs, dialogue, branching missions and endings.

This is an early greybox prototype. Placeholder geometry is intentionally used so the project remains lightweight and can be iterated before final art production.

## Story continuation

The first campaign outline is in [`STORY_RU.md`](STORY_RU.md). A complete ten-chapter sequel, **«Последние дни II — Северный рубеж»**, with branching outcomes and carry-over choices, is documented in [`STORY_SEQUEL_RU.md`](STORY_SEQUEL_RU.md). These are narrative design documents; the sequel missions are not yet implemented in gameplay.
