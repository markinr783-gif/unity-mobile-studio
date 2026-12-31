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


## Blender Mobile 0.2.0

- Added a cylinder primitive alongside cube and sphere.
- Added per-object XYZ rotation controls and persisted rotation values in scene JSON.
- OBJ export now applies object rotation as well as scale and position.
- Selected object is highlighted in the viewport.
- AI Bridge accepts `add_cylinder`, `rotate_selected`, and `add` with `type: "cylinder"`.

## Direct Android share bridge

The editors can now receive AI Bridge command JSON through Android's **Share** menu:
1. Ask ChatGPT to prepare a JSON command block for Blender Mobile or Unreal Mobile.
2. Use Android's Share action for that text and choose the matching editor.
3. The editor recognises the shared JSON, validates the command batch, applies it, and saves the scene/level.

The in-app **AI Bridge → Передать сцену** action still sends the current editor state out to ChatGPT. This is a share-sheet handoff, not continuous remote control or an always-on MCP connection.

## Bank level workflow

The editor apps now include a starter kit for the **Bad Thef Auto** bank prologue:
1. In **Blender Mobile**, tap **Bank Props** to generate the lobby blockout: floor, walls, teller counters, glass, vault, benches, ATMs and simple character blockouts.
2. Tap **Export OBJ** and save the kit.
3. In **Unreal Mobile**, tap **Import OBJ** and select that file. Large OBJ kits are automatically fitted to the level viewport.
4. You can also tap **Bank Scene** in Unreal Mobile to build a standalone low-poly bank blockout directly, without transferring a file.

AI Bridge commands:
- Blender: `{"version":1,"commands":[{"op":"build_bank_props"}]}`
- Unreal: `{"version":1,"commands":[{"op":"build_bank"}]}`

These are editable blockout assets made from the apps' built-in primitives, not final production-quality character or environment meshes.

## AI Bridge (copy/paste mode)

Both apps include an **AI Bridge** panel. This first bridge works without an API key:
- **Share scene** sends a compact JSON description through Android's share sheet. Choose ChatGPT, or copy the text and paste it into your chat.
- Ask ChatGPT to prepare commands for the relevant app.
- Paste the returned JSON into **AI Bridge** and tap **Run**.

Command format:
\`\`\`json
{"version":1,"commands":[{"op":"add","type":"cube"},{"op":"move_selected","x":1,"y":0,"z":0}]}
\`\`\`

Blender commands: \`add\` (\`cube\` / \`sphere\`), \`add_cube\`, \`add_sphere\`, \`duplicate\`, \`delete\`, \`material_next\`, \`move_selected\`, \`scale_selected\`, \`rotate_view\`, \`save\`.

Unreal commands: \`add\` (\`wall\` / \`coin\` / \`enemy\`), \`add_wall\`, \`add_coin\`, \`add_enemy\`, \`toggle_grid\`, \`toggle_lighting\`, \`new_level\`, \`play_toggle\`, \`start_play\`, \`stop_play\`, \`move_player\`, \`save\`.

The app validates commands and limits each batch to 100 operations. This is a manual ChatGPT-to-app bridge, not a live remote MCP connection. Direct live connections require a compatible ChatGPT workspace and an HTTPS MCP endpoint or Secure MCP Tunnel; those are not available in every plan or mobile surface.


The AI Bridge debug APKs use a `.bridge` application-id suffix, so they can be installed alongside the original editor builds without replacing their app data.


## Bad Thef Auto — free-roam city prototype (0.2.0)

The Unreal Mobile editor now includes a first playable city sandbox:
- **City World** builds a low-poly downtown blockout with cross streets, sidewalks, lane markings, buildings, windows, trees, parked cars and collectible pickups.
- **Drive** toggles an on-foot / vehicle movement mode. The player model changes to a car and movement speed increases.
- The follow camera tracks the player while exploring the larger city area.
- Movement, pickups and city obstacles are available in Play mode. Use the on-screen arrows to explore.

This is an original low-poly open-world prototype, not a copy of GTA V assets, characters, missions or story. It is an early city-blockout milestone, not yet a full-scale open-world game.


## Bad Thef Auto 0.2.2 — playable city opens automatically

The launcher now starts directly in a playable city session on first launch, rather than the old sparse editor test level. Older saved editor levels without a city-world marker are migrated to the city start. Saving a city session preserves its city-world marker. The City World and New Level controls also restart the playable city.


## Bad Thef Auto 0.2.3 — isolated Android package

This build uses the distinct Android application ID `com.markin.badthefauto.city`, allowing it to be installed alongside earlier prototype packages without an update/signature collision.


## Bad Thef Auto 0.3.0 — city activity update

- Populated the starter city with civilian pedestrians, street-threat targets and a patrol car.
- Civilians move slowly around nearby sidewalks.
- Clearing a nearby threat with **Fire** raises the wanted level (up to five stars).
- The patrol car follows the player while wanted; close contact drains health and respawns the player when health reaches zero.
- HUD displays health, wanted level and collectible progress.
- Health, wanted level, vehicle state and city map are included in local saves.

This remains a compact OpenGL ES prototype; NPC and police behaviour is deliberately lightweight and the city is still a small blockout.


## Bad Thef Auto 0.4.0 — expanded city and vehicle interaction

- City map expanded with an outer ring of additional blocks, buildings, streets and sidewalks.
- Added extra parked cars and pickups across the outer district.
- **Drive** enters the nearest parked car when the player is close and exits the current car when pressed again.
- The occupied parked-car mesh follows the player while driving; pedestrian movement is blocked by nearby parked cars.
- Two traffic cars cruise along the central avenue and loop at the map edges.
- Higher wanted levels call in up to three pursuing police cars.
- The Android package ID remains `com.markin.badthefauto.city` so this version updates the previous 0.3.x app.


## PC Game Studio Mobile 0.1.0

A third, independent Android app module is available at `pc-game-studio/`. It provides a PC-style workspace on an Android phone:

- Home workspace with shortcuts to the scene editor, code editor, project files and build information.
- Lightweight 3D-style scene viewport with cube, sphere, plane, camera and light objects.
- Object selection, duplicate/delete operations, and editable X/Y/Z position and scale.
- JavaScript source editor that saves `main.js` content inside the project.
- Local project JSON save/load and share-sheet export.
- Dedicated GitHub Actions workflow: **PC Game Studio Android APK**. It builds `PC-Game-Studio-debug.apk` and uploads it as the `PC-Game-Studio-Android-APK` artifact.

Build locally with:

```bash
gradle --no-daemon :pc-game-studio:assembleDebug
```

**Scope of 0.1.0:** this is an original lightweight Android development workspace, not an x86 PC emulator and not Windows. It does not run desktop Unity/Unreal or execute JavaScript yet. The viewport is a lightweight 3D-style scene preview; a full runtime, real 3D rendering pipeline, asset importer and APK packaging from inside the app are future milestones.


## PC Game Studio Mobile 0.2.0 — Desktop shell

The Android app now opens into a PC-style desktop instead of the previous in-app home screen:
- Desktop wallpaper and labeled shortcuts.
- Start menu with app launchers.
- Bottom taskbar with pinned tools and an Android clock.
- Separate app window with minimize, maximize and close controls.
- Projects, scene editor, code editor, file explorer and build information open inside the desktop window.
- Shortcut layout compacted for landscape phone displays.

The existing project editor, scene manipulation, save/load and export flows remain available inside their desktop launchers.


## PC Game Studio Mobile 0.3.0 — Window and project workflow improvements

- App windows can be moved by dragging the title bar, minimized, maximized and restored.
- Android Back closes the Start menu first, then returns from an app window to the desktop.
- Code editor contents are saved when switching apps, minimizing/closing the editor, or returning to the desktop.
- Project file list now includes rename and delete actions with confirmation.
- Fixed Unicode project filenames so Russian/Cyrillic names remain stable across app restarts.
- Added migration lookup for projects saved by earlier builds with timestamp-based filenames.
- Prevented duplication from exceeding the 300-object scene limit.
- Creating a project with an existing filename now asks before replacing it.


## PC Game Studio Mobile 0.4.0

- Desktop now launches in Android immersive full-screen mode, hiding the status and navigation bars; system bars can be temporarily revealed with the Android edge gesture.
- Added a Windows EXE area to the desktop and Start menu.
- Users can choose an `.exe` document through Android's system picker and save a private copy in the app.
- Added a guarded "try to open" handoff to an installed compatible app when one is registered.
- Important limitation: Android does not execute Windows EXE files natively. Wine/x86 compatibility runtime is not bundled, so this release provides EXE selection/import and handoff only, not a built-in Windows emulator.


## PC Game Studio Mobile 0.5.0

- Added a Windows EXE shortcut to the taskbar and made the window's app icon draggable along with its title.
- EXE imports are now limited to 512 MB, copied through a temporary file, and checked for the Windows MZ/PE executable signature before being accepted.
- The EXE screen identifies common PE targets (x86, x64, ARM32, ARM64), shows the imported file size, and restores the imported file from app-private storage after restart.
- Duplicate imported filenames receive a unique suffix instead of overwriting an earlier file.
- Windows execution is still not built in: this is safe import and PE inspection, not a Wine/Box64 runtime.


## PC Game Studio Mobile 0.6.0

- Project loading now validates project names, script size, object coordinates, scale and numeric values before replacing the active scene.
- Invalid or duplicate object IDs are repaired during import; unsupported object types are safely normalized.
- Project saves use a temporary file and backup/restore flow to reduce the risk of losing the previous save if writing is interrupted.
- New scene objects receive UUID-based identifiers to avoid collisions when objects are created rapidly.


## PC Game Studio Mobile 0.7.0

- Fixed duplicate object identifiers when duplicating scene objects; copies now use UUIDs.
- Added validation before saving: project name, script length, object count, object names, finite coordinates, position limits and scale limits.
- Added a 2 MB input-file limit before reading a project JSON file to avoid excessive memory use from malformed or oversized files.


## PC Game Studio Mobile 0.8.0

- Scene inspector now allows renaming objects and editing their rotation as well as position and scale.
- Added validation for object names, scale and rotation before applying changes.
- Scene object creation, duplication and deletion now save automatically.
- Duplicated objects keep their names within the supported 64-character limit and their positions within the scene coordinate range.
- The active code editor now saves when the app is sent to the background.


## PC Game Studio Mobile 0.9.0

- Added two-finger pinch zoom to the scene viewport, with a safe zoom range from 55% to 240%.
- The viewport displays the current zoom percentage.
- One-finger dragging continues to orbit the scene; a multi-touch gesture no longer accidentally selects an object.


## PC Game Studio Mobile 0.10.0

- Scene inspector now shows object scale and rotation alongside position.
- Object selection hit testing follows the current viewport zoom level, making taps more predictable when zoomed in or out.


## PC Game Studio Mobile 0.11.0

- Fixed deleting the currently open project: the workspace now switches to a fresh, uniquely named project instead of keeping deleted project data active in memory.
- Prevents later editor autosaves from silently recreating the project file that the user deleted.


## PC Game Studio Mobile 0.12.0

- Scene object rotation is now applied to the visible object geometry in the viewport.
- Selection outlines and object labels remain upright so the inspector feedback stays readable.

## PC Game Studio Mobile 0.13.0

- Improved scene object selection: tap targets now follow each object's visible center and scale instead of using a fixed offset and a zoom-inflated hit radius.
- Small objects are less likely to steal taps from nearby larger objects, and zooming no longer makes distant objects easier to select.

## PC Game Studio Mobile 0.14.0

- Added a compact scene-editor layout for narrow phone screens: the object list becomes a horizontal strip, the viewport keeps the main available area, and inspector actions move below it.
- Kept the wider-screen three-column editor layout for larger displays.
- The scene toolbar remains horizontally scrollable so its actions do not get clipped on small screens.

## PC Game Studio Mobile 0.15.0

- Project rename now uses a uniquely named temporary file to avoid collisions with stale temporary files.
- Renaming validates the source project size and schema before changing anything.
- When renaming the active project in place, the original is moved to a temporary backup first and restored if the replacement cannot be committed.
- If moving a project to a new filename fails, the new copy is cleaned up and the original is preserved.


## PC Game Studio 0.18.0

- Scene mutations (add, delete, duplicate and edit) now roll back in-memory changes if saving fails, instead of leaving the editor showing changes that will disappear after restart.

## PC Game Studio 0.17.0

- Saving now rejects invalid object IDs, unsupported object types and out-of-range materials instead of writing project data that would be altered on reload.
- Loading now rejects a missing or malformed `objects` array and invalid object types/materials instead of silently replacing scene content with defaults. This protects projects from silent data loss.

## PC Game Studio 0.16.0

- Follow-up build fix: project save/load functions now explicitly return their success result from the `try` expression.

- Project loading now reports success/failure to its callers; an invalid or damaged project no longer navigates away from the file list.
- Startup migration only removes the legacy project file after the migrated copy has been saved successfully.
- Project export now stops if saving fails, instead of potentially exporting stale on-disk data.


## PC Game Studio 0.21.0

- Material picker now lets you choose Stone, Glass, Grass, Neon or Metal directly instead of cycling through the list.
- Added distinct viewport accents for glass, grass, neon and metal while preserving the saved material index.
- Material changes use the scene's existing save-and-rollback transaction.
