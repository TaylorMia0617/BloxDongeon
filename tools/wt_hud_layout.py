import json, io, collections

path = r"D:\BloxDongeon\blox-dungoen\Assets\Data\ui.json"
data = json.load(io.open(path, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
page = next(p for p in data["pages"] if p["id"] == "combat")

# 战场铺满到页脚，HUD 不再单独占一条
for e in page["elements"]:
    if e["id"] == "combat-arena":
        e["y"], e["height"] = 96, 760
    elif e["id"] == "combat-card_vehicle":
        e["x"], e["y"], e["width"], e["height"] = 134, 702, 320, 80
    elif e["id"] == "combat-card_reload":
        e["x"], e["y"], e["width"], e["height"] = 1292, 360, 104, 230

def element(eid, kind, x, y, w, h):
    return collections.OrderedDict([
        ("id", eid), ("kind", kind), ("text", ""), ("image", ""),
        ("x", x), ("y", y), ("width", w), ("height", h),
        ("fontSize", 18), ("color", "d7dfd0"), ("align", "left"),
        ("action", ""), ("binding", ""), ("visibleWhen", ""), ("primary", False),
    ])

page["elements"] = [e for e in page["elements"] if e["id"] != "combat-minimap"]
idx = next(i for i, e in enumerate(page["elements"]) if e["id"] == "combat-card_vehicle")
page["elements"].insert(idx, element("combat-minimap", "minimap", 40, 700, 81, 81))

io.open(path, "w", encoding="utf-8", newline="\n").write(
    json.dumps(data, ensure_ascii=False, indent=2) + "\n")

print("combat layout:")
for e in page["elements"]:
    print(f"  {e['id']:22} {e['kind']:13} ({e['x']:5.0f},{e['y']:4.0f}) {e['width']:5.0f}x{e['height']:4.0f}")
