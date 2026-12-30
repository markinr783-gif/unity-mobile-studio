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
