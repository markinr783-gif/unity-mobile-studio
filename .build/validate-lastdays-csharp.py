from pathlib import Path
import sys

from tree_sitter import Language, Parser
import tree_sitter_c_sharp

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOT = ROOT / "project-zomboid-3d" / "Assets" / "Scripts"

language = Language(tree_sitter_c_sharp.language())
parser = Parser(language)

files = sorted(SOURCE_ROOT.rglob("*.cs"))
if not files:
    print(f"No C# source files found under {SOURCE_ROOT}")
    sys.exit(1)

failed = False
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
        and "if (!schoolCampReached || relayMissionCompleted) return false;" in bootstrap,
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
    "persistent infected IDs include the bus station": "for (int i = 0; i < 43; i++)" in bootstrap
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
    "persistent infected IDs include the relay station": "for (int i = 0; i < 43; i++)" in bootstrap
        and "CreateInfected(new Vector3(49f, 1f, -13f), 42);" in bootstrap,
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

