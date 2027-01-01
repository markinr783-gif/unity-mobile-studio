# Bad Theft Auto — Unity migration

This is a **separate Unity project**. The existing Kotlin/OpenGL Android prototype remains untouched in the parent repository under `unreal-mobile/`.

## Editor

- Unity 6.0.30f1 (matches the installed editor version)
- Target: Android
- Language: C#
- Rendering: built-in renderer (initial prototype)
- Input: Android on-screen movement joystick plus WASD/arrow keys and Shift sprint in the Editor

Open this folder as a Unity project. On editor load, the editor setup script creates `Assets/Scenes/BadThefAuto.unity` and registers it as the startup scene. The runtime bootstrap then creates a temporary procedural city block, player capsule, follow camera, and the first prologue objective.

## Current milestone

- Unity project skeleton and package manifest.
- Runtime-generated city block for a quick first playable test.
- Basic third-person movement and camera follow.
- A visible pulsing green prototype waypoint and mission HUD.

## Important status

This is the **first migration foundation**, not a completed GTA-scale game. The existing campaign document remains the source of truth for the 69-mission original story. The current milestone does not yet contain final character models, vehicles, touch controls, voice acting, the full North Yankton sequence, or the full campaign.

## Next implementation stages

1. Replace the placeholder city block with optimized modular city assets and lighting.
2. Add Android touch controls, vehicle controller, interaction system, and save data.
3. Rebuild the prologue as a staged mission with dialogue, cinematic camera shots, objectives, and scripted events.
4. Implement campaign missions incrementally from the existing 69-mission design.
5. Use the Unity Android GitHub Actions workflow; it requires UNITY_LICENSE, UNITY_EMAIL, and UNITY_PASSWORD repository secrets.
