#!/usr/bin/env python3
"""Static guardrails for Bad Thef Auto's Android story, saves and city assets."""
from pathlib import Path
import math
import re
import sys

source = Path("unreal-mobile/src/main/java/com/markin/unrealmobile/MainActivity.kt")
text = source.read_text(encoding="utf-8")
errors = []

# The displayed mission state and persisted state must cover the same stage range.
if 'missionStage = root.optInt("missionStage", 0).coerceIn(0, 10)' not in text:
    errors.append("Saved missionStage is not clamped to the supported 0..10 range.")
if '.put("missionStage", missionStage)' not in text:
    errors.append("missionStage is not persisted.")
if '.put("storyVersion", 14)' not in text:
    errors.append("Story save version marker is missing or unexpectedly changed.")
if 'val style = item.optInt("style", 0).coerceIn(0, 12)' not in text:
    errors.append("Saved actor styles 11 and 12 are not preserved for mission vehicles.")
if ('val rawCampaignMarker' not in text or 'data.contains(' not in text or
        '"worldMode"' not in text or '"prologueComplete"' not in text or
        'data.contains("true")' not in text or
        'val shouldRecoverCampaign = rawCampaignMarker ||' not in text or
        'data.length > 8_000_000 || rawCampaignMarker' in text):
    errors.append("Truncated city campaign saves are not detected before editor fallback.")
for marker, label in (
    ("distance(it.x, it.z, -11.5f, -8.5f) < 0.75f", "legacy Repossession bike duplicate cleanup"),
    ("distance(it.x, it.z, 12.0f, -10.5f) < 0.75f", "legacy Complications SUV duplicate cleanup"),
):
    if marker not in text:
        errors.append(f"Save migration is missing {label}.")
if 'require(currentVersion in 1..4)' not in text:
    errors.append("The OBJ loader does not accept city expansion version 4.")
if 'cityExpansionVersion = root.optInt("cityExpansionVersion", 0).coerceIn(0, 4)' not in text:
    errors.append("Saved city expansion version is not preserved through version 4.")
if 'if (cityWorld && prologueComplete && cityExpansionVersion < 4)' not in text:
    errors.append("Existing city saves will not receive missing version 4 landmarks.")
for marker, label in (
    ("addStreetLamp(-3.4f, 20.8f)", "landmark street lighting"),
    ("addCivilian(-3.45f, 23.8f, 1f)", "landmark pedestrians"),
    ("addCityCar(-3.4f, 17.3f)", "landmark parked traffic"),
):
    if marker not in text:
        errors.append(f"Version 4 city migration is missing {label}.")

# storyText() must explicitly describe every supported post-prologue stage.
story = re.search(r'fun storyText\(\).*?return when \(missionStage\) \{(.*?)\n        \}', text, re.S)
if not story:
    errors.append("Could not locate the missionStage branch in storyText().")
else:
    stages = {int(n) for n in re.findall(r'^\s*(\d+)\s*->', story.group(1), re.M)}
    missing = sorted(set(range(11)) - stages)
    if missing:
        errors.append(f"storyText() has no explicit description for mission stages: {missing}")

# Activity lifecycle must stop and release held movement callbacks, and autosave
# serialization failures must not escape Android's onPause callback.
if "stopMovementActions.clear()" not in text:
    errors.append("Paused Activity retains obsolete movement callbacks.")
if "runCatching { renderer.save() }" not in text or "Autosave skipped; previous save was preserved" not in text:
    errors.append("onPause autosave is not protected against serialization failures.")

# Every active early-city objective must have a matching non-blocking navigation target.
for marker, label in (
    ("0, 3, 5 -> {", "Lamar objective navigation"),
    ("6, 7, 9 -> {", "Simeon return/contact navigation"),
    ("8 -> {", "marked De Santa SUV navigation"),
    ("1 -> objectiveKind = 19", "first vehicle objective navigation"),
    ("objectiveStyle = 11", "Repossession vehicle navigation"),
    ("if (objectiveKind >= 0)", "nearest-target selection for actor-based objectives"),
):
    if marker not in text:
        errors.append(f"Mission navigation is missing {label}.")

# Complications must be playable end-to-end, not left as a story placeholder.
for marker, label in (
    ("missionStage == 8 -> 12", "Simeon SUV vehicle restriction"),
    ("missionStage == 8 && nearest.style == 12", "SUV pickup mission transition"),
    ("missionStage == 7", "Simeon briefing interaction"),
    ("missionStage == 9", "Simeon vehicle return interaction"),
    ("actors.add(WorldActor(19, 12.0f, -10.5f, suv, paint = 2, style = 12))", "mission SUV spawn"),
    ("Заберёшь внедорожник у дома Де Санта.", "original Complications briefing"),
    ("СЛОЖНОСТИ ЗАВЕРШЕНЫ", "Complications completion"),
    ("missionStage in 6..9 && actors.none { it.kind == 27 && it.style == 12 }", "Simeon save recovery including post-Repossession saves"),
    ("missionStage in 8..9 && actors.none { it.kind == 19 && it.style == 12 }", "SUV save recovery"),
    ('7 -> "COMPLICATIONS: TALK TO SIMEON"', "Simeon mission HUD objective"),
    ('8 -> "COMPLICATIONS: FIND THE DE SANTA SUV"', "SUV mission HUD objective"),
    ('10 -> "COMPLICATIONS COMPLETE"', "completed mission HUD state"),
):
    if marker not in text:
        errors.append(f"Complications mission is missing {label}.")

# The first Los Santos pursuit should show a moving escape waypoint away
# from the nearest police unit, not a marker that leads the player toward danger.
if "if (missionStage == 2) {" not in text or "objectiveX = playerX + awayX / awayLength * 12f" not in text:
    errors.append("The first pursuit is missing its dynamic escape waypoint.")
# Hero handoffs must preserve the inactive protagonist and put Michael at the getaway car.
for marker, label in (
    ("actors.add(WorldActor(27, trevorX, trevorZ, style = 7))", "Trevor retained after Michael is freed"),
    ("playerX = car.x\n                                playerZ = car.z", "Michael positioned at the getaway vehicle"),
    ("michael.style = 7", "Trevor retained as the companion after the driver handoff"),
):
    if marker not in text:
        errors.append(f"North Yankton hero handoff is missing {label}.")

# Interrupted North Yankton saves must recover the actor/objective for the active checkpoint.
for marker, label in (
    ("Recover only the actors required by the saved North Yankton checkpoint.", "checkpoint recovery entry"),
    ("bagSpawns.forEach", "missing vault cash bag recovery"),
    ("if (actors.none { it.kind == 27 && it.style == 6 })", "Michael actor recovery"),
    ("if (actors.none { it.kind == 3 })", "active firefight enemy recovery"),
    ("10 -> if (actors.none { it.kind == 27 && it.style == 4 })", "hostage scene recovery"),
    ("12 -> if (actors.none { it.kind == 27 && it.style == 6 })", "funeral Michael recovery"),
    ("13 -> if (actors.none { it.kind == 6 && it.z > 4.0f })", "outer gate recovery"),
    ("Recover police independently: a save may retain enemies but lose police actors.", "independent bank-yard police recovery"),
    ("5, 15 -> if (actors.none {\n                        it.kind == 19 && distance(it.x, it.z, 0f, 7.2f) < 1.0f", "getaway car recovery at mission spawn"),
    ("distance(it.x, it.z, 0f, 7.2f) < 1.0f", "getaway recovery uses mission spawn rather than any traffic car"),
    ("distance(actor.x, actor.z, 0f, 7.2f) >= 1.0f", "prologue vehicle entry selects the designated getaway car"),
    ("it.kind == 19 && distance(it.x, it.z, 0f, 7.2f) < 1.0f", "stage-15 interaction targets the designated getaway car"),
):
    if marker not in text:
        errors.append(f"North Yankton save recovery is missing {label}.")

# The FIB ambush must recover missing actor records after interrupted saves.
if "if (dave == null && !ambushResolved && now - ambushStartNanos > 1_000_000_000L)" not in text:
    errors.append("The FIB ambush cannot recover a missing Dave actor.")
if "if (ambushResolved && actors.none { it.kind == 29 && it.style == 9 })" not in text:
    errors.append("The resolved FIB ambush cannot recover a missing Brad interaction target.")

# The North Yankton prologue must expose a live beacon for its key objectives.
for marker, label in (
    ("0 -> { objectiveKind = 27; objectiveStyle = 9 }", "Brad at the opening"),
    ("1 -> { objectiveKind = 27; objectiveStyle = 7 }", "Trevor planting the charge"),
    ("3 -> { objectiveKind = 2 }", "vault cash bags"),
    ("4 -> { objectiveKind = 27; objectiveStyle = 6 }", "Michael after the guard encounter"),
    ("7 -> { objectiveKind = 33 }", "the moving freight train"),
    ("9 -> { objectiveKind = 29; objectiveStyle = 9 }", "Brad's body after the ambush"),
    ("11 -> { objectiveX = -13.0f; objectiveZ = -15.0f }", "the snowfield escape"),
    ("12 -> { objectiveKind = 27; objectiveStyle = 6 }", "Michael at the funeral"),
):
    if marker not in text:
        errors.append(f"North Yankton navigation is missing {label}.")


# Normal gameplay must not expose the level-editor toggle; developer tools stay hidden
# behind a deliberate long-press gesture on the HUD.
if 'tool("DEV")' in text or 'title.setOnLongClickListener' not in text:
    errors.append("Developer/editor controls are exposed in the normal gameplay toolbar.")
if 'View.SYSTEM_UI_FLAG_FULLSCREEN' not in text or 'View.SYSTEM_UI_FLAG_HIDE_NAVIGATION' not in text:
    errors.append("Gameplay does not use immersive full-screen system-bar handling.")
if ("val cameraYawRadians = Math.toRadians(angleY.toDouble())" not in text or
        "val cameraPitchDegrees = (18f + (angleX + 25f) * 0.7f).coerceIn(6f, 55f)" not in text or
        "Matrix.setLookAtM(view, 0, cameraX, cameraY, cameraZ" not in text or
        "Matrix.rotateM(model, 0, angleY" in text):
    errors.append("Touch drag is not driving the third-person world camera orbit.")
if ("val inputRight = dx / inputLength * inputMagnitude" not in text or
        "val inputForward = -dz / inputLength * inputMagnitude" not in text or
        "val directionX = inputRight * movementCos - inputForward * movementSin" not in text):
    errors.append("Player movement is not normalized and camera-relative.")


# Vehicle silhouettes must include front/rear lamps and side mirrors.
for marker, label in (
    ("private val vehicleTailLampColor = floatArrayOf", "rear lamp material"),
    ("-1.245f", "rear lamp placement"),
    ("lampX * 1.65f", "side mirror placement"),
):
    if marker not in text:
        errors.append(f"Vehicle detailing is missing {label}.")

# Vehicle entry/exit interaction must avoid transient collection allocations on mobile.
for marker, label in (
    ("fun considerExit(candidateX: Float, candidateZ: Float)", "allocation-free safe exit probes"),
    ("if (!exitFound) return \"NO ROOM TO EXIT\"", "safe failure when all exit points are blocked"),
    ("var nearestDistance = 2.0f", "bounded nearest-vehicle search"),
    ("if (range < nearestDistance && hasClearShot(actor))", "nearest reachable vehicle selection"),
):
    if marker not in text:
        errors.append(f"Vehicle interaction is missing {label}.")
if "val exitCandidates = listOf(" in text or "actors.filter { actor ->\n            actor.kind == 19" in text:
    errors.append("Vehicle interaction still allocates temporary candidate/filter collections.")

# Driving must keep the player and occupied vehicle in sync while respecting world collisions.
for marker, label in (
    ("fun movePlayer(dx: Float, dz: Float): Boolean", "shared player movement entry point"),
    ("actorBlocksPosition(x, z, actor, driving)", "vehicle-aware obstacle collision checks"),
    ("(actor.kind != 19 || !driving || actor !== drivingVehicle)", "occupied vehicle excluded from self-collision"),
    ("drivingVehicle?.x = playerX", "occupied vehicle X position synchronization"),
    ("drivingVehicle?.z = playerZ", "occupied vehicle Z position synchronization"),
):
    if marker not in text:
        errors.append(f"Vehicle handling is missing {label}.")

# Stationary characters must have subtle idle breathing and weight-shift motion.
for marker, label in (
    ("val idleBreath = if (moving) 0f else sin(phase * 0.7f) * 0.012f", "idle breathing"),
    ("val idleSway = if (moving) 0f else sin(phase * 0.55f) * 2.8f", "idle weight shift"),
    ("0.46f + idleBreath", "breathing applied to the torso mesh"),
    ("armSwing + idleSway * side * 0.45f", "idle arm sway"),
):
    if marker not in text:
        errors.append(f"Character idle animation is missing {label}.")

# Campaign must not advertise rejected workshop/night-delivery branches.
for stale in ("СЛЕДЫ В МАСТЕРСКОЙ", "НОЧНАЯ ДОСТАВКА", "NIGHT DELIVERY", "FOLLOW THE YELLOW BEACON"):
    if stale in text:
        errors.append(f"Rejected mission remains visible: {stale}.")
if "Есть ещё одна мотоцикл" in text:
    errors.append("Lamar's motorcycle dialogue has incorrect Russian gender agreement.")
# Rejected placeholder jobs must not remain in dialogue or active mission logic.
for stale in ("следы в мастерской", "ночная доставка", "автобусный терминал", "запечатанную коробку", "deliveryVan", "NIGHT DELIVERY"):
    if stale.lower() in text.lower():
        errors.append(f"Rejected placeholder mission remains: {stale}.")

# Never add a remaining-police counter to combat UI.
if re.search(r'(?:ОСТАЛОСЬ|ОСТАЛОСЬ ПОЛИЦЕЙСКИХ|POLICE LEFT)\s*:?\s*\d+', text, re.I):
    errors.append("A forbidden remaining-police counter string was found.")

# The removed pickup stage must now have a real, recoverable vehicle objective.
if "МИССИЯ 2 — ВОЗВРАЩЕНИЕ УГНАННОГО" not in text or "missionStage == 4 && nearest.style == 11" not in text:
    errors.append("The Repossession mission is missing its vehicle objective or completion transition.")
if "МОТОЦИКЛ" not in text or "repossessionBike" not in text or "actor.style == 11" not in text:
    errors.append("The Repossession objective must be a motorcycle with a two-wheel visual.")
for stale, label in (
    ("REPOSSESSION: FIND THE MARKED CAR", "English motorcycle objective label"),
    ("машина на месте", "Lamar's motorcycle return dialogue"),
    ("тачка, которую нужно вернуть владельцу", "Lamar's motorcycle assignment dialogue"),
):
    if stale.lower() in text.lower():
        errors.append(f"Repossession still contains stale car wording: {label}.")


# Optional pickups must remain independent from campaign progression.
if not any(marker in text for marker in (
    "City pickups after the prologue are optional cash bonuses only.",
    "Optional city pickups do not control canonical story progression.",
)):
    errors.append("The optional-pickup/story-progression guard comment is missing.")

# Validate the bundled OBJ against the renderer's actual parser limits.
asset = Path("unreal-mobile/src/main/assets/city_expansion.obj")
if not asset.is_file():
    errors.append("The bundled city_expansion.obj asset is missing.")
else:
    group_count = 0
    group_vertex_count = 0
    group_faces = 0
    group_float_count = 0
    total_float_count = 0
    max_group_floats = 0
    total_faces = 0
    version4_groups = []
    for line_number, raw in enumerate(asset.read_text(encoding="utf-8").splitlines(), 1):
        line = raw.strip()
        parts = line.split()
        if not parts or parts[0].startswith("#"):
            continue
        if parts[0] == "o":
            if group_count and group_faces == 0:
                errors.append(f"OBJ group before line {line_number} contains no faces.")
            max_group_floats = max(max_group_floats, group_float_count)
            total_float_count += group_float_count
            group_count += 1
            group_vertex_count = 0
            group_faces = 0
            group_float_count = 0
            fields = line[2:].split("|")
            if len(fields) not in (4, 5):
                errors.append(f"Malformed positioned OBJ group at line {line_number}.")
            else:
                try:
                    x, z = float(fields[1]), float(fields[2])
                    kind = int(fields[3])
                    version = int(fields[4]) if len(fields) == 5 else 1
                    if not (math.isfinite(x) and math.isfinite(z) and abs(x) <= 40 and abs(z) <= 40):
                        errors.append(f"Invalid OBJ group position at line {line_number}.")
                    if kind not in (17, 18, 26) or version not in (1, 2, 3, 4):
                        errors.append(f"Unsupported OBJ group kind/version at line {line_number}.")
                    if version == 4:
                        version4_groups.append((fields[0], kind, x, z))
                except ValueError:
                    errors.append(f"Non-numeric OBJ group metadata at line {line_number}.")
        elif parts[0] == "v":
            if len(parts) < 4:
                errors.append(f"Malformed vertex at OBJ line {line_number}.")
                continue
            try:
                x, y, z = [float(value) for value in parts[1:4]]
                if not all(math.isfinite(value) for value in (x, y, z)) or abs(x) > 8 or not -2 <= y <= 9 or abs(z) > 8:
                    errors.append(f"Invalid vertex coordinate at OBJ line {line_number}.")
            except ValueError:
                errors.append(f"Non-numeric vertex coordinate at OBJ line {line_number}.")
            group_vertex_count += 1
            if group_vertex_count > 12_000:
                errors.append(f"OBJ group exceeds 12000 vertices at line {line_number}.")
        elif parts[0] == "f":
            if not 3 <= len(parts) - 1 <= 16:
                errors.append(f"Face vertex count is outside 3..16 at OBJ line {line_number}.")
                continue
            valid = True
            for token in parts[1:]:
                try:
                    raw_index = int(token.split("/", 1)[0])
                    resolved = raw_index - 1 if raw_index > 0 else group_vertex_count + raw_index
                    if resolved < 0 or resolved >= group_vertex_count:
                        valid = False
                        break
                except ValueError:
                    valid = False
                    break
            if not valid:
                errors.append(f"Invalid local face index at OBJ line {line_number}.")
            group_float_count += (len(parts) - 3) * 9
            group_faces += 1
            total_faces += 1
    max_group_floats = max(max_group_floats, group_float_count)
    total_float_count += group_float_count
    if not 1 <= group_count <= 64:
        errors.append(f"City OBJ has {group_count} groups; renderer supports 1..64.")
    expected_v4 = {
        ("VESPUCCI_CIVIC_LIBRARY_SHELL", 17, 0.0, 22.0),
        ("VESPUCCI_CIVIC_LIBRARY_GLASS", 18, 0.0, 22.0),
        ("VESPUCCI_CIVIC_LIBRARY_TRIM", 26, 0.0, 22.0),
        ("WESTSIDE_FILM_EXCHANGE_SHELL", 17, -24.0, 16.0),
        ("WESTSIDE_FILM_EXCHANGE_GLASS", 18, -24.0, 16.0),
        ("WESTSIDE_FILM_EXCHANGE_TRIM", 26, -24.0, 16.0),
        ("EAST_LOS_SANTOS_EMERGENCY_HUB_SHELL", 17, 24.0, -16.0),
        ("EAST_LOS_SANTOS_EMERGENCY_HUB_GLASS", 18, 24.0, -16.0),
        ("EAST_LOS_SANTOS_EMERGENCY_HUB_TRIM", 26, 24.0, -16.0),
    }
    if set(version4_groups) != expected_v4:
        errors.append("Version 4 city landmark groups are missing, duplicated or misplaced.")
    if group_count and group_faces == 0:
        errors.append("The final OBJ group contains no faces.")
    if max_group_floats > 300_000:
        errors.append(f"City OBJ group expands to {max_group_floats} floats; limit is 300000.")
    if total_float_count > 300_000:
        errors.append(f"City OBJ expands to {total_float_count} floats; total renderer limit is 300000.")
    if total_faces == 0:
        errors.append("City OBJ contains no usable geometry.")

# The RGB atlas must be present at the exact dimensions expected by the GLES2 loader.
texture_asset = Path("unreal-mobile/src/main/assets/city_materials.rgb")
expected_texture_bytes = 512 * 512 * 3
if not texture_asset.is_file():
    errors.append("The bundled city_materials.rgb texture atlas is missing.")
elif texture_asset.stat().st_size != expected_texture_bytes:
    errors.append(
        f"City material atlas size is {texture_asset.stat().st_size}; "
        f"renderer expects exactly {expected_texture_bytes} bytes."
    )

# Ensure materials are uploaded and actually assigned to roads, walls, glass and trim.
for marker, label in (
    ('assetManager.open("city_materials.rgb")', "texture asset loading"),
    ("GLES20.glTexImage2D(", "OpenGL texture upload"),
    ("GLES20.glGenerateMipmap(GLES20.GL_TEXTURE_2D)", "city texture mipmap generation"),
    ("City material mipmaps require positive power-of-two dimensions", "power-of-two mipmap safety"),
    ("OpenGL mipmap generation failed:", "separate mipmap error reporting"),
    ("OpenGL texture upload failed:", "separate texture upload error reporting"),
    ("GLES20.GL_LINEAR_MIPMAP_LINEAR", "mipmap-aware minification filter"),
    ("cityTextureEnabledHandle", "texture enable uniform"),
    ("val materialIndex = if (cityWorld && prologueComplete) when (actor.kind)", "Los Santos-only material toggle"),
    ("17 -> 0 // brick and weathered facade", "brick facade material"),
    ("18 -> 1 // reflective blue glass", "glass material"),
    ("14 -> 3 // asphalt road surface", "road material"),
    ("15, 26 -> 2 // concrete sidewalks and architectural trim", "concrete material"),
):
    if marker not in text:
        errors.append(f"Renderer is missing {label}.")

if text.count("varying mediump vec2 vTexCoord;") != 2:
    errors.append("Vertex and fragment shaders must use matching mediump texture-coordinate varyings.")

if errors:
    print("Bad Thef Auto validation FAILED:")
    for error in errors:
        print(f"- {error}")
    sys.exit(1)

print("Bad Thef Auto validation passed.")
print("Checked: save bounds/version, all 11 supported mission UI stages, no police-left counter,")
print("optional pickup isolation, v4 save migration, city OBJ integrity and live RGB texture materials.")
