#!/usr/bin/env python3
"""Static guardrails for Bad Thef Auto's Android story/save state."""
from pathlib import Path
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

if errors:
    print("Bad Thef Auto story validation FAILED:")
    for error in errors:
        print(f"- {error}")
    sys.exit(1)

print("Bad Thef Auto story validation passed.")
print("Checked: save bounds/version, all 13 mission UI stages, no police-left counter, optional pickup isolation.")
