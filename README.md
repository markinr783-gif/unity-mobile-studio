# Android 3D Editors

Two independent Android-native editor prototypes:

- **Blender Mobile** — a mobile 3D modeling workspace prototype.
- **Unreal Mobile Editor** — a mobile world-building/game-editor prototype.

Both projects are original Kotlin Android applications using OpenGL ES 2.0. They are not official ports of Blender or Unreal Editor.

## Build APKs
Run the GitHub Actions workflow **Build Android Editors** manually, or push to `main`.
The workflow builds two debug APKs and uploads them as the artifact `android-editors-debug`.

## Current prototype scope
This first scaffold establishes two separate installable Android applications and a GPU-rendered viewport. Modeling tools, scene objects, touch camera controls, project save/load, materials, animation, and gameplay systems are planned next.
