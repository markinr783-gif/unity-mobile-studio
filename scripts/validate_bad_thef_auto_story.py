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
if 'missionStage = root.optInt("missionStage", 0).coerceIn(0, 12)' not in text:
    errors.append("Saved missionStage is not clamped to the supported 0..12 range.")
if '.put("missionStage", missionStage)' not in text:
    errors.append("missionStage is not persisted.")
if '.put("storyVersion", 11)' not in text:
    errors.append("Story save version marker is missing or unexpectedly changed.")

# storyText() must explicitly describe every supported post-prologue stage.
story = re.search(r'fun storyText\(\).*?return when \(missionStage\) \{(.*?)\n        \}', text, re.S)
if not story:
    errors.append("Could not locate the missionStage branch in storyText().")
else:
    stages = {int(n) for n in re.findall(r'^\s*(\d+)\s*->', story.group(1), re.M)}
    missing = sorted(set(range(13)) - stages)
    if missing:
        errors.append(f"storyText() has no explicit description for mission stages: {missing}")

# Never add a remaining-police counter to combat UI.
if re.search(r'(?:ОСТАЛОСЬ|ОСТАЛОСЬ ПОЛИЦЕЙСКИХ|POLICE LEFT)\s*:?\s*\d+', text, re.I):
    errors.append("A forbidden remaining-police counter string was found.")

# Optional pickups must remain independent from campaign progression.
if "City pickups after the prologue are optional cash bonuses only." not in text:
    errors.append("The optional-pickup/story-progression guard comment is missing.")

# Validate the bundled OBJ before Gradle packages it. This catches malformed
# indices, NaN/Infinity coordinates, empty groups and geometry-limit regressions.
asset = Path("unreal-mobile/src/main/assets/city_expansion.obj")
if not asset.is_file():
    errors.append("The bundled city_expansion.obj asset is missing.")
else:
    vertex_count = 0
    group_count = 0
    group_faces = 0
    group_float_count = 0
    max_group_floats = 0
    total_faces = 0
    for line_number, raw in enumerate(asset.read_text(encoding="utf-8").splitlines(), 1):
        parts = raw.split()
        if not parts or parts[0].startswith("#"):
            continue
        if parts[0] == "o":
            if group_count and group_faces == 0:
                errors.append(f"OBJ group before line {line_number} contains no faces.")
            max_group_floats = max(max_group_floats, group_float_count)
            group_count += 1
            group_faces = 0
            group_float_count = 0
            group_fields = raw.strip()[2:].split("|")
            if len(group_fields) not in (4, 5):
                errors.append(f"Malformed positioned OBJ group at line {line_number}.")
            else:
                try:
                    position = [float(value) for value in group_fields[1:4]]
                    if not all(math.isfinite(value) for value in position):
                        errors.append(f"Non-finite OBJ group position at line {line_number}.")
                    if len(group_fields) == 5 and not group_fields[4].isdigit():
                        errors.append(f"Invalid OBJ group version at line {line_number}.")
                except ValueError:
                    errors.append(f"Non-numeric OBJ group position at line {line_number}.")
        elif parts[0] == "v":
            if len(parts) != 4:
                errors.append(f"Malformed vertex at OBJ line {line_number}.")
                continue
            try:
                coords = [float(value) for value in parts[1:]]
                if not all(math.isfinite(value) for value in coords):
                    errors.append(f"Non-finite vertex coordinate at OBJ line {line_number}.")
            except ValueError:
                errors.append(f"Non-numeric vertex coordinate at OBJ line {line_number}.")
            vertex_count += 1
        elif parts[0] == "f":
            if len(parts) < 4:
                errors.append(f"Face with fewer than three vertices at OBJ line {line_number}.")
                continue
            for token in parts[1:]:
                try:
                    index = int(token.split("/", 1)[0])
                    if index <= 0 or index > vertex_count:
                        errors.append(f"Invalid face index at OBJ line {line_number}.")
                        break
                except ValueError:
                    errors.append(f"Invalid face index at OBJ line {line_number}.")
                    break
            face_float_count = (len(parts) - 3) * 9
            group_float_count += face_float_count
            group_faces += 1
            total_faces += 1
    max_group_floats = max(max_group_floats, group_float_count)
    if not 1 <= group_count <= 64:
        errors.append(f"City OBJ has {group_count} groups; renderer supports 1..64.")
    if group_count and group_faces == 0:
        errors.append("The final OBJ group contains no faces.")
    if max_group_floats > 300_000:
        errors.append(f"City OBJ group expands to {max_group_floats} floats; limit is 300000.")
    if vertex_count == 0 or total_faces == 0:
        errors.append("City OBJ contains no usable geometry.")

if errors:
    print("Bad Thef Auto validation FAILED:")
    for error in errors:
        print(f"- {error}")
    sys.exit(1)

print("Bad Thef Auto validation passed.")
print("Checked: save bounds/version, all 13 mission UI stages, no police-left counter,")
print("optional pickup isolation, and city OBJ groups/vertices/faces/index/mesh limits.")
