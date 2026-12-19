"""Mechanical cross-reference audit of Assets/Data/*.json against the rules
the C# validators claim to enforce (AssetDatabase.Validate / UiDatabase.Validate).
Read-only. Prints findings; exit code 0 always."""
import json, os, sys, collections

root = r"D:\BloxDongeon\blox-dungoen\Assets\Data"
def load(name, default=None):
    p = os.path.join(root, name)
    if not os.path.exists(p):
        return default
    with open(p, "rb") as f:
        raw = f.read()
    return json.loads(raw.decode("utf-8"))

blocks   = (load("blocks.json")   or {}).get("items", [])
turrets  = (load("turrets.json")  or {}).get("items", [])
monsters = (load("monsters.json") or {}).get("items", [])
techs    = (load("techs.json")    or {}).get("items", [])
passives = (load("passives.json") or {}).get("items", [])
rooms    = (load("rooms.json")    or {}).get("items", [])
rules    = load("rules.json", {}) or {}
ui       = load("ui.json", {}) or {}

def ids(items, key="id"):
    return [str(i.get(key, "")) for i in items]

block_ids  = ids(blocks)
turret_ids = ids(turrets)
module_ids = block_ids + turret_ids
size_of = {}
for b in blocks:  size_of["block:" + b["id"]] = int(b.get("size", 1))
for t in turrets: size_of["turret:" + t["id"]] = int(t.get("size", 1))

out = []
def say(*a): out.append(" ".join(str(x) for x in a))

say("=== COUNTS ===")
say(f"blocks={len(blocks)} turrets={len(turrets)} monsters={len(monsters)} "
    f"techs={len(techs)} passives={len(passives)} rooms={len(rooms)}")

# --- id namespaces -----------------------------------------------------------
say("\n=== ID NAMESPACE ===")
dup_mod = [k for k, v in collections.Counter(module_ids).items() if v > 1]
say("duplicate module ids (block+turret share one dict in BuildModules):", dup_mod or "none")
say("module ids:", sorted(module_ids))

# --- monsters ---------------------------------------------------------------
say("\n=== MONSTER LAYOUTS ===")
for m in monsters:
    parts = m.get("parts", [])
    probs = []
    refs = []
    occ = {}
    for p in parts:
        a = p.get("asset", "")
        if a not in size_of:
            probs.append(f"unknown asset {a!r}")
            continue
        refs.append(a)
        s = size_of[a]
        x, y = int(p.get("x", 0)), int(p.get("y", 0))
        if not (-4 <= x and -4 <= y and x + s - 1 <= 4 and y + s - 1 <= 4):
            probs.append(f"{a} out of grid at ({x},{y}) size {s}")
        for dx in range(s):
            for dy in range(s):
                c = (x + dx, y + dy)
                if c in occ:
                    probs.append(f"overlap at {c}: {a} vs {occ[c]}")
                occ[c] = a
    if not any(p.get("asset") == "block:core" and int(p.get("x", 0)) == 0 and int(p.get("y", 0)) == 0
               for p in parts):
        probs.append("no block:core at (0,0)")
    # connectivity BFS from the core part, edge-adjacent cells
    if not probs:
        core = next(p for p in parts if p.get("asset") == "block:core")
        seen = {id(core)}
        q = [core]
        while q:
            cur = q.pop(0)
            s = size_of[cur["asset"]]
            for dx in range(s):
                for dy in range(s):
                    cx, cy = int(cur["x"]) + dx, int(cur["y"]) + dy
                    for ddx, ddy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        hit = occ.get((cx + ddx, cy + ddy))
                        if hit is None:
                            continue
                        nxt = next(p for p in parts if p.get("asset") == hit and id(p) not in seen) if False else None
        # simpler: union-find over cells -> parts
        parent = {}
        def find(c):
            while parent[c] != c:
                parent[c] = parent[parent[c]]
                c = parent[c]
            return c
        def union(a, b):
            ra, rb = find(a), find(b)
            if ra != rb: parent[ra] = rb
        for c in occ: parent[c] = c
        for c in occ:
            for d in ((1, 0), (0, 1)):
                n = (c[0] + d[0], c[1] + d[1])
                if n in occ: union(c, n)
        roots = {find(c) for c in occ}
        if len(roots) > 1:
            probs.append(f"disconnected: {len(roots)} islands")
    say(f"{m.get('id'):12} hpScale={m.get('hpScale')} speed={m.get('speed')} behavior={m.get('behavior')!r} "
        f"parts={len(parts)} -> {'OK' if not probs else '; '.join(probs)}")

# --- rules ------------------------------------------------------------------
say("\n=== RULES LINKAGE ===")
for did in rules.get("dropPool", []):
    if did not in module_ids:
        say(f"dropPool BROKEN: {did!r} is not a module id")
say("dropPool:", rules.get("dropPool", []))
for it in rules.get("startingLayout", []):
    k = it.get("kind", "")
    if k not in module_ids:
        say(f"startingLayout BROKEN: {k!r} is not a module id")
    if k == "core":
        say("startingLayout CONTAINS core (validator rejects this)")
say("startingLayout:", [(i.get("kind"), i.get("x"), i.get("y")) for i in rules.get("startingLayout", [])])

# --- rooms ------------------------------------------------------------------
say("\n=== ROOMS ===")
say([(r.get("name"), r.get("kind")) for r in rooms])
bad = [r for r in rooms if r.get("kind") not in ("battle", "workshop", "research", "boss")]
say("invalid room kinds:", bad or "none")
say("battle count:", sum(1 for r in rooms if r.get("kind") == "battle"),
    "| boss count:", sum(1 for r in rooms if r.get("kind") == "boss"))

# --- ui ---------------------------------------------------------------------
STATES = ["", "menu", "hangar", "combat", "clear", "result", "build", "tech", "passives", "pause", "leave"]
KINDS = ["panel", "label", "button", "image", "bar", "roomlist", "arena", "minimap",
         "card_energy", "card_structure", "card_weapons", "card_mobility",
         "card_vehicle", "card_reload", "shade",
         "modal_build", "modal_tech", "modal_passives", "modal_pause", "modal_leave", "modal_result"]
ACTIONS = ["begin", "start", "build", "tech", "passives", "pause", "leave", "repair", "result_hub", "quit"]
BINDINGS = ["points", "scrap", "energy", "room_name", "room_sector", "room_desc", "scene", "clock",
            "modules", "inventory", "passives", "hp_text", "core_text", "context_title", "context_text",
            "message", "save", "hp", "core", "boss", "wave", "wave_hint", "clear_banner", "clear_hint", "boss_name"]
BAR = ["hp", "core", "energy", "boss"]
COND = ["hangar", "in_run", "clear", "functional", "research", "battle", "boss"]

pages = ui.get("pages", [])
say(f"\n=== UI: {len(pages)} pages, {sum(len(p.get('elements', [])) for p in pages)} elements ===")
seen_page = set()
used_kinds, used_bind, used_action, used_cond = collections.Counter(), collections.Counter(), collections.Counter(), collections.Counter()
for p in pages:
    pid, st = p.get("id"), p.get("state", "")
    if pid in seen_page: say(f"page id DUPLICATE: {pid}")
    seen_page.add(pid)
    if st not in STATES: say(f"page {pid}: BAD state {st!r}")
    els = p.get("elements", [])
    seen_el = set()
    arenas = modals = 0
    for e in els:
        eid, kind = e.get("id"), e.get("kind", "")
        if eid in seen_el: say(f"page {pid}: duplicate element id {eid}")
        seen_el.add(eid)
        used_kinds[kind] += 1
        if kind not in KINDS: say(f"page {pid}/{eid}: UNKNOWN kind {kind!r}")
        if kind == "arena": arenas += 1
        if str(kind).startswith("modal_"): modals += 1
        a = e.get("action", "")
        if a:
            used_action[a] += 1
            if a not in ACTIONS: say(f"page {pid}/{eid}: UNKNOWN action {a!r}")
        b = e.get("binding", "")
        if b:
            used_bind[b] += 1
            if b not in BINDINGS: say(f"page {pid}/{eid}: UNKNOWN binding {b!r}")
        if kind == "bar" and e.get("binding", "") not in BAR:
            say(f"page {pid}/{eid}: bar binding {e.get('binding')!r} not in {BAR}")
        c = e.get("visibleWhen", "")
        if c:
            used_cond[c] += 1
            if c not in COND: say(f"page {pid}/{eid}: UNKNOWN visibleWhen {c!r}")
        if kind in ("label", "button") and not str(e.get("text", "")).strip() and not b:
            say(f"page {pid}/{eid}: text element has neither text nor binding")
    if arenas > 1: say(f"page {pid}: {arenas} arena elements (validator allows 1)")
    if modals > 1: say(f"page {pid}: {modals} modal elements (validator allows 1)")

say("\npage states:", [(p.get("id"), p.get("state", "")) for p in pages])
say("states covered:", sorted({p.get("state", "") for p in pages}))
say("states missing from ui.json:", [s for s in STATES if s and s not in {p.get("state", "") for p in pages}])
say("\nkinds used:", dict(used_kinds))
say("kinds in registry never used:", [k for k in KINDS if k not in used_kinds])
say("bindings used:", dict(used_bind))
say("bindings in registry never used:", [b for b in BINDINGS if b not in used_bind])
say("actions used:", dict(used_action))
say("actions in registry never used:", [a for a in ACTIONS if a not in used_action])
say("conditions used:", dict(used_cond))
say("conditions in registry never used:", [c for c in COND if c not in used_cond])

print("\n".join(out))
