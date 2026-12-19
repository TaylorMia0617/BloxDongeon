using Godot;
using BloxDungoen.Assets;
using BloxDungoen.Ui;
namespace BloxDungoen;

public static class SelfTests
{
    public static int Run()
    {
        int failures = 0, passed = 0;
        string testRoot = System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://.godot"), "rule-tests", Guid.NewGuid().ToString("N"));
        GameModel New() => new(new SaveStore(System.IO.Path.Combine(testRoot, Guid.NewGuid().ToString("N"))), 123);
        RunStats Stats() => RunStats.From(new MetaProgress());
        void Assert(bool condition, string message = "assertion failed") { if (!condition) throw new Exception(message); }
        void Test(string name, Action action) { try { action(); passed++; GD.Print("PASS " + name); } catch (Exception e) { failures++; GD.PushError("FAIL " + name + ": " + e.Message); } }
        Test("free initial fortress is valid", () => { var s = Stats(); var b = Rules.FromLayout(Definitions.StartingLayout, s); Assert(Rules.Validate(b, s) == null); Assert(Rules.Capacity(b) == 6); });
        Test("overlap and out-of-grid placement are rejected", () => { var s = Stats(); List<Block> b = [Rules.Create("core", s)]; Assert(Rules.PlacementError(b, Rules.Create("gun", s), s) != null); Assert(Rules.PlacementError(b, Rules.Create("armor", s, 5), s) != null); });
        Test("large modules require research and consume four capacity", () => { var s = Stats(); List<Block> b = [Rules.Create("core", s)]; var plate = Rules.Create("plate", s, 1); Assert(Rules.PlacementError(b, plate, s) != null); s.Size = 2; Assert(Rules.PlacementError(b, plate, s) == null); b.Add(plate); Assert(Rules.Capacity(b) == 4); Assert(b.Count == 2); });
        Test("diagonal contact cannot power a turret", () => { var s = Stats(); Assert(Rules.Validate([Rules.Create("core", s), Rules.Create("gun", s, 1, 1)], s) != null); });
        Test("large footprint transmits connectivity", () => { var s = Stats(); Assert(Rules.Connected([Rules.Create("core", s), Rules.Create("plate", s, 1), Rules.Create("gun", s, 3, 1)]).Count == 3); });
        Test("quantity and capacity are separate limits", () => { var s = Stats(); s.Count = 1; List<Block> b = [Rules.Create("core", s), Rules.Create("gun", s, 1)]; Assert(Rules.PlacementError(b, Rules.Create("armor", s, 0, 1), s) != null); s.Count = 8; s.Capacity = 1; Assert(Rules.PlacementError(b, Rules.Create("armor", s, 0, 1), s) != null); });
        Test("shortest rotation crosses the +/-PI boundary", () => { float a = Rules.Turn(MathF.PI - .01f, -MathF.PI + .01f, .03f); Assert(MathF.Abs(a - (MathF.PI + .01f)) < .001f); });
        Test("mouse following is limited to 360 degrees per second", () => { var g = New(); g.EnterHangar(); g.Angle = 0; g.Aim = g.Position + Vector2.Right * 300; g.Update(1f / 60); Assert(MathF.Abs(g.Angle - MathF.Tau / 60) < .001f); });
        Test("mouse dead zone holds the heading", () => { var g = New(); g.EnterHangar(); g.Angle = 1.2f; g.Aim = g.Position; g.Update(1f / 60); Assert(g.Angle == 1.2f); });
        Test("WASD movement remains in screen coordinates", () => { var g = New(); g.EnterHangar(); g.Angle = 2; g.Aim = g.Position; Vector2 p = g.Position; g.Movement = new(1, -1); g.Update(1f / 60); Assert(g.Position.X > p.X && g.Position.Y < p.Y); });
        Test("fast projectiles hit outer armor before the core", () => { var s = Stats(); var armor = Rules.Create("armor", s, 1); var core = Rules.Create("core", s); float? a = Rules.SegmentBlock(new(200, 0), new(-200, 0), armor, Vector2.Zero, 0), b = Rules.SegmentBlock(new(200, 0), new(-200, 0), core, Vector2.Zero, 0); Assert(a.HasValue && b.HasValue && a < b); });
        Test("collision geometry rotates with the hull", () => { var s = Stats(); var b = Rules.Create("armor", s, 1); Assert(Rules.SegmentBlock(new(0, 100), new(0, 20), b, Vector2.Zero, MathF.PI / 2) != null); Assert(Rules.SegmentBlock(new(0, 100), new(0, 20), b, Vector2.Zero, 0) == null); });
        Test("actual bullet damage respects the first armor impact", () => { var g = New(); g.Start(); g.WaveTimer = 999; var coreDef = Definitions.Modules["core"]; var armorDef = Definitions.Modules["armor"]; g.Blocks = [Rules.Create("core", g.Stats), Rules.Create("armor", g.Stats, 1), Rules.Create("gun", g.Stats, -1)]; g.Position = new(700, 500); g.Angle = 0; g.Aim = g.Position; g.Bullets.Add(new() { Position = new(790, 500), Velocity = new(-600, 0), Damage = 15, Life = 1, Hostile = true, Radius = 2 }); for (int i = 0; i < 10; i++) g.Update(1f / 60); Assert(g.Blocks[0].Hp == coreDef.Hp && g.Blocks[1].Hp == armorDef.Hp - MathF.Max(0, 15 - armorDef.Defense)); });
        Test("broken bridge drops a damaged turret without copying it", () => { var g = New(); g.Start(); var bridge = Rules.Create("armor", g.Stats, 1); var gun = Rules.Create("gun", g.Stats, 2, rarity: 1, level: 2); gun.Hp = 33; g.Blocks = [Rules.Create("core", g.Stats), bridge, gun]; g.Hit(bridge, 999); Assert(g.Blocks.Count == 1 && g.Wrecks.Count == 1 && g.Drops.Count == 1); Assert(g.Drops[0].Module!.Hp == 33 && g.Drops[0].Module!.Id == gun.Id); var drop = g.Drops[0]; g.Drops.Clear(); g.Collect(drop); g.Collect(drop); Assert(g.Inventory.Count == 1); });
        Test("one free repair per station and wreck records are consumed", () => { var g = New(); g.Start(); g.Hit(g.Blocks[1], 999); g.Room = 3; g.EnterRoom(); g.Repair(); Assert(!g.FreeRepair && g.Wrecks.Count == 0 && g.Scrap == 0); var ids = g.Blocks.Concat(g.Inventory).Select(b => b.Id).ToList(); Assert(ids.Count == ids.Distinct().Count()); g.Blocks[0].Hp = 20; g.Repair(); Assert(g.Blocks[0].Hp == 20); });
        Test("blocked repair position goes to inventory", () => { var s = Stats(); List<Block> b = [Rules.Create("core", s), Rules.Create("gun", s, 1)]; List<Block> inv = [], wreck = [Rules.Create("armor", s, 1)]; Rules.RepairAll(b, inv, wreck, s); Assert(inv.Count == 1 && wreck.Count == 0); Rules.RepairAll(b, inv, wreck, s); Assert(inv.Count == 1); });
        Test("upgrades retain damage percentage", () => { var s = Stats(); var b = Rules.Create("armor", s, 1); b.Hp /= 2; Rules.Upgrade(b, s); Assert(MathF.Abs(b.Hp / Rules.MaxHp(b, s) - .5f) < .01f); });
        Test("combat does not allow repair or upgrade", () => { var g = New(); g.Start(); g.Scrap = 100; g.Blocks[1].Hp = 1; g.Repair(); g.Improve(g.Blocks[1].Id); Assert(g.Scrap == 100 && g.Blocks[1].Hp == 1 && g.Blocks[1].Level == 1); });
        Test("left-button firing simulation destroys a target", () => { var g = New(); g.Start(); g.WaveTimer = 999; g.Spawn("shooter", new(1000, 800)); g.Enemies[0].Hp = g.Enemies[0].Max = 26; g.Enemies[0].Timer = 999; g.Aim = new(1000, 800); g.Firing = true; for (int i = 0; i < 120; i++) g.Update(1f / 60); Assert(g.Kills >= 1); });
        Test("permanent purchases apply only to the next run", () => { var g = New(); g.Start(); g.Meta.Points = 100; g.Purchase("attack"); Assert(g.Stats.Attack == 1 && g.Meta.Tech["attack"] == 1); g.ReturnToHub(); Assert(MathF.Abs(g.Stats.Attack - 1.12f) < .001f); });
        Test("two unlocked passive slots are enforced", () => { var g = New(); foreach (string k in g.Meta.Passives.Keys.ToArray()) g.Meta.Passives[k] = 1; g.Equip("siphon"); g.Equip("rage"); g.Equip("salvage"); Assert(g.Meta.Equipped.Count == 2); g.Equip("rage"); g.Equip("salvage"); Assert(g.Meta.Equipped.Contains("salvage")); });
        Test("death retains research and blueprints; redeployment is free", () => { var g = New(); g.Start(); g.Collect(new() { Kind = "point", Value = 22 }); g.Collect(new() { Kind = "blueprint", Blueprint = "cannon" }); g.Hit(g.Blocks[0], 99999); Assert(g.Panel == "result"); g.ReturnToHub(); g.Start(); Assert(g.Meta.Points == 22 && g.Meta.Blueprints.Contains("cannon") && g.Scrap == 0 && g.Inventory.Count == 0 && g.Blocks[0].Hp == Definitions.Modules["core"].Hp); });
        Test("atomic JSON save restores on a new client session", () => { var g = New(); g.Meta.Points = 55; g.Meta.Settings.Shake = false; g.Save(); var reload = new GameModel(g.Store); Assert(reload.Meta.Points == 55 && !reload.Meta.Settings.Shake); Assert(File.Exists(g.Store.PathName)); });
        Test("corrupt saves recover a valid backup", () => { var g = New(); g.Meta.Points = 10; g.Save(); g.Meta.Points = 20; g.Save(); File.WriteAllText(g.Store.PathName, "{broken"); var reload = new GameModel(g.Store); Assert(reload.Meta.Points == 10); });
        Test("eight rooms form a complete expedition", () => { var g = New(); g.Start(); for (int i = 0; i < 8; i++) { Assert(g.Room == i); if (i is 3 or 6) { Assert(g.Clear && g.FreeRepair); g.Repair(); } else if (i == 7) { Assert(g.Enemies[0].Kind == "boss"); g.Enemies[0].Hp = 0; g.Kill(g.Enemies[0]); } else { for (int w = 0; w < 4; w++) { g.SpawnWave(); foreach (var e in g.Enemies.ToArray()) { e.Hp = 0; g.Kill(e); } g.Enemies.Clear(); } g.Update(1f / 60); Assert(g.Clear); foreach (var d in g.Drops) g.Collect(d); g.Drops.Clear(); } if (i < 7) g.Next(i % 2 == 0 ? "arms" : "research"); } Assert(g.Victory && g.Meta.Wins == 1 && g.Meta.Points >= 40); });
        Test("paused simulation advances neither player nor enemies", () => { var g = New(); g.Start(); g.Movement = Vector2.Right; g.Open("pause"); Vector2 pos = g.Position; float t = g.Elapsed; g.Update(1); Assert(g.Position == pos && g.Elapsed == t); });
        Test("defense subtracts from incoming damage", () => { var g = New(); g.Start(); var armor = g.Blocks.First(b => b.Kind == "armor"); var core = g.Blocks[0]; float armorBefore = armor.Hp; g.Hit(armor, 10); Assert(armor.Hp == armorBefore - MathF.Max(0, 10 - armor.Def.Defense), $"armor={armor.Hp} def={armor.Def.Defense}"); float coreBefore = core.Hp; g.Hit(core, 1); Assert(core.Hp == coreBefore - MathF.Max(0, 1 - core.Def.Defense), $"core={core.Hp} def={core.Def.Defense}"); });
        Test("energy block raises supply and speed factor", () => { var s = Stats(); var blocks = Rules.FromLayout(Definitions.StartingLayout, s); float before = Energy.SpeedFactor(blocks); blocks.Add(Rules.Create("energy", s, 2)); Assert(Energy.SpeedFactor(blocks) > before); });
        Test("core level raises energy supply", () => { var s = Stats(); var core = Rules.Create("core", s); float before = Energy.CoreSupply(core); core.Level = 3; Assert(Energy.CoreSupply(core) > before); });
        Test("hud readout mirrors energy, structure and weapons", () =>
        {
            var g = New(); g.Start(); var r = CombatReadout.From(g);
            Assert(r.Cap == g.EnergyMax);
            Assert(MathF.Abs(r.Demand - g.DemandEnergy) < .001f);
            Assert(MathF.Abs(r.Demand - (Energy.BaseDemand + r.WeightLoad + r.EngineLoad)) < .001f);
            Assert(r.Weapons == g.Blocks.Count(b => b.Def.Damage > 0) && r.Weapons > 0);
            Assert(MathF.Abs(r.MaxHp - g.Blocks.Sum(b => Rules.MaxHp(b, g.Stats))) < .001f);
            Assert(MathF.Abs(r.Hp - r.MaxHp) < .001f);
            Assert(r.SalvoCost > 0 && MathF.Abs(r.Guns.Sum(x => x.Cost) - r.SalvoCost) < .001f && r.SalvosLeft > 0);
            Assert(MathF.Abs(r.Speed - (205 + r.SpeedBonus) * g.Stats.Speed * Energy.SpeedFactor(g.Blocks)) < .001f);
        });
        Test("hud readout speed matches one frame of movement", () =>
        {
            var g = New(); g.Start(); g.WaveTimer = 999; var r = CombatReadout.From(g);
            Vector2 before = g.Position; g.Movement = Vector2.Up; g.Update(1f);
            Assert(MathF.Abs((before - g.Position).Length() - r.Speed) < .01f, $"moved {(before - g.Position).Length():0.0} but readout says {r.Speed:0.0}");
        });
        Test("hud totals follow destroyed modules", () =>
        {
            var g = New(); g.Start(); var r0 = CombatReadout.From(g);
            g.Hit(g.Blocks.First(b => b.Def.Damage > 0), 9999); var r1 = CombatReadout.From(g);
            Assert(r1.Weapons == r0.Weapons - 1 && r1.MaxHp < r0.MaxHp && r1.Hp <= r1.MaxHp);
        });
        Test("firing spends energy and pushes the magazine into reload", () => { var g = New(); g.Start(); g.WaveTimer = 999; var gun = g.Blocks.First(b => b.Kind == "gun"); gun.Rounds = 1; float before = g.EnergyPool; g.Aim = g.Position + Vector2.Right * 300; g.Firing = true; g.Update(1f / 60); Assert(gun.Rounds == 0 && gun.ReloadTimer > 0 && g.EnergyPool < before); });
        Test("exhausted vehicle stays put until energy recovers", () => { var g = New(); g.Start(); g.Exhausted = true; g.EnergyPool = 0; g.Movement = Vector2.Right; Vector2 before = g.Position; g.Update(1f / 60); Assert(g.Position == before && g.Exhausted); });
        Test("asset files are loaded from Assets/Data", () => { Assert(Godot.FileAccess.FileExists(AssetDatabase.BlocksPath) && Godot.FileAccess.FileExists(AssetDatabase.TurretsPath)); Assert(Definitions.Modules["gun"].Magazine > 0 && Definitions.Modules["armor"].Defense > 0 && Definitions.Modules["engine"].BlockType == BlockType.Engine); });
        Test("flow state machine walks menu, hangar, combat, clear, result", () => { var g = New(); Assert(g.Flow == GameFlow.Menu && g.Panel == "" && !g.InRun); g.EnterHangar(); Assert(g.Flow == GameFlow.Hangar); g.Start(); Assert(g.Flow == GameFlow.Combat && g.InRun && !g.Clear); g.RoomCleared(); Assert(g.Flow == GameFlow.RoomClear && g.Clear); g.Open("build"); Assert(g.Panel == "build"); g.Open(""); Assert(g.Panel == ""); g.Finish(true); Assert(g.Flow == GameFlow.Result && g.Panel == "result"); g.ReturnToHub(); Assert(g.Flow == GameFlow.Hangar && g.Panel == "" && !g.InRun); });
        Test("menu gates workshop overlays and hangar entry", () => { var g = New(); Assert(g.Flow == GameFlow.Menu); g.Open("build"); Assert(g.Panel == "" && g.Flow == GameFlow.Menu); g.EnterHangar(); Assert(g.Flow == GameFlow.Hangar); g.EnterHangar(); Assert(g.Flow == GameFlow.Hangar); });
        Test("invalid flow transitions are ignored", () => { var g = New(); g.Start(); g.Next("arms"); Assert(g.Room == 0 && g.Flow == GameFlow.Combat); g.Open("build"); Assert(g.Panel == ""); g.Finish(true); g.Open("pause"); Assert(g.Panel == "result"); });
        Test("workshop room enters clear state", () => { var g = New(); g.Start(); g.Room = 3; g.EnterRoom(); Assert(g.Flow == GameFlow.RoomClear && g.Clear && g.FreeRepair); g.Next("arms"); Assert(g.Room == 4 && g.Flow == GameFlow.Combat); });
        Test("monster layout validation rejects overlapping parts", () => { var m = new MonsterAsset { Id = "test-monster", Name = "测试", Parts = [new() { Asset = "block:core", X = 0, Y = 0 }, new() { Asset = "block:armor", X = 0, Y = 0 }] }; AssetDatabase.Monsters.Add(m); var errors = AssetDatabase.Validate(); Assert(errors.Any(e => e.Contains("test-monster"))); AssetDatabase.Monsters.Remove(m); Assert(AssetDatabase.Validate().All(e => !e.Contains("test-monster"))); });
        Test("ui layout loads authored pages from json", () => { UiDatabase.EnsureLoaded(); Assert(UiDatabase.Validate().Count == 0); foreach (var page in UiDatabase.Pages) Assert(UiDatabase.States.Contains(page.State)); });
        Test("ui layout validation rejects duplicate element ids", () =>
        {
            UiDatabase.EnsureLoaded(); var page = new UiPage { Id = "test-page", Name = "测试", State = "combat", Elements = [new() { Id = "a", Kind = "label", Text = "x", Width = 10, Height = 10 }] };
            UiDatabase.Pages.Add(page);
            try
            {
                Assert(UiDatabase.Validate().Count == 0);
                page.Elements.Add(new() { Id = "a", Kind = "panel", Width = 10, Height = 10 });
                Assert(UiDatabase.Validate().Any(e => e.Contains("test-page")));
            }
            finally { UiDatabase.Pages.Remove(page); }
        });
        Test("ui layout validation rejects unknown kind, action and binding", () =>
        {
            UiDatabase.EnsureLoaded(); var page = new UiPage { Id = "test-bad", Name = "坏", State = "combat" };
            UiDatabase.Pages.Add(page);
            try
            {
                page.Elements.Add(new() { Id = "e1", Kind = "wat", Width = 10, Height = 10 });
                page.Elements.Add(new() { Id = "e2", Kind = "button", Text = "x", Action = "nope", Width = 10, Height = 10 });
                page.Elements.Add(new() { Id = "e3", Kind = "label", Binding = "nope", Width = 10, Height = 10 });
                page.Elements.Add(new() { Id = "e4", Kind = "label", Text = "x", VisibleWhen = "nope", Width = 10, Height = 10 });
                var errors = UiDatabase.Validate();
                Assert(errors.Any(e => e.Contains("wat")) && errors.Any(e => e.Contains("nope")));
            }
            finally { UiDatabase.Pages.Remove(page); }
        });
        Test("ui page lookup follows state and tolerates a blank project", () =>
        {
            UiDatabase.EnsureLoaded(); var backup = UiDatabase.Pages.ToList();
            try
            {
                UiDatabase.Pages.Clear();
                Assert(UiDatabase.PageFor("combat") == null);
                UiDatabase.Pages.Add(new() { Id = "blank", Name = "空白", State = "", Elements = [] });
                Assert(UiDatabase.PageFor("combat")?.Id == "blank");
                UiDatabase.Pages.Add(new() { Id = "fight", Name = "战斗", State = "combat", Elements = [] });
                Assert(UiDatabase.PageFor("combat")?.Id == "fight" && UiDatabase.PageFor("clear")?.Id == "blank");
            }
            finally { UiDatabase.Pages.Clear(); UiDatabase.Pages.AddRange(backup); }
        });
        Test("ui runtime bindings and conditions cover the shipped pages", () => { UiDatabase.EnsureLoaded(); foreach (var page in UiDatabase.Pages) foreach (var e in page.Elements) { if (!string.IsNullOrEmpty(e.Action)) Assert(UiDatabase.Actions.Contains(e.Action)); if (!string.IsNullOrEmpty(e.Binding)) Assert(UiDatabase.Bindings.Contains(e.Binding)); if (!string.IsNullOrEmpty(e.VisibleWhen)) Assert(UiDatabase.Conditions.Contains(e.VisibleWhen)); } });
        Test("overlay pages are picked up by state when present", () =>
        {
            UiDatabase.EnsureLoaded();
            foreach (var state in new[] { "build", "tech", "passives", "pause", "leave", "result" })
                if (UiDatabase.Pages.Any(p => p.State == state))
                    Assert(UiDatabase.PageFor(state)?.State == state, $"state {state} 没匹配到自己");
        });
        Test("empty asset project boots to a blank hangar", () =>
        {
            var blocks = AssetDatabase.Blocks.ToList(); var turrets = AssetDatabase.Turrets.ToList(); var monsters = AssetDatabase.Monsters.ToList();
            var techs = AssetDatabase.Techs.ToList(); var passives = AssetDatabase.Passives.ToList(); var rooms = AssetDatabase.Rooms.ToList();
            var dropPool = AssetDatabase.Rules.DropPool.ToList(); var startLayout = AssetDatabase.Rules.StartingLayout.ToList();
            try
            {
                AssetDatabase.Blocks.Clear(); AssetDatabase.Turrets.Clear(); AssetDatabase.Monsters.Clear();
                AssetDatabase.Techs.Clear(); AssetDatabase.Passives.Clear(); AssetDatabase.Rooms.Clear();
                AssetDatabase.Rules.DropPool.Clear(); AssetDatabase.Rules.StartingLayout.Clear();
                AssetDatabase.BuildModules(); AssetDatabase.BuildContent();
                Assert(AssetDatabase.Validate().Count == 0);

                var g = New();
                Assert(g.Flow == GameFlow.Menu && g.Blocks.Count == 0 && g.InRun == false);
                g.EnterHangar();
                Assert(g.Flow == GameFlow.Hangar && g.Blocks.Count == 0);
                Assert(g.CurrentRoom.Name == "未配置房间" && g.CurrentRoom.Kind == "battle");
                g.Movement = Vector2.Right; Vector2 before = g.Position; g.Update(1f / 60);
                Assert(g.Position.X > before.X);
                g.Start();
                Assert(g.Flow == GameFlow.Hangar && g.Panel == "" && g.Message.Length > 0);
                g.DropModule(new(0, 0));
                Assert(g.Drops.Count == 0);
                Assert(CombatReadout.From(g).Weapons == 0 && CombatReadout.From(g).MaxHp == 0);
            }
            finally
            {
                AssetDatabase.Blocks.Clear(); AssetDatabase.Blocks.AddRange(blocks);
                AssetDatabase.Turrets.Clear(); AssetDatabase.Turrets.AddRange(turrets);
                AssetDatabase.Monsters.Clear(); AssetDatabase.Monsters.AddRange(monsters);
                AssetDatabase.Techs.Clear(); AssetDatabase.Techs.AddRange(techs);
                AssetDatabase.Passives.Clear(); AssetDatabase.Passives.AddRange(passives);
                AssetDatabase.Rooms.Clear(); AssetDatabase.Rooms.AddRange(rooms);
                AssetDatabase.Rules.DropPool.Clear(); AssetDatabase.Rules.DropPool.AddRange(dropPool);
                AssetDatabase.Rules.StartingLayout.Clear(); AssetDatabase.Rules.StartingLayout.AddRange(startLayout);
                AssetDatabase.BuildModules(); AssetDatabase.BuildContent();
            }
        });
        Test("techs, rooms and starting layout load from json", () => { Assert(Godot.FileAccess.FileExists(AssetDatabase.RulesPath) && Godot.FileAccess.FileExists(AssetDatabase.TechsPath) && Godot.FileAccess.FileExists(AssetDatabase.RoomsPath)); Assert(Definitions.Techs.Count >= 7 && Definitions.Rooms.Length == 8 && Definitions.StartingLayout.Length == 6 && Definitions.ModuleKinds.Contains("gun")); });
        Test("ui fonts load from Assets/Fonts", () =>
        {
            UiDatabase.EnsureLoaded();
            Assert(UiDatabase.Fonts.Count > 0, "ui.json 没有 fonts");
            Assert(UiDatabase.Fonts.ContainsKey("body"), "缺少 body 字体槽位");
            Assert(UiDatabase.Fonts["body"].Path.Length > 0, "body 槽位没有字体文件");
            Assert(FontLibrary.Body is FontFile, "body 退回了系统字体，检查 Assets/Fonts 与 .import");
            Assert(FontLibrary.Resolve("display") is FontFile, "display 退回了系统字体");
            Assert(FontLibrary.Resolve("不存在的槽位") == FontLibrary.Body, "未知槽位应回退正文");
        });
        Test("monster spawning uses the asset composition", () => { var g = New(); g.Start(); g.WaveTimer = 999; g.Spawn("shooter", new(1000, 500)); var enemy = g.Enemies[0]; Assert(enemy.Def != null && enemy.Def.Id == "shooter" && enemy.Hp > 0 && enemy.Pellets >= 1 && enemy.Behavior == "shooter"); Assert(Rules.Validate(g.Blocks, g.Stats) == null); });
        GD.Print($"SELF TESTS: {passed} passed / {failures} failed"); return failures;
    }
}

