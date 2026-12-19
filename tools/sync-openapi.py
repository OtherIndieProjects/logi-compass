import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
doc_path = root / "src" / "AAALogistics.Host" / "openapi" / "v1.json"
doc = json.loads(doc_path.read_text(encoding="utf-8"))
paths = doc.setdefault("paths", {})
pattern = re.compile(
    r"(internalApi|portalApi|endpoints)\s*\.\s*Map(Get|Post|Put|Delete|Patch)\s*\(\s*\"([^\"]+)\"",
    re.S,
)
found = []
for file in (root / "src" / "AAALogistics.Api" / "Hosting").glob("*.cs"):
    text = file.read_text(encoding="utf-8")
    for receiver, method, route in pattern.findall(text):
        if route.startswith("/api/"):
            full = route
        elif receiver == "portalApi" or file.name.startswith("Portal"):
            full = "/api/v1/portal" + route
        elif file.name.startswith("Studio"):
            full = "/api/v1/internal/studio" + route
        else:
            full = "/api/v1/internal" + route
        found.append((method.lower(), full))

for method, full in (
    ("get", "/health/live"),
    ("get", "/health/ready"),
    ("get", "/hubs/operations"),
    ("get", "/hubs/chat"),
):
    found.append((method, full))

added = 0
for method, full in found:
    item = paths.setdefault(full, {})
    if method not in item:
        item[method] = {
            "summary": full,
            "responses": {"200": {"description": "OK"}},
            "security": [{"Bearer": []}],
        }
        added += 1

doc_path.write_text(json.dumps(doc, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(f"routes {len(found)} paths {len(paths)} ops_added {added}")
