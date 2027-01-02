# Bad Theft Auto — Unity migration

**Unity:** 6000.0.30f1  
**Target:** Android ARM64 and Windows Editor  
**Engine:** Unity 6, C#  
**Rendering:** built-in renderer prototype

## Playable North Yankton opening segment

- Snow-covered road, pine trees, winter houses, street lights and a bank interior.
- Player-controlled Michael with a third-person follow camera.
- Separate low-poly stand-ins for Brad, Trevor, a bank guard and hostages; the three heist characters carry visible prop rifles.
- Story sequence: speak to Brad → Trevor plants the charge → detonate the vault → collect three money bags → leave the bank → reach the getaway sedan → drive away.
- Russian mission objectives and original dialogue captions.
- A pulsing world-space objective beacon follows the current target through the bank sequence and getaway drive.
- Keyboard and Android joystick input; E/Space or the on-screen interaction button. The interaction button names the current action (talk, detonate or enter the car), and displays a proximity hint when the player is too far away.
- Analog movement speed from the mobile stick, compact touch buttons and a camera collision buffer that ignores the player hierarchy.
- Checkpoint restoration synchronizes the player's physics rotation and movement controller, preventing the character from snapping back to an old heading.
- The getaway car has a live km/h speedometer, and the follow camera widens its field of view subtly as speed increases.
- PlayerPrefs checkpoint saving, including current stage, collected bags and player/car positions; saves on pause and quit.

## Controls

**On foot (Editor):** WASD / arrows to move, Left Shift to sprint, E or Space to interact.  
**On foot (Android):** left MOVE stick, ACTION button to talk/use/interact, SPRINT button to run.  
**Driving:** WASD / arrows or the left MOVE stick to steer and accelerate; a dedicated BRAKE button is shown on Android, and on-foot ACTION and SPRINT buttons are hidden while driving. The car displays a live km/h speedometer; the camera widens slightly as speed increases.

## Open and build

Extract the archive, then in Unity Hub choose Add → Add project from disk and select this folder. Use Unity 6000.0.30f1.

Install Android Build Support, Android SDK & NDK Tools and OpenJDK from Unity Hub. Then use **Bad Theft Auto → Build Android APK** in the Unity menu; the build is saved to `Build/BadTheftAuto.apk`. Android builds default to landscape, with both landscape sides allowed.

## Honest status

This is an early playable vertical slice of the opening bank sequence, not a finished prologue. Characters and vehicles are original low-poly procedural stand-ins made from Unity primitives. The police pursuit, train collision, FIB ambush, Trevor's escape, funeral sequence, polished character rigs, final assets, full animation, sound design and the later campaign still need implementation and testing. Save/load code exists for this opening segment but needs in-editor playtesting. No device build or complete editor playtest is claimed by this source update.
