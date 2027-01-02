from pathlib import Path
import json
import sys

ROOT = Path("bad-thef-auto-unity")
errors = []

def require(condition, message):
    if not condition:
        errors.append(message)

def read(relative):
    path = ROOT / relative
    require(path.is_file(), f"missing project file: {path}")
    return path.read_text(encoding="utf-8") if path.is_file() else ""

def balanced_delimiters(source, label):
    pairs = {"(": ")", "{": "}", "[": "]"}
    stack = []
    state = "code"
    escaped = False
    i = 0
    while i < len(source):
        ch = source[i]
        nxt = source[i + 1] if i + 1 < len(source) else ""
        if state == "line_comment":
            if ch == "\n":
                state = "code"
            i += 1
            continue
        if state == "block_comment":
            if ch == "*" and nxt == "/":
                state = "code"
                i += 2
            else:
                i += 1
            continue
        if state in ("string", "char"):
            if escaped:
                escaped = False
            elif ch == "\\":
                escaped = True
            elif (state == "string" and ch == '"') or (state == "char" and ch == "'"):
                state = "code"
            i += 1
            continue
        if ch == "/" and nxt == "/":
            state = "line_comment"
            i += 2
            continue
        if ch == "/" and nxt == "*":
            state = "block_comment"
            i += 2
            continue
        if ch == '"':
            state = "string"
            i += 1
            continue
        if ch == "'":
            state = "char"
            i += 1
            continue
        if ch in pairs:
            stack.append((ch, i))
        elif ch in pairs.values():
            if not stack or pairs[stack[-1][0]] != ch:
                errors.append(f"{label}: unexpected closing delimiter {ch} at {i}")
                return
            stack.pop()
        i += 1
    if stack:
        errors.append(f"{label}: unclosed delimiter {stack[-1][0]} at {stack[-1][1]}")
    if state in ("string", "char", "block_comment"):
        errors.append(f"{label}: unterminated {state}")

bootstrap = read("Assets/Scripts/BadThefAutoBootstrap.cs")
world = read("Assets/Scripts/GameWorld.cs")
mission = read("Assets/Scripts/MissionDirector.cs")
player = read("Assets/Scripts/PlayerController.cs")
car = read("Assets/Scripts/CarController.cs")
joystick = read("Assets/Scripts/MobileJoystick.cs")
android_build = read("Assets/Editor/AndroidBuild.cs")
version = read("ProjectSettings/ProjectVersion.txt")
manifest_text = read("Packages/manifest.json")

require("6000.0.30f1" in version, "Unity editor version must remain 6000.0.30f1")
try:
    manifest = json.loads(manifest_text)
    require("com.unity.ugui" in manifest.get("dependencies", {}),
            "Unity UI package com.unity.ugui is required by the HUD")
    require("com.unity.modules.particlesystem" in manifest.get("dependencies", {}),
            "built-in Particle System module is required by GameWorld snowfall")
except json.JSONDecodeError as exc:
    errors.append(f"Packages/manifest.json is invalid JSON: {exc}")

require("AddComponent<GameWorld>()" in bootstrap, "bootstrap must start GameWorld")
for name, source in [
    ("GameWorld.cs", world), ("MissionDirector.cs", mission),
    ("PlayerController.cs", player), ("CarController.cs", car),
    ("MobileJoystick.cs", joystick), ("AndroidBuild.cs", android_build)
]:
    balanced_delimiters(source, name)


for marker in [
    "BuildCharacterFace(root, characterName)", "BuildOutfitDetails(root, characterName)",
    '"Eye white"', '"Eye iris"', '"Eyebrow"', '"Nose"', '"Mouth"',
    '"Jacket lapel"', '"Jacket pocket"', '"Gloved hand"',
    '"Trevor"', '"Brad"', '"Michael"'
]:
    require(marker in world, f"character detail system is missing: {marker}")


for marker in [
    "Brad pale hoodie front", "Brad hoodie hood", "Brad open jacket front",
    "Brad short blonde side sweep", "bradHair", "bradPants",
    'capsule.radius = characterName == "Brad" ? 0.41f : 0.34f',
    "BuildBradOutfitDetails(root)"
]:
    require(marker in world, f"Brad-specific visual correction is missing: {marker}")
require("Brad tactical vest strap" not in world,
        "Brad should not use the tactical vest design from the inaccurate concept art")

for marker in [
    "BuildWinterTown()", "BuildBank()", "CreateSnowfall()",
    "FLECCA COUNTY BANK", "LUDENDORFF", "CreateCharacter(\"Michael\"",
    "CreateCharacter(\"Brad\"", "CreateCharacter(\"Trevor\"",
    "BuildCashBags()", "BuildDetonator()", "EnterGetawayCar()",
    "BuildObjectiveBeacon()", "SetObjectiveTarget(", "GetNextCashBagTarget(",
    "BankExitTarget", "EscapeRoadTarget",
    "CollectCashBags(", "BuildHeistWeapon", "RestoreCashBagProgress",
    "RestorePlayerPosition", "RestoreGetawayCarPosition", "PlaceTrevorAtCharge"
]:
    require(marker in world, f"world is missing required scene feature: {marker}")

for stage in [
    "TalkToBrad", "TrevorPlantsCharge", "DetonateVault",
    "CollectCash", "LeaveBank", "ReachGetawayCar",
    "DriveAway", "EscapeSegmentComplete"
]:
    require(stage in mission, f"mission sequence is missing state: {stage}")

for action in ["OpenVault()", "CollectCashBags", "EnterGetawayCar()",
               "SaveCheckpoint()", "LoadCheckpoint()", "PlayerPrefs.Save()"]:
    require(action in world or action in mission, f"mission interaction missing: {action}")

require("body.linearVelocity" in player and "body.MoveRotation" in player,
        "player must use Unity 6 Rigidbody movement and physics-driven turning")
require("Vector3.ClampMagnitude(" in player and
        "desiredDirection = (forward * input.y + right * input.x).normalized" not in player,
        "player movement must preserve analog joystick magnitude")
require("Screen.width * 0.13f, 92f, 142f" in joystick and
        "Screen.height * 0.065f, 42f, 56f" in joystick,
        "mobile controls must use compact touch buttons")
require("Physics.SphereCastNonAlloc" in player
        and "hitTransform.IsChildOf(Target)" in player,
        "third-person camera must ignore the player hierarchy during collision checks")
require("private readonly RaycastHit[] cameraHits = new RaycastHit[16]" in player,
        "third-person camera collision buffer must be declared before SphereCastNonAlloc use")
require("RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ" in player
        and "RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ" in world,
        "player rigidbody must allow yaw rotation while keeping tilt locked")
require("ApplyLimbSwing" in player and "LateUpdate()" in player,
        "player procedural walk/run animation is missing")
require("InitializeAnimationRig" in player and "leftLegRest" in player,
        "player animation rig must bind limbs and preserve their rest rotations")
require("CreateLimbPivot(" in world and "playerController.InitializeAnimationRig()" in world,
        "character joints must be created and bound after the model hierarchy exists")
require("IsSprinting" in player and "GUI.RepeatButton" in joystick,
        "mobile sprint control must be wired to player movement")
require("ConsumeInteractPressed" in joystick and 'GUI.Button(interactRect, "ACTION")' in joystick,
        "Android action button must expose a one-shot interaction press")
require("playerControls.ConsumeInteractPressed()" in mission,
        "prologue interactions must accept the Android action button")
require("SetInteractButtonVisible(false)" in mission,
        "mission action button must not be duplicated by the joystick UI")
require("Mathf.Max(124f, Screen.width * 0.27f)" in mission and "float height = 40f" in mission,
        "contextual action button must stay compact on mobile screens")
require("CollectedCashBagMask" in world and "RestoreCashBagMask" in world
        and 'SavePrefix + "bagMask"' in mission,
        "each cash bag pickup must persist and restore its exact identity")
require("RestoreVaultOpen()" in world and "world.RestoreVaultOpen()" in mission,
        "checkpoint loading must restore the vault without replaying its breach effect")
require("RestorePlayerRotation(float yaw)" in world and "RestoreGetawayCarRotation(float yaw)" in world,
        "checkpoint loading must restore player and car heading")
require("SetFacingRotation(Quaternion rotation)" in player
        and "controller.SetFacingRotation(rotation)" in world,
        "checkpoint restore must synchronize player physics and cached facing direction")
require('SaveFloat("playerYaw"' in mission and 'SaveFloat("carYaw"' in mission
        and 'LoadFloat("playerYaw"' in mission and 'LoadFloat("carYaw"' in mission,
        "checkpoint must persist player and car heading")
require("body.angularVelocity = Vector3.zero" in world,
        "checkpoint restoration must clear stale rigidbody angular velocity")
require("coastDeceleration" in car and "reverseFactor" in car,
        "car coasting and reverse steering must be configured")
require("particleShader == null" in world and "renderer.enabled = false" in world,
        "snowfall must fail safely when no supported particle shader is available")
require("velocity.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f)" in world
        and "velocity.y = new ParticleSystem.MinMaxCurve(-0.8f, -0.25f)" in world
        and "velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f)" in world,
        "snowfall velocity X/Y/Z curves must all be explicitly assigned in TwoConstants mode")
require("SetSprintButtonVisible(false)" in car and "SetInteractButtonVisible(false)" in car
        and "joystick.enabled = false" not in car,
        "vehicle joystick must stay enabled while on-foot buttons are hidden")
require("SetBrakeButtonVisible(true)" in car and "brakingDeceleration" in car
        and "joystick.IsBraking" in car,
        "vehicle controller must enable and consume the dedicated mobile brake")
require("IsBraking" in joystick and "SetBrakeButtonVisible(bool visible)" in joystick
        and 'GUI.RepeatButton(lowerButtonRect, "BRAKE")' in joystick,
        "mobile joystick must expose a hold-to-brake control for driving")
require("body.linearVelocity" in car, "car controller must use Unity 6 Rigidbody API")
require("SpeedKmh" in car and '" KM/H"' in car and "GUI.Label(panel" in car,
        "getaway car must display a live speedometer")
require("vehicleFovBoost" in player and "vehicle.SpeedKmh" in player
        and "viewCamera.fieldOfView" in player,
        "driving camera must respond smoothly to vehicle speed")
require('[MenuItem("Bad Theft Auto/Build Android APK")]' in android_build,
        "Android APK build menu command is missing")
require("Directory.CreateDirectory(\"Build\")" in android_build,
        "Android APK output directory must be created before building")
require("Input.GetKeyDown(KeyCode.E)" in mission, "keyboard interaction key E is missing")
require("if (world == null || world.Player == null || world.GetawayCar == null)" in mission,
        "mission Update must guard against missing runtime world references")
require("Подойди ближе к Брэду, чтобы поговорить." in mission
        and "Подойди ближе к машине, чтобы сесть за руль." in mission,
        "out-of-range interactions must explain how to reach their target")
require("E  ПОГОВОРИТЬ" in mission and "E  ДЕТОНАТОР" in mission
        and "E  СЕСТЬ В МАШИНУ" in mission,
        "contextual interaction button labels must match the current mission action")
require("Input.touchCount" in joystick, "Android touch joystick path is missing")
require("OnApplicationPause" in mission, "mobile pause save hook is missing")
require("OnApplicationQuit" in mission, "application shutdown save hook is missing")
require("RefreshObjectiveMarker" in mission, "mission must update the world-space objective beacon")
require("UIOrientation.LandscapeLeft" in android_build,
        "Android APK must default to landscape orientation")
require("allowedAutorotateToPortrait = false" in android_build,
        "Android APK must disable portrait auto-rotation")
require("ParticleSystemRenderMode" not in world,
        "use Unity default particle billboard mode; explicit enum causes a compile failure in this project")
require("TEST SCENE" not in mission.upper(), "temporary test mission label remains")
require("TestMarker" not in mission, "temporary waypoint mission remains")
require("ОСТАЛОСЬ:" not in world + mission, "police remaining counter must not be shown")

if errors:
    print("Unity prologue source validation FAILED:")
    for error in errors:
        print(" - " + error)
    sys.exit(1)

print("Unity prologue source validation PASSED")
print("- Unity 6000.0.30f1 project configuration")
print("- UGUI dependency for the mission HUD")
print("- North Yankton environment, bank and snowfall systems")
print("- Michael, Brad and Trevor runtime character models")
print("- robbery objective states through the getaway drive")
print("- Unity 6 movement APIs, Android touch joystick and mobile sprint control")
print("- procedural character limb animation while walking and running")
print("- runtime facial features, hair variations and layered character outfits")
print("- Brad-specific broad build, blond hair, tan jacket and pale hoodie")
print("- live world-space objective beacon follows the current story target")
print("- Android build defaults to landscape orientation")
print("- no leftover greybox test waypoint or police remaining counter")
