# Blender Mobile + Unreal Mobile

Two Android-native creative tools designed to work together on a phone.

- **Blender Mobile** — create a small 3D scene from cubes and spheres, duplicate or delete objects, change materials, save the project locally, and export the geometry as an OBJ file.
- **Unreal Mobile** — build a simple 3D level, add walls, coins and enemies, import an OBJ model exported from Blender Mobile, save the level, and test it in Play mode.

## Phone-only workflow

1. Open **Blender Mobile** and create the model using **Add Cube** / **Add Sphere**. Use **Duplicate**, **Delete** and **Material** to shape the scene.
2. Tap **Export OBJ** and save the file in Downloads or another folder you can find.
3. Open **Unreal Mobile**, tap **Import OBJ**, and choose the exported file.
4. Add walls, coins or enemies. Tap **Play / Edit** and use the on-screen arrows to move the green player, avoid enemies and collect coins.
5. Tap **Save** in either app to store the current project on the phone.

## Build APKs

The GitHub Actions workflow named **Build Blender and Unreal Android APKs** runs on pushes to the main branch or can be started manually. It uploads both debug APKs as the **Blender-Unreal-Android-APKs** artifact.

## Scope

These are original Android prototypes built with Kotlin and OpenGL ES 2.0, not official ports of Blender or Unreal Engine. The OBJ pipeline currently transfers basic triangle geometry; advanced materials, textures, rigging, animation timelines, scripting graphs and production game packaging are not included yet.
