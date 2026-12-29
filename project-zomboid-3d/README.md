# Последние дни: Эпидемия (3D Android prototype)

A standalone Unity 3D survival prototype inspired by the systems-driven zombie survival genre. This is an original project and does not use Project Zomboid assets or code.

## Requirements
- Unity 2022.3 LTS
- Android Build Support (SDK, NDK and OpenJDK modules)
- Android device with OpenGL ES 3.0-capable GPU recommended

## Open
Open the `project-zomboid-3d` folder in Unity Hub. The prototype creates its test world at runtime, so no imported asset packs or manually-authored scene are required.

## Android build
1. In Unity Hub, install Android Build Support for Unity 2022.3.
2. Open **File → Build Settings**, choose **Android**, then **Switch Platform**.
3. Add the open scene (or create an empty scene and add it to Build Settings).
4. Set Orientation to Landscape Left in Player Settings.
5. Press **Build** to create an APK.

## Prototype controls
- Left virtual stick: move.
- Right side swipe: rotate camera.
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
