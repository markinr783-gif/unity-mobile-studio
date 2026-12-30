from pathlib import Path
import sys

from tree_sitter import Language, Parser
import tree_sitter_c_sharp

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOT = ROOT / "project-zomboid-3d" / "Assets" / "Scripts"
EDITOR_ROOT = ROOT / "project-zomboid-3d" / "Assets" / "Editor"

language = Language(tree_sitter_c_sharp.language())
parser = Parser(language)

files = sorted(set(SOURCE_ROOT.rglob("*.cs")) | set(EDITOR_ROOT.rglob("*.cs")) )
if not files:
    print(f"No C# source files found under {SOURCE_ROOT}")
    sys.exit(1)

failed = False

def walk_nodes(node):
    yield node
    for child in node.children:
        yield from walk_nodes(child)

for path in files:
    source = path.read_bytes()
    tree = parser.parse(source)
    if tree.root_node.has_error:
        failed = True
        print(f"\nSYNTAX ERROR: {path.relative_to(ROOT)}")

        stack = [tree.root_node]
        while stack:
            node = stack.pop()
            if node.type == "ERROR" or node.is_missing:
                start = node.start_point
                end = node.end_point
                excerpt = source[node.start_byte:node.end_byte].decode("utf-8", errors="replace")
                print(
                    f"  {node.type} at {start.row + 1}:{start.column + 1}"
                    f" - {end.row + 1}:{end.column + 1}: {excerpt[:160]!r}"
                )
            stack.extend(reversed(node.children))

if failed:
    print("\nC# syntax validation failed.")
    sys.exit(1)


print(f"C# syntax validation passed: {len(files)} source files parsed without errors.")

# Guard the chapter hand-off and searchable-object progression against regressions.
bootstrap_path = SOURCE_ROOT / "GameBootstrap.cs"
bootstrap = bootstrap_path.read_text(encoding="utf-8")
mission_requirements = {
    "industrial district is created with the world": "BuildIndustrialDistrict();" in bootstrap,
    "industrial entrance starts the mission": "ReachIndustrialDepot()" in bootstrap and "IndustrialDepotEntranceTrigger" in bootstrap,
    "alarm emits noise while active": "game.EmitNoise(transform.position, 34f, 1.4f);" in bootstrap,
    "alarm can be silenced": "industrialAlarmDisabled = true;" in bootstrap,
    "alarm stops emitting noise after the panel is disabled":
        "public bool IndustrialAlarmActive => industrialMissionStarted && !industrialAlarmDisabled;" in bootstrap
        and "if (game == null || !game.IndustrialAlarmActive) return;" in bootstrap,
    "three fuel containers exist": bootstrap.count('CreateSearchableContainer("Канистра топлива') == 3,
    "dispatch log gates the return trip": '"industrial_dispatch_log"' in bootstrap and "industrialDispatchNoteFound = true;" in bootstrap,
    "chapter seven progress is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in (
            "IndustrialMissionStarted",
            "IndustrialAlarmDisabled",
            "IndustrialFuelCanistersFound",
            "IndustrialDispatchNoteFound",
            "IndustrialMissionCompleted",
        )
    ),
    "chapter seven progress resets on new game": "industrialMissionStarted = false;" in bootstrap
        and "industrialFuelCanistersFound = 0;" in bootstrap
        and "industrialMissionCompleted = false;" in bootstrap,
    "chapter seven search is not blocked by the chapter six completion flag":
        "if (!schoolCampReached || undergroundMissionReturned) return false;" not in bootstrap,
    "mission tracker remains active after the bus chapter":
        "if (!schoolCampReached || busMissionCompleted) return false;" not in bootstrap
        and "if (!schoolCampReached || campaignCompleted) return false;" in bootstrap,
    "bus station is built with the world": "BuildBusStation();" in bootstrap and "private void BuildBusStation()" in bootstrap,
    "bus station trigger starts chapter eight": "ReachBusStation()" in bootstrap and "BusStationTrigger" in bootstrap,
    "battery and two engine parts are searchable": bootstrap.count('CreateSearchableContainer("Деталь двигателя') == 2
        and '"bus_battery"' in bootstrap and '"bus_engine_part"' in bootstrap,
    "route sheet is gated behind engine repair": '"bus_route_map"' in bootstrap and "busEnginePartsFound >= 2" in bootstrap,
    "bus chapter returns to camp and completes": "busMissionCompleted = true;" in bootstrap
        and "busRouteMapFound && !busMissionCompleted" in bootstrap,
    "bus chapter state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in ("BusMissionStarted", "BusBatteryFound", "BusEnginePartsFound", "BusRouteMapFound", "BusMissionCompleted")
    ),
    "bus chapter state resets on new game": "busMissionStarted = false;" in bootstrap
        and "busEnginePartsFound = 0;" in bootstrap and "busMissionCompleted = false;" in bootstrap,
    "persistent infected IDs include the bus station": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(49f, 1f, 78f), 37);" in bootstrap,
    "relay station is built with the world": "BuildRelayStation();" in bootstrap and "private void BuildRelayStation()" in bootstrap,
    "relay entrance trigger starts chapter nine": "ReachRelayStation()" in bootstrap and "RelayStationTrigger" in bootstrap,
    "relay power switch unlocks signal buffer": '"relay_power_switch"' in bootstrap and "relayPowerRestored && !relaySignalRecovered" in bootstrap,
    "signal buffer unlocks frequency log": '"relay_signal_buffer"' in bootstrap and "relaySignalRecovered && !relayCoordinatesFound" in bootstrap,
    "frequency log unlocks camp return": '"relay_frequency_log"' in bootstrap and "relayCoordinatesFound = true;" in bootstrap,
    "relay light activates after power restoration": "RelayPowerLight" in bootstrap
        and "GameBootstrap.Instance.RelayPowerRestored" in bootstrap,
    "chapter nine completion unlocks the final checkpoint": "relayMissionCompleted = true;" in bootstrap
        and '"ГЛАВА 10 • Вернитесь к северному КПП' in bootstrap,
    "relay chapter state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in ("RelayMissionStarted", "RelayPowerRestored", "RelaySignalRecovered", "RelayCoordinatesFound", "RelayMissionCompleted")
    ),
    "relay chapter state resets on new game": "relayMissionStarted = false;" in bootstrap
        and "relayPowerRestored = false;" in bootstrap and "relayMissionCompleted = false;" in bootstrap,
    "persistent infected IDs include the relay station": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(49f, 1f, -13f), 42);" in bootstrap,
    "final checkpoint is built with the world": "BuildFinalCheckpoint();" in bootstrap
        and "private void BuildFinalCheckpoint()" in bootstrap,
    "final checkpoint trigger starts chapter ten": "ReachFinalCheckpoint()" in bootstrap
        and "FinalCheckpointTrigger" in bootstrap,
    "final checkpoint contains generator, flare and gate objectives": all(
        key in bootstrap for key in (
            '"final_generator_fuse"',
            '"final_signal_flare"',
            '"final_gate_control"',
        )
    ),
    "chapter ten objectives are gated in sequence": all(
        phrase in bootstrap for phrase in (
            'if (missionKey == "final_generator_fuse") return !finalGeneratorRestored;',
            'if (missionKey == "final_signal_flare") return finalGeneratorRestored && !finalSignalFired;',
            'if (missionKey == "final_gate_control") return finalSignalFired && !finalGateOpened;',
        )
    ),
    "final gate completes the campaign": "campaignCompleted = true;" in bootstrap
        and '"КАМПАНИЯ ЗАВЕРШЕНА' in bootstrap,
    "final beacon and gate react to campaign state": "FinalGeneratorRestored => finalGeneratorRestored;" in bootstrap
        and "CampaignCompleted => campaignCompleted;" in bootstrap,
    "chapter ten state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in (
            "FinalCheckpointReached",
            "FinalGeneratorRestored",
            "FinalSignalFired",
            "FinalGateOpened",
            "CampaignCompleted",
        )
    ),
    "chapter ten state resets on new game": "finalCheckpointReached = false;" in bootstrap
        and "finalGeneratorRestored = false;" in bootstrap
        and "campaignCompleted = false;" in bootstrap,
    "persistent infected IDs include northern checkpoint": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(0f, 1f, 101f), 45);" in bootstrap,
    "relay station infected avoid all searchable objective positions": all(
        spawn not in bootstrap
        for spawn in (
            "CreateInfected(new Vector3(44f, 1f, -15f),",
            "CreateInfected(new Vector3(54f, 1f, -11f),",
            "CreateInfected(new Vector3(52f, 1f, -6f),",
        )
    ),
}
failed_requirements = [name for name, passed in mission_requirements.items() if not passed]
if failed_requirements:
    print("\nMISSION PROGRESSION CHECK FAILED:")
    for name in failed_requirements:
        print(f"  - {name}")
    sys.exit(1)

print(f"Mission progression validation passed: {len(mission_requirements)} checks.")

# A transient invalid transform or stat value must not destroy the last valid save.
save_write_checks = {
    "save writes reject non-finite player coordinates": all(
        part in bootstrap for part in (
            "!IsFiniteSaveValue(p.x)", "!IsFiniteSaveValue(p.y)", "!IsFiniteSaveValue(p.z)",
            "!IsFiniteSaveValue(yaw)",
        )
    ),
    "save writes reject player coordinates outside the generated world": all(
        part in bootstrap for part in ("Mathf.Abs(p.x) > 180f", "p.y < -2f || p.y > 20f", "Mathf.Abs(p.z) > 180f")
    ),
    "save writes reject invalid survival stats before touching PlayerPrefs": all(
        part in bootstrap for part in (
            "!IsFiniteSaveValue(PlayerStats.Health)", "!IsFiniteSaveValue(PlayerStats.Hunger)",
            "!IsFiniteSaveValue(PlayerStats.Thirst)", "!IsFiniteSaveValue(PlayerStats.Stamina)",
        )
    ),
    "invalid runtime save returns before changing the saved checkpoint": (
        'Skipped an invalid runtime save; the previous checkpoint was preserved.' in bootstrap
        and bootstrap.index("Skipped an invalid runtime save") < bootstrap.index('PlayerPrefs.SetFloat("LastDays.SaveX", p.x);')
    ),
    "validated yaw is the value persisted to the save": 'PlayerPrefs.SetFloat("LastDays.SaveYaw", yaw);' in bootstrap,
}
failed_save_write_checks = [name for name, passed in save_write_checks.items() if not passed]
if failed_save_write_checks:
    print("\\nSAVE WRITE SAFETY VALIDATION FAILED:")
    for name in failed_save_write_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Save write safety validation passed: {len(save_write_checks)} checks.")

# Guard the Android startup hand-off and melee collision rules against regressions.
hud_path = SOURCE_ROOT / "MobileHUD.cs"
player_path = SOURCE_ROOT / "PlayerController.cs"
hud = hud_path.read_text(encoding="utf-8")
player = player_path.read_text(encoding="utf-8")
startup_checks = {
    "new-game start is protected against repeated taps": "if (startInProgress) return;" in hud,
    "character appearance rebuild is awaited before starting gameplay":
        "while (bootstrap.AppearanceRebuildPending && waitFrames < 120)" in hud
        and hud.index("while (bootstrap.AppearanceRebuildPending && waitFrames < 120)")
        < hud.index("bootstrap.StartNewGame(freeRoam);"),
    "startup validates the world before entering gameplay":
        "if (GameBootstrap.Instance != bootstrap || !bootstrap.WorldReady)" in hud,
    "failed startup keeps the menu available":
        "characterEditorVisible = true;" in hud and "menuVisible = true;" in hud
        and "Time.timeScale = 0f;" in hud,
    "save restoration rejects unsupported or incomplete save versions":
        'PlayerPrefs.GetInt("LastDays.SaveVersion", 0) == 2' in bootstrap,
    "save restoration rejects non-finite player stats":
        "IsFiniteSaveValue(health)" in bootstrap and "IsFiniteSaveValue(hunger)" in bootstrap
        and "IsFiniteSaveValue(thirst)" in bootstrap and "IsFiniteSaveValue(stamina)" in bootstrap,
    "save restoration rejects invalid player coordinates":
        "Mathf.Abs(x) <= 180f" in bootstrap and "Mathf.Abs(z) <= 180f" in bootstrap
        and "y >= -2f && y <= 20f" in bootstrap,
    "invalid save is discarded before restoring the player":
        "if (!HasValidSavedPlayerState())" in bootstrap
        and bootstrap.index("if (!HasValidSavedPlayerState())") < bootstrap.index('Player.transform.position = new Vector3(', bootstrap.index("public bool LoadSavedGame()")),
    "melee target selection checks line of sight": "if (!HasMeleeLineOfSight(zombie)) continue;" in player,
    "melee line of sight ignores triggers and rejects intervening colliders":
        "QueryTriggerInteraction.Ignore" in player
        and "return hitTransform == zombie.transform || hitTransform.IsChildOf(zombie.transform);" in player,
}
failed_startup_checks = [name for name, passed in startup_checks.items() if not passed]
if failed_startup_checks:
    print("\\nSTARTUP / COMBAT REGRESSION CHECK FAILED:")
    for name in failed_startup_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Startup and combat regression validation passed: {len(startup_checks)} checks.")

# Guard persistent world state so pickups, searched containers and killed infected
# remain absent after loading, while a fresh run restores the world.
world_pickup_path = SOURCE_ROOT / "WorldPickup.cs"
searchable_path = SOURCE_ROOT / "SearchableContainer.cs"
zombie_path = SOURCE_ROOT / "ZombieAI.cs"
world_pickup = world_pickup_path.read_text(encoding="utf-8")
searchable = searchable_path.read_text(encoding="utf-8")
zombie = zombie_path.read_text(encoding="utf-8")
world_persistence_checks = {
    "collected supplies are persisted before they are destroyed":
        'PlayerPrefs.SetInt(pickup.persistenceKey, 1);' in world_pickup
        and world_pickup.index('PlayerPrefs.SetInt(pickup.persistenceKey, 1);')
        < world_pickup.index("Destroy(pickup.gameObject);"),
    "collected supplies are omitted when the world is rebuilt":
        '"LastDays.WorldPickup." + type' in bootstrap
        and "persistentWorldKeys.Add(persistenceKey);" in bootstrap
        and "if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;" in bootstrap,
    "searched containers are persisted before they are destroyed":
        'PlayerPrefs.SetInt(container.persistenceKey, 1);' in searchable
        and searchable.index('PlayerPrefs.SetInt(container.persistenceKey, 1);')
        < searchable.index("Destroy(container.gameObject);"),
    "searched containers are omitted when the world is rebuilt":
        '"LastDays.WorldSearch."' in bootstrap
        and "if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;" in bootstrap,
    "killed infected are recorded and skipped during world creation":
        'PlayerPrefs.SetInt("LastDays.KilledZombie." + infectedId, 1);' in bootstrap
        and 'PlayerPrefs.GetInt("LastDays.KilledZombie." + variant, 0) != 0) return;' in bootstrap,
    "new game clears pickup and container flags tracked during world creation":
        "foreach (string key in persistentWorldKeys) PlayerPrefs.DeleteKey(key);" in bootstrap
        and "persistentWorldKeys.Clear();" in bootstrap
        and "ClearPersistentWorldState();" in bootstrap,
    "new game clears every supported killed-infected flag":
        "for (int i = 0; i < 46; i++)" in bootstrap
        and 'PlayerPrefs.DeleteKey("LastDays.KilledZombie." + i);' in bootstrap,
    "world persistence is flushed to device storage":
        world_pickup.count("PlayerPrefs.Save();") >= 1
        and searchable.count("PlayerPrefs.Save();") >= 1
        and "PlayerPrefs.Save();" in bootstrap,
}
failed_world_checks = [name for name, passed in world_persistence_checks.items() if not passed]
if failed_world_checks:
    print("\\nWORLD PERSISTENCE REGRESSION CHECK FAILED:")
    for name in failed_world_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"World persistence validation passed: {len(world_persistence_checks)} checks.")


# Infected steering should probe obstacles for both pursuit and wandering.
zombie_path = SOURCE_ROOT / "ZombieAI.cs"
zombie = zombie_path.read_text(encoding="utf-8")
infected_settings_checks = {
    "infected settings are sanitized during Awake":
        "SanitizeInfectedSettings();" in zombie[zombie.index("private void Awake"):zombie.index("private void SanitizeInfectedSettings")],
    "infected health has finite bounded defaults":
        "health = SafeFiniteClamp(health, 1f, 500f, 70f);" in zombie,
    "infected movement speed has finite bounded defaults":
        "moveSpeed = SafeFiniteClamp(moveSpeed, 0.1f, 5f, 1.35f);" in zombie,
    "infected detection range has finite bounded defaults":
        "detectionRange = SafeFiniteClamp(detectionRange, 1f, 60f, 19f);" in zombie,
    "infected settings reject NaN and infinity":
        "float.IsNaN(value) || float.IsInfinity(value)" in zombie
        and "return Mathf.Clamp(value, min, max);" in zombie,
}
failed_infected_settings = [name for name, passed in infected_settings_checks.items() if not passed]
if failed_infected_settings:
    print("\\nINFECTED SETTINGS VALIDATION FAILED:")
    for name in failed_infected_settings:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected settings validation passed: {len(infected_settings_checks)} checks.")

steering_method = zombie[zombie.index("private Vector3 GetSteeredDirection"):zombie.index("private Vector3 ApplyCrowdSeparation")]
zombie_update = zombie[zombie.index("private void Update()"):zombie.index("private bool HasLineOfSight")]
obstacle_steering_checks = {
    "infected pursuit uses cached obstacle-aware steering":
        "Vector3 direction = GetSteeredDirection(desiredDirection);" in zombie_update,
    "infected wandering uses cached obstacle-aware steering":
        "direction = GetSteeredDirection(direction);" in zombie,
    "steering physics refresh is throttled to a mobile-friendly interval":
        "Random.Range(0.10f, 0.16f)" in steering_method
        and "Time.time >= nextSteeringUpdateAt" in steering_method,
    "crowd separation and obstacle probes run only on a steering refresh":
        "ApplyCrowdSeparation(desiredDirection.normalized)" in steering_method
        and "AvoidObstacles(" in steering_method
        and "ApplyCrowdSeparation(" not in zombie_update,
    "cached steering returns a normalized direction":
        "cachedSteeringDirection.Normalize();" in steering_method
        and "return cachedSteeringDirection;" in steering_method,
    "obstacle probes use non-allocating physics query semantics":
        "Physics.SphereCastNonAlloc(origin, radius, direction, obstacleHits" in zombie
        and "TryGetObstacleHit(origin, desiredDirection" in zombie
        and "QueryTriggerInteraction.Ignore" in zombie
        and "obstacleTransform.IsChildOf(transform)" in zombie,
    "infected choose an alternate side when one side is blocked":
        "if (!leftBlocked && rightBlocked) return left;" in zombie
        and "if (leftBlocked && !rightBlocked) return right;" in zombie,
    "infected detect stalled pursuit":
        "progress.sqrMagnitude < 0.025f && chasing && distance > 1.8f" in zombie,
    "infected vision checks are staggered after spawn":
        "nextVisionCheckAt = Time.time + Random.Range(0f, 0.26f);" in zombie,
    "infected progress checks are staggered after spawn":
        "nextProgressCheckAt = Time.time + Random.Range(0.35f, 0.8f);" in zombie,
    "infected steering refreshes are staggered after spawn":
        "nextSteeringUpdateAt = Time.time + Random.Range(0f, 0.16f);" in zombie
        and "cachedSteeringDirection = transform.forward;" in zombie,
    "stalled infected briefly use lateral recovery steering":
        "stuckUntil = Time.time + 0.65f;" in zombie
        and "Quaternion.Euler(0f, turn, 0f) * desiredDirection" in zombie,
}
failed_obstacle_checks = [name for name, passed in obstacle_steering_checks.items() if not passed]
if failed_obstacle_checks:
    print("\\nINFECTED STEERING REGRESSION CHECK FAILED:")
    for name in failed_obstacle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected steering validation passed: {len(obstacle_steering_checks)} checks.")

# Damage must provoke an infected to investigate the survivor's last known position.
provocation_checks = {
    "infected pursuit includes the provoked state":
        "Time.time < provokedUntil" in zombie,
    "melee damage records the survivor position":
        "lastHeardNoisePosition = GameBootstrap.Instance.Player.transform.position;" in zombie,
    "melee damage starts a provocation window":
        "provokedUntil = Time.time + 8f;" in zombie,
    "damage provocation refreshes the last-known-position timestamp":
        "lastNoiseHeardAt = Time.time;" in zombie,
}
failed_provocation_checks = [name for name, passed in provocation_checks.items() if not passed]
if failed_provocation_checks:
    print("\\nINFECTED PROVOCATION VALIDATION FAILED:")
    for name in failed_provocation_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected provocation validation passed: {len(provocation_checks)} checks.")


# Sound stimuli must reject corrupt values and remain bounded for mobile AI.
noise_checks = {
    "sound stimuli reject non-finite position and radius values":
        "IsFiniteNoiseValue(position.x)" in bootstrap
        and "IsFiniteNoiseValue(position.y)" in bootstrap
        and "IsFiniteNoiseValue(position.z)" in bootstrap
        and "IsFiniteNoiseValue(radius)" in bootstrap,
    "sound stimuli reject non-finite durations":
        "IsFiniteNoiseValue(duration)" in bootstrap,
    "sound stimuli have bounded radius and lifetime":
        "Mathf.Min(radius, 200f)" in bootstrap
        and "Mathf.Min(duration, 30f)" in bootstrap,
    "sound stimuli are ignored after game over or for non-positive values":
        "if (IsGameOver ||" in bootstrap and "radius <= 0f || duration <= 0f) return;" in bootstrap,
}
failed_noise_checks = [name for name, passed in noise_checks.items() if not passed]
if failed_noise_checks:
    print("\\nSOUND STIMULUS VALIDATION FAILED:")
    for name in failed_noise_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Sound stimulus validation passed: {len(noise_checks)} checks.")

# Walking should create faint local footsteps while sneaking remains quiet.
movement_noise_path = SOURCE_ROOT / "PlayerController.cs"
movement_noise = movement_noise_path.read_text(encoding="utf-8")
footstep_checks = {
    "ordinary movement emits periodic quiet footsteps":
        "nextWalkNoiseAt = Time.time + 1.15f;" in movement_noise
        and "EmitNoise(transform.position, 5.5f, 0.45f)" in movement_noise,
    "sneaking suppresses ordinary footsteps":
        "else if (!IsSneaking && !wantsSprint && input.sqrMagnitude > 0.05f" in movement_noise,
    "sprinting retains its louder separate sound":
        "EmitNoise(transform.position, 15f, 2.8f)" in movement_noise,
}
failed_footstep_checks = [name for name, passed in footstep_checks.items() if not passed]
if failed_footstep_checks:
    print("\\nFOOTSTEP STEALTH VALIDATION FAILED:")
    for name in failed_footstep_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Footstep stealth validation passed: {len(footstep_checks)} checks.")



# Guard survivor inventory and statistics restoration against corrupt values.
stats_path = SOURCE_ROOT / "SurvivalStats.cs"
stats = stats_path.read_text(encoding="utf-8")
survivor_save_checks = {
    "survivor inventory is included in save data":
        all(f'PlayerPrefs.SetInt("LastDays.Save{key}"' in bootstrap
            for key in ("Food", "Water", "Medkits", "Ammo")),
    "survivor inventory is restored from save data":
        all(f'PlayerPrefs.GetInt("LastDays.Save{key}", 0)' in bootstrap
            for key in ("Food", "Water", "Medkits", "Ammo")),
    "restored inventory quantities are bounded":
        all(f'{field} = Mathf.Clamp({source}, 0, 99);' in stats
            for field, source in (("FoodItems", "food"), ("WaterBottles", "water"),
                                  ("Medkits", "medkits"), ("AmmoBoxes", "ammo"))),
    "restored survival meters reject non-finite values and remain bounded":
        "float.IsNaN(value) || float.IsInfinity(value)" in stats
        and "return Mathf.Clamp(value, 0f, 100f);" in stats
        and all(f'{name} = ClampFinite({name.lower()}, 100f);' in stats
            for name in ("Health", "Hunger", "Thirst", "Stamina")),
    "consuming food saves the updated inventory and hunger":
        "FoodItems--;" in stats and "GameBootstrap.Instance?.SaveGame();" in stats
        and "Hunger = Mathf.Min(100f, Hunger + 42f);" in stats,
    "consuming water saves the updated inventory and thirst":
        "WaterBottles--;" in stats and "Thirst = Mathf.Min(100f, Thirst + 48f);" in stats,
    "using a medkit saves the updated inventory and health":
        "Medkits--;" in stats and "Health = Mathf.Min(100f, Health + 48f);" in stats,
    "restored kill statistic is bounded":
        'kills = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveKills", 0), 0, 999999);' in bootstrap,
    "new game resets all survivor inventory":
        all(f'{name} = 0;' in stats[stats.index("public void ResetForNewGame()"):stats.index("public void Restore(")]
            for name in ("FoodItems", "WaterBottles", "Medkits", "AmmoBoxes")),
}
failed_survivor_checks = [name for name, passed in survivor_save_checks.items() if not passed]
if failed_survivor_checks:
    print("\\nSURVIVOR SAVE REGRESSION CHECK FAILED:")
    for name in failed_survivor_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survivor save validation passed: {len(survivor_save_checks)} checks.")

# The save version marker must be committed only after every payload field.
save_method_start = bootstrap.index("public void SaveGame()")
save_method_end = bootstrap.index("private static bool IsFiniteSaveValue", save_method_start)
save_method = bootstrap[save_method_start:save_method_end]
save_version_checks = {
    "save version marker is written after the last payload field":
        save_method.rfind('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);')
        > save_method.rfind('PlayerPrefs.SetString("LastDays.SaveObjective", CurrentObjective ?? "");'),
    "save version marker is written before the final disk flush":
        save_method.rfind('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);')
        < save_method.rfind("PlayerPrefs.Save();"),
    "mission rewards are accepted only while their objective is available":
        "if (!CanSearchCampObjective(missionKey)) return;" in bootstrap[
            bootstrap.index("public void CompleteCampObjective"):bootstrap.index("public void OnZombieKilled")
        ],
    "one-time pharmacy reward is guarded by its persistent mission flag":
        "return campReturned && !pharmacyReturned && !pharmacySupplyFound;" in bootstrap
        and "pharmacySupplyFound = true;" in bootstrap,
    "final campaign completion cannot be triggered before the gate objective":
        "if (missionKey == \"final_gate_control\") return finalSignalFired && !finalGateOpened;" in bootstrap
        and "finalGateOpened = true;" in bootstrap
        and "campaignCompleted = true;" in bootstrap,
}
failed_save_version_checks = [name for name, passed in save_version_checks.items() if not passed]
if failed_save_version_checks:
    print("\\nSAVE / MISSION REWARD REGRESSION CHECK FAILED:")
    for name in failed_save_version_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Save ordering and mission reward validation passed: {len(save_version_checks)} checks.")








# Keep the visual pass grounded in runtime-built scene objects, not reference-only artwork.
world_visual_checks = {
    "main town generation invokes the atmosphere pass":
        "BuildTownAtmosphere();" in bootstrap and "private void BuildTownAtmosphere()" in bootstrap,
    "town streets receive overhead utility cables":
        "CreateUtilityCable(new Vector3(-8.1f, 5.28f, -7.8f)" in bootstrap
        and "private void CreateUtilityCable(" in bootstrap,
    "street decoration cannot block player movement":
        "if (itemCollider != null) itemCollider.enabled = false;" in bootstrap,
    "abandoned houses include boarded windows":
        "Boarded window upper plank" in bootstrap and "Boarded window diagonal plank" in bootstrap,
    "pharmacy and hospital have readable Russian signs":
        '"АПТЕКА"' in bootstrap and '"БОЛЬНИЦА"' in bootstrap,
    "industrial depot and bus station have readable signs":
        '"ТОПЛИВНЫЙ СКЛАД"' in bootstrap and '"АВТО\\nСТАНЦИЯ"' in bootstrap,
    "relay station and final checkpoint have landmark signs":
        '"РАДИОУЗЕЛ"' in bootstrap and '"СЕВЕРНЫЙ КПП • ЭВАКУАЦИЯ"' in bootstrap,
}
failed_world_visual_checks = [name for name, passed in world_visual_checks.items() if not passed]
if failed_world_visual_checks:
    print("\\nWORLD VISUAL REGRESSION CHECK FAILED:")
    for name in failed_world_visual_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"World visual validation passed: {len(world_visual_checks)} checks.")

# Keep the reference-inspired camera as the default while preserving the third-person option.
player_controller_path = SOURCE_ROOT / "PlayerController.cs"
player_controller = player_controller_path.read_text(encoding="utf-8")
isometric_camera_checks = {
    "isometric camera is enabled by default":
        "[SerializeField] private bool startInIsometricView = true;" in player_controller
        and "IsIsometric = startInIsometricView;" in player_controller,
    "angled camera uses an overhead three-quarter pitch":
        "private float isometricPitch = 52f;" in player_controller
        and "private float isometricYaw = 45f;" in player_controller,
    "camera remains orthographic in isometric mode":
        "playerCamera.orthographic = IsIsometric;" in player_controller
        and "playerCamera.orthographicSize = isometricZoom;" in player_controller,
    "third-person camera remains available as a toggle":
        "IsIsometric = !IsIsometric;" in player_controller
        and "playerCamera.fieldOfView = 65f;" in player_controller,
    "isometric movement follows the visible screen axes":
        "direction = screenRight * input.x + screenForward * input.y;" in player_controller,
    "roofs hide only near the survivor in isometric view":
        "player.IsIsometric" in bootstrap and "delta.sqrMagnitude <= hideRadius * hideRadius" in bootstrap,
}
failed_isometric_camera_checks = [name for name, passed in isometric_camera_checks.items() if not passed]
if failed_isometric_camera_checks:
    print("\nISOMETRIC CAMERA REGRESSION CHECK FAILED:")
    for name in failed_isometric_camera_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Isometric camera validation passed: {len(isometric_camera_checks)} checks.")

# Keep recently added isometric interior dressing present and non-blocking.
interior_detail_checks = {
    "hospital treatment bays have paired privacy curtains":
        "CreatePrivacyCurtain(\"Hospital bed bay \" + i + \" north curtain\"" in bootstrap
        and "CreatePrivacyCurtain(\"Hospital bed bay \" + i + \" south curtain\"" in bootstrap,
    "privacy curtain builder creates folded fabric and a rail":
        "private void CreatePrivacyCurtain(" in bootstrap
        and "fabric fold " in bootstrap and "ceiling rail" in bootstrap and "lower hem" in bootstrap,
    "hospital beds have IV stands and fluid bags":
        "Hospital IV stand pole " in bootstrap and "Hospital IV fluid bag " in bootstrap,
    "pharmacy shelves contain individual medicine cartons and bottles":
        "Pharmacy west shelf carton " in bootstrap
        and "Pharmacy east shelf carton " in bootstrap
        and "Pharmacy rear medicine bottle " in bootstrap,
    "pharmacy checkout contains supply boxes":
        "Pharmacy checkout supply box " in bootstrap,
    "starter house has layered rug and wall picture":
        "Starter house woven floor rug" in bootstrap
        and "Starter house rug border" in bootstrap
        and "Starter house framed wall picture" in bootstrap,
    "starter house has floor lamp and potted plant":
        "Starter house floor lamp stem" in bootstrap
        and "Starter house potted plant" in bootstrap,
    "new curtain and room decorations use non-blocking helper":
        "if (itemCollider != null) itemCollider.enabled = false;" in bootstrap
        and "CreateDecoration(PrimitiveType.Cube, label + \" fabric fold \" + i" in bootstrap,
}
failed_interior_detail_checks = [name for name, passed in interior_detail_checks.items() if not passed]
if failed_interior_detail_checks:
    print("\nINTERIOR DETAIL REGRESSION CHECK FAILED:")
    for name in failed_interior_detail_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Interior detail validation passed: {len(interior_detail_checks)} checks.")

# In isometric mode, nearby interior walls must yield the view into rooms and return afterward.
def method_segment(source, start_marker, end_marker):
    start = source.index(start_marker)
    end = source.index(end_marker, start + len(start_marker))
    return source[start:end]

wall_reveal_checks = {
    "starter house interior walls reveal the room":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildStarterHouseInterior", "private void BuildLootHouseInterior"),
    "loot house partitions reveal the rooms":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildLootHouseInterior", "private void BuildStreetDetails"),
    "pharmacy interior walls reveal the shop":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildPharmacy", "private void BuildHospital"),
    "hospital walls and corridor dividers reveal treatment rooms":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildHospital", "private void BuildUndergroundTunnel"),
    "school camp walls reveal the survivor shelter":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildSchoolCamp", "private GameObject CreatePrimitive"),
    "wall occluder uses the established proximity visibility component":
        "private GameObject CreateIsometricOccluder(" in bootstrap
        and "visibility.Initialize(hideRadius);" in bootstrap,
    "walls only hide in isometric view and restore when the player leaves":
        "player.IsIsometric" in bootstrap and "bool shouldBeVisible = !shouldHide;" in bootstrap and "roofRenderer.enabled = shouldBeVisible;" in bootstrap,
}
failed_wall_reveal_checks = [name for name, passed in wall_reveal_checks.items() if not passed]
if failed_wall_reveal_checks:
    print("\nISOMETRIC WALL REVEAL REGRESSION CHECK FAILED:")
    for name in failed_wall_reveal_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Isometric wall reveal validation passed: {len(wall_reveal_checks)} checks.")

# Character readability and mobile visibility polling are guarded against regressions.
survivor_visual = method_segment(bootstrap, "private void BuildSurvivorVisual", "public void ApplyCharacterAppearance")
infected_visual = method_segment(bootstrap, "private void BuildInfectedVisual", "private GameObject CreateCharacterPart")
visibility_component = bootstrap[bootstrap.index("public sealed class IsometricRoofVisibility"): ]
character_readability_checks = {
    "survivor has readable face details":
        "Survivor eye" in survivor_visual and "Survivor pupil" in survivor_visual and "Survivor mouth" in survivor_visual,
    "survivor outfit has chest pockets and centre seam":
        "Survivor jacket chest pocket left" in survivor_visual
        and "Survivor jacket chest pocket right" in survivor_visual
        and "Survivor jacket centre seam" in survivor_visual,
    "survivor backpack straps and utility belt are present":
        "Survivor backpack shoulder strap left" in survivor_visual
        and "Survivor backpack shoulder strap right" in survivor_visual
        and "Survivor utility belt" in survivor_visual,
    "infected have distinct facial and torn clothing details":
        "Infected dark eye" in infected_visual
        and "Infected facial wound" in infected_visual
        and "Infected torn shirt patch" in infected_visual,
    "visibility checks use a bounded refresh interval":
        "VisibilityRefreshInterval = 0.10f" in visibility_component
        and "Time.time < nextVisibilityCheckAt" in visibility_component,
    "visibility refresh is rescheduled instead of running every frame":
        "nextVisibilityCheckAt = Time.time + VisibilityRefreshInterval;" in visibility_component,
    "hidden walls and roofs restore renderer visibility outside the hide radius":
        "bool shouldBeVisible = !shouldHide;" in visibility_component
        and "if (roofRenderer.enabled != shouldBeVisible)" in visibility_component,
}
failed_character_readability_checks = [name for name, passed in character_readability_checks.items() if not passed]
if failed_character_readability_checks:
    print("\nCHARACTER / VISIBILITY REGRESSION CHECK FAILED:")
    for name in failed_character_readability_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Character and visibility validation passed: {len(character_readability_checks)} checks.")

# The survivor school camp needs a readable, accessible interior in the isometric camera.
school_camp = method_segment(bootstrap, "private void BuildSchoolCamp", "private void BuildCampCot")
camp_cot = method_segment(bootstrap, "private void BuildCampCot", "private void BuildSurvivorTent")
survivor_tent = method_segment(bootstrap, "private void BuildSurvivorTent", "private GameObject CreateIsometricOccluder")
school_camp_checks = {
    "school roof is an isometric occluder":
        'CreateIsometricOccluder(PrimitiveType.Cube, "School roof"' in school_camp,
    "six camp cots are generated in two rows of three":
        "for (int row = 0; row < 3; row++)" in school_camp
        and 'BuildCampCot(new Vector3(-5.25f' in school_camp
        and 'BuildCampCot(new Vector3(5.25f' in school_camp,
    "camp cots contain frame, mattress, blanket and pillow":
        all(part in camp_cot for part in ('" frame"', '" mattress"', '" blanket"', '" pillow"')),
    "camp cot supports remain decorative and non-blocking":
        'CreateDecoration(PrimitiveType.Cylinder, label + " leg"' in camp_cot,
    "school shelter includes lockers, a briefing table and ration crates":
        all(part in school_camp for part in ("School shelter supply locker west",
            "School shelter supply locker east", "School shelter briefing table", "School ration crate ")),
    "school shelter includes a readable evacuation notice":
        "School shelter evacuation notice board" in school_camp
        and '"ПУНКТ СБОРА\\nЭВАКУАЦИЯ"' in school_camp,
    "school shelter warm light is mobile-friendly":
        "School shelter warm ceiling lamp" in school_camp
        and "shelterLamp.shadows = LightShadows.None;" in school_camp,
    "exterior survivor tents use angled canvas and open entrances":
        all(part in survivor_tent for part in ("left sloping canvas", "right sloping canvas",
            "front left entrance flap", "front right entrance flap", "ground mat")),
    "both survivor tents use the detailed tent builder":
        school_camp.count("BuildSurvivorTent(new Vector3(") == 2,
}
failed_school_camp_checks = [name for name, passed in school_camp_checks.items() if not passed]
if failed_school_camp_checks:
    print("\nSCHOOL CAMP VISUAL REGRESSION CHECK FAILED:")
    for name in failed_school_camp_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"School camp visual validation passed: {len(school_camp_checks)} checks.")

# Guard the graphics settings panel against overlapping controls and corrupt PlayerPrefs.
mobile_hud_path = SOURCE_ROOT / "MobileHUD.cs"
mobile_hud = mobile_hud_path.read_text(encoding="utf-8")
settings_and_camp_checks = {
    "camera sensitivity is sanitized on load":
        "!float.IsNaN(savedLookSensitivity) && !float.IsInfinity(savedLookSensitivity)" in mobile_hud
        and "Mathf.Clamp(savedLookSensitivity, 0.04f, 0.30f)" in mobile_hud,
    "audio volume is sanitized on load":
        "!float.IsNaN(savedVolume) && !float.IsInfinity(savedVolume)" in mobile_hud
        and "Mathf.Clamp01(savedVolume)" in mobile_hud,
    "saved frame rate is restricted to supported presets":
        "graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60" in mobile_hud
        and "graphicsFps = 45;" in mobile_hud,
    "render scale index is bounded before indexing":
        "renderScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt(\"LastDays.RenderScale\", 0), 0, 2);" in mobile_hud
        and "renderScaleIndex = Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1);" in mobile_hud,
    "sensitivity and volume controls have separate vertical positions":
        "panel.y + height * 0.675f" in mobile_hud
        and "panel.y + height * 0.725f" in mobile_hud
        and "panel.y + height * 0.775f" in mobile_hud
        and "panel.y + height * 0.825f" in mobile_hud,
    "camp survivors use detailed character rigs rather than placeholder capsules":
        "BuildCampSurvivorVisual(survivor.transform" in school_camp
        and "private void BuildCampSurvivorVisual(" in bootstrap,
    "camp survivor models include face, outfit and backpack details":
        all(part in bootstrap for part in ("Camp survivor head", "Camp survivor eye",
            "Camp survivor jacket trim", "Camp survivor backpack", "Camp survivor boot")),
    "campfire contains logs, stones and layered flame geometry":
        all(part in school_camp for part in ("Campfire timber log A", "Campfire timber log B",
            "Campfire stone ", "Campfire outer flame", "Campfire middle flame", "Campfire bright core")),
    "campfire point light does not cast real-time shadows":
        "Campfire warm light" in school_camp and "firePointLight.shadows = LightShadows.None;" in school_camp,
}
failed_settings_and_camp_checks = [name for name, passed in settings_and_camp_checks.items() if not passed]
if failed_settings_and_camp_checks:
    print("\nSETTINGS / CAMP REGRESSION CHECK FAILED:")
    for name in failed_settings_and_camp_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Settings and camp validation passed: {len(settings_and_camp_checks)} checks.")

# Guard the public stat-restoration boundary against NaN/Infinity and out-of-range values.
survival_stats_path = SOURCE_ROOT / "SurvivalStats.cs"
survival_stats = survival_stats_path.read_text(encoding="utf-8")
restore_safety_checks = {
    "restored stats reject NaN and infinity": 
        "float.IsNaN(value) || float.IsInfinity(value)" in survival_stats,
    "finite restored stats are clamped to the supported range":
        "return Mathf.Clamp(value, 0f, 100f);" in survival_stats,
    "health, hunger, thirst and stamina use safe fallback values":
        all(part in survival_stats for part in (
            "Health = ClampFinite(health, 100f);",
            "Hunger = ClampFinite(hunger, 100f);",
            "Thirst = ClampFinite(thirst, 100f);",
            "Stamina = ClampFinite(stamina, 100f);",
        )),
    "restored inventory remains bounded":
        all(part in survival_stats for part in (
            "FoodItems = Mathf.Clamp(food, 0, 99);",
            "WaterBottles = Mathf.Clamp(water, 0, 99);",
            "Medkits = Mathf.Clamp(medkits, 0, 99);",
            "AmmoBoxes = Mathf.Clamp(ammo, 0, 99);",
        )),
    "stamina recovery delay resets after restoration":
        "staminaRecoveryAt = Time.time;" in survival_stats,
}
failed_restore_safety_checks = [name for name, passed in restore_safety_checks.items() if not passed]
if failed_restore_safety_checks:
    print("\\nSURVIVAL STAT RESTORE REGRESSION CHECK FAILED:")
    for name in failed_restore_safety_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survival stat restore validation passed: {len(restore_safety_checks)} checks.")

# Detect duplicate method signatures inside each declared type. The C# compiler
# reports these as CS0111; checking the syntax tree here prevents a repeat of
# the duplicate DrawMenuBackground regression that previously stopped Android builds.
TYPE_DECLARATIONS = {
    "class_declaration",
    "struct_declaration",
    "interface_declaration",
    "record_declaration",
    "record_struct_declaration",
}
BYREF_PARAMETER_MODIFIERS = {"ref_keyword", "out_keyword", "in_keyword"}


def named_descendants_without_nested_types(node):
    """Yield descendants while keeping each nested type in its own scope."""
    for child in node.named_children:
        if child.type in TYPE_DECLARATIONS:
            continue
        yield child
        yield from named_descendants_without_nested_types(child)


def method_signature(method, source):
    name_node = method.child_by_field_name("name")
    parameters_node = method.child_by_field_name("parameters")
    if name_node is None or parameters_node is None:
        return None

    method_name = source[name_node.start_byte:name_node.end_byte].decode("utf-8")
    type_parameters = method.child_by_field_name("type_parameters")
    generic_arity = 0
    if type_parameters is not None:
        generic_arity = sum(
            1 for child in type_parameters.named_children
            if child.type == "type_parameter"
        )

    explicit_interface = method.child_by_field_name("explicit_interface_specifier")
    interface_name = (
        source[explicit_interface.start_byte:explicit_interface.end_byte].decode("utf-8")
        if explicit_interface is not None else ""
    )

    parameter_types = []
    for parameter in parameters_node.named_children:
        if parameter.type != "parameter":
            continue
        type_node = parameter.child_by_field_name("type")
        if type_node is None:
            continue
        parameter_type = source[type_node.start_byte:type_node.end_byte].decode("utf-8")
        byref = any(child.type in BYREF_PARAMETER_MODIFIERS for child in parameter.children)
        parameter_types.append(("byref" if byref else "value", "".join(parameter_type.split())))

    return interface_name, method_name, generic_arity, tuple(parameter_types)


duplicate_method_errors = []
for source_path in files:
    source = source_path.read_bytes()
    tree = parser.parse(source)
    for node in [n for n in walk_nodes(tree.root_node) if n.type in TYPE_DECLARATIONS]:
        type_name_node = node.child_by_field_name("name")
        type_name = (
            source[type_name_node.start_byte:type_name_node.end_byte].decode("utf-8")
            if type_name_node is not None else "<unnamed type>"
        )
        signatures = {}
        for candidate in named_descendants_without_nested_types(node):
            if candidate.type != "method_declaration":
                continue
            signature = method_signature(candidate, source)
            if signature is None:
                continue
            signatures.setdefault(signature, []).append(candidate)

        for signature, declarations in signatures.items():
            if len(declarations) <= 1:
                continue
            # A partial method may have one defining declaration and one
            # implementing declaration with the same signature.
            partial_flags = [
                b"partial" in source[item.start_byte:item.child_by_field_name("name").start_byte]
                for item in declarations
            ]
            if len(declarations) == 2 and all(partial_flags):
                continue
            line_numbers = [item.start_point.row + 1 for item in declarations]
            duplicate_method_errors.append(
                (source_path.relative_to(ROOT), type_name, signature[1], line_numbers)
            )

if duplicate_method_errors:
    print("\\nDUPLICATE METHOD SIGNATURES (CS0111 RISK):")
    for path, type_name, method_name, line_numbers in duplicate_method_errors:
        print(
            f"  - {path}: {type_name}.{method_name} "
            f"declared on lines {', '.join(map(str, line_numbers))}"
        )
    sys.exit(1)

print("Duplicate method signature validation passed.")

# A resume-frame spike must not teleport the survivor through collision geometry.
resume_movement_checks = {
    "player physics delta is capped after Android resume":
        "float movementDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in player,
    "player turning uses the capped movement delta":
        "turnSpeed * movementDelta" in player,
    "player gravity integration uses the capped movement delta":
        "verticalVelocity += Physics.gravity.y * movementDelta;" in player,
    "character controller movement uses the capped movement delta":
        "controller.Move(velocity * movementDelta);" in player,
    "raw frame delta is not used for player translation":
        "controller.Move(velocity * Time.deltaTime)" not in player,
}
failed_resume_checks = [name for name, passed in resume_movement_checks.items() if not passed]
if failed_resume_checks:
    print("\\nANDROID RESUME MOVEMENT VALIDATION FAILED:")
    for name in failed_resume_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android resume movement validation passed: {len(resume_movement_checks)} checks.")

# Main menu background keeps the original scene visible and adds low-cost cinematic grading.
menu_background_checks = {
    "menu background retains its sunset haze layer": "0.82f, 0.34f, 0.16f, 0.075f" in mobile_hud,
    "menu background uses layered dusk gradient": "const int duskBands = 12;" in mobile_hud,
    "menu background darkens the lower frame": "Screen.height - (i + 1) * bandHeight" in mobile_hud,
    "menu background has left and right edge falloff": "Screen.width * 0.88f" in mobile_hud,
    "menu background restores GUI color after grading": "GUI.color = Color.white;" in mobile_hud[mobile_hud.index("private void DrawMenuBackground"):mobile_hud.index("private void DrawGameplayOverlay")],
}
failed_menu_background_checks = [name for name, passed in menu_background_checks.items() if not passed]
if failed_menu_background_checks:
    print("\\nMENU BACKGROUND VALIDATION FAILED:")
    for name in failed_menu_background_checks:
        print(f"  - {name}")
    sys.exit(1)

print(f"Menu background validation passed: {len(menu_background_checks)} checks.")

# Keep the central street readable and weathered without adding blocking colliders.
street_detail_checks = {
    "pedestrian crossing has seven worn non-blocking stripes":
        'for (int stripe = 0; stripe < 7; stripe++)' in bootstrap
        and '"Worn pedestrian crossing stripe " + stripe' in bootstrap
        and "CreateDecoration(PrimitiveType.Cube" in bootstrap,
    "road has four shallow potholes and branching cracks":
        'for (int i = 0; i < 4; i++)' in bootstrap
        and '"Road pothole " + i' in bootstrap
        and '"Road crack branch A " + i' in bootstrap
        and '"Road crack branch B " + i' in bootstrap
        and "Quaternion.Euler(0f, 11f, 0f)" in bootstrap
        and "Quaternion.Euler(0f, -24f, 0f)" in bootstrap,
    "storm drain includes a frame and five slots":
        '"Storm drain recessed frame"' in bootstrap
        and 'for (int slot = 0; slot < 5; slot++)' in bootstrap
        and '"Storm drain slot " + slot' in bootstrap,
    "roadside puddles are low-profile decorative objects":
        'for (int i = 0; i < 3; i++)' in bootstrap
        and '"Roadside rain puddle " + i' in bootstrap,
}
failed_street_detail_checks = [name for name, passed in street_detail_checks.items() if not passed]
if failed_street_detail_checks:
    print("\\nSTREET DETAIL REGRESSION CHECK FAILED:")
    for name in failed_street_detail_checks:
        print(f"  - {name}")
    sys.exit(1)

print(f"Street detail validation passed: {len(street_detail_checks)} checks.")

# Tree trunks remain solid obstacles, but foliage must not block survivors or infected.
tree_collision_checks = {
    "tree trunks retain physical collision": 'CreatePrimitive(PrimitiveType.Cylinder, "Tree trunk"' in bootstrap,
    "tree canopies are decorative and non-blocking": 'CreateDecoration(PrimitiveType.Sphere, "Tree canopy"' in bootstrap,
    "tree canopy no longer uses a solid primitive collider": 'CreatePrimitive(PrimitiveType.Sphere, "Tree canopy"' not in bootstrap,
}
failed_tree_collision_checks = [name for name, passed in tree_collision_checks.items() if not passed]
if failed_tree_collision_checks:
    print("\\nTREE COLLISION VALIDATION FAILED:")
    for name in failed_tree_collision_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Tree collision validation passed: {len(tree_collision_checks)} checks.")




# Infected melee damage must recheck visibility immediately before striking.
infected_melee_checks = {
    "melee strike requires cached player visibility":
        "if (seesPlayer && playerDistance <= 1.45f && Time.time >= attackTimer" in zombie,
    "melee strike performs a fresh line-of-sight raycast":
        "game.PlayerStats != null && HasLineOfSight(target))" in zombie,
    "line-of-sight ray ignores trigger volumes":
        "Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))" in zombie[
            zombie.index("private bool HasLineOfSight"):zombie.index("private void CacheInfectedRig")
        ],
}
failed_infected_melee_checks = [
    name for name, passed in infected_melee_checks.items() if not passed
]
if failed_infected_melee_checks:
    print("\\nINFECTED MELEE LINE-OF-SIGHT VALIDATION FAILED:")
    for name in failed_infected_melee_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected melee line-of-sight validation passed: {len(infected_melee_checks)} checks.")


# Android look-pad input must recover if a touch pointer is lost without PointerUp.
look_pad_start = mobile_hud.index("public sealed class LookPad")
look_pad = mobile_hud[look_pad_start:]
look_pad_checks = {
    "look pad polls active Android touch pointers":
        "private void Update()" in look_pad and "Input.GetTouch(i)" in look_pad,
    "look pad ignores editor mouse pointer IDs":
        "if (activePointerId < 0) return;" in look_pad,
    "look pad resets after touch end or cancellation":
        "TouchPhase.Ended || touch.phase == TouchPhase.Canceled" in look_pad,
    "look pad resets if active touch disappears":
        look_pad.count("ResetPointer();") >= 5,
    "look pad clears stale look delta on reset":
        "MobileHUD.ResetLookInput();" in look_pad[look_pad.index("private void ResetPointer"):],
}
failed_look_pad_checks = [name for name, passed in look_pad_checks.items() if not passed]
if failed_look_pad_checks:
    print("\\nMOBILE LOOK PAD RECOVERY VALIDATION FAILED:")
    for name in failed_look_pad_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile look pad recovery validation passed: {len(look_pad_checks)} checks.")

# Android release configuration must stay reproducible and explicit.
android_build_path = EDITOR_ROOT / "AndroidBuild.cs"
android_build = android_build_path.read_text(encoding="utf-8")
android_build_checks = {
    "CI build uses the enabled Unity build scenes": "EditorBuildSettings.scenes" in android_build and "scene.enabled" in android_build,
    "CI build fails on missing scene assets": "Path.Combine(projectRoot, scene)" in android_build and "File.Exists(absoluteScenePath)" in android_build,
    "Android output is a standalone APK": '"LastDays-Android.apk"' in android_build and "buildAppBundle = false" in android_build,
    "Android scripting backend is IL2CPP": "ScriptingImplementation.IL2CPP" in android_build,
    "Android IL2CPP compiler uses release optimization": "Il2CppCompilerConfiguration.Release" in android_build,
    "managed stripping uses conservative low level": "ManagedStrippingLevel.Low" in android_build,
    "unused Unity engine code stripping is enabled": "PlayerSettings.stripEngineCode = true" in android_build,
    "Android package targets ARM64": "AndroidArchitecture.ARM64" in android_build,
    "Android target SDK is pinned to API 34": "targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34" in android_build,
    "Android package identifier is validated": "PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)" in android_build and "applicationId.IndexOf('.') <= 0" in android_build,
    "Android version code must be positive": "PlayerSettings.Android.bundleVersionCode < 1" in android_build,
    "stale APK is removed before building": "if (File.Exists(outputPath))" in android_build and "File.Delete(outputPath);" in android_build,
    "successful build rejects an empty APK": "apkInfo.Length <= 0" in android_build,
    "build paths are anchored to the Unity project": "Directory.GetParent(Application.dataPath).FullName" in android_build and "Path.Combine(projectRoot, \"Build\", \"Android\")" in android_build,
    "build aborts if Android target activation fails": "if (!switchedToAndroid || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)" in android_build,
    "Android minimum SDK remains API 26": "AndroidApiLevel26" in android_build,
    "build fails if Unity reports errors": "summary.result != BuildResult.Succeeded" in android_build,
}
failed_android_build_checks = [name for name, passed in android_build_checks.items() if not passed]
if failed_android_build_checks:
    print("\\nANDROID APK BUILD CONFIGURATION VALIDATION FAILED:")
    for name in failed_android_build_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android APK build configuration validation passed: {len(android_build_checks)} checks.")

# The manual Android workflow must be valid YAML structure, not escaped newline text.
workflow_path = ROOT / ".github" / "workflows" / "last-days-android-apk.yml"
workflow_text = workflow_path.read_text(encoding="utf-8")
android_workflow_checks = {
    "Android workflow has a manual dispatch trigger": "workflow_dispatch:" in workflow_text,
    "Unity license preflight is a separate valid step": "- name: Check Unity license secret\\n" not in workflow_text
        and "- name: Check Unity license secret\n        shell: bash\n        env:" in workflow_text,
    "Unity builder uses the pinned project editor version": "unityVersion: 2022.3.62f3" in workflow_text,
    "Android workflow calls the project's build entry point": "LastDays.Editor.AndroidBuild.PerformBuild" in workflow_text,
    "Android workflow verifies and uploads the generated APK": workflow_text.count("project-zomboid-3d/Build/Android/LastDays-Android.apk") >= 2
        and "actions/upload-artifact@v4" in workflow_text,
    "Android workflow checks APK archive integrity":
        "zipfile.ZipFile(apk)" in workflow_text and "archive.testzip()" in workflow_text,
    "Android workflow requires the APK manifest":
        '"AndroidManifest.xml" not in names' in workflow_text,
    "Android workflow requires ARM64 IL2CPP libraries":
        "lib/arm64-v8a/libil2cpp.so" in workflow_text
        and "lib/arm64-v8a/libunity.so" in workflow_text,
}
failed_android_workflow_checks = [name for name, passed in android_workflow_checks.items() if not passed]
if failed_android_workflow_checks:
    print("\\nANDROID WORKFLOW VALIDATION FAILED:")
    for name in failed_android_workflow_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android workflow validation passed: {len(android_workflow_checks)} checks.")


# All shared mobile controls must clear when Android pauses or loses focus.
mobile_lifecycle_checks = {
    "HUD clears held controls when Android pauses":
        "private void OnApplicationPause(bool paused)" in mobile_hud
        and "if (paused) ResetTouchInput();" in mobile_hud,
    "HUD clears held controls when Android loses focus":
        "private void OnApplicationFocus(bool hasFocus)" in mobile_hud
        and "if (!hasFocus) ResetTouchInput();" in mobile_hud,
    "shared reset clears movement sprint sneak and look":
        all(part in mobile_hud[mobile_hud.index("private static void ResetTouchInput"):mobile_hud.index("public void Build")]
            for part in ("MoveInput = Vector2.zero;", "SprintHeld = false;", "SneakHeld = false;", "lookDelta = Vector2.zero;")),
}
failed_mobile_lifecycle_checks = [
    name for name, passed in mobile_lifecycle_checks.items() if not passed
]
if failed_mobile_lifecycle_checks:
    print("\\nMOBILE LIFECYCLE INPUT VALIDATION FAILED:")
    for name in failed_mobile_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile lifecycle input validation passed: {len(mobile_lifecycle_checks)} checks.")
