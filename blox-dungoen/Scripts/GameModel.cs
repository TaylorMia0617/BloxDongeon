using Godot;
using BloxDungoen.Assets;
namespace BloxDungoen;

public sealed class Enemy
{
    public string Kind = "rush";
    public MonsterAsset? Def;
    public string Behavior = "rush";
    public Vector2 Position;
    public float Hp, Max, Radius, Timer, Warn, Charge, Angle, Flash;
    public int Phase;
    public float Speed = 78;
    public float AttackDamage = 10, AttackInterval = 2.6f, ProjectileSpeed = 290, Spread = .16f;
    public int Pellets = 1;
    public float ContactDamage = 12;
}
public sealed class Bullet
{
    public Vector2 Position, Velocity;
    public float Damage, Life, Radius;
    public bool Hostile;
    public string Color = "b5f58b";
}
public sealed class Loot
{
    public Vector2 Position;
    public string Kind = "scrap", Blueprint = "armor";
    public Block? Module;
    public int Value;
    public float Age;
}
public sealed class Spark
{
    public Vector2 Position, Velocity;
    public float Life, Max, Size;
    public string Color = "b5f58b";
}
public record Station(Vector2 Position, string Name, string Action, string Color);

public enum GameFlow { Menu, Hangar, Combat, RoomClear, Result }

public enum GameOverlay { None, Build, Tech, Passives, Pause }

public sealed class GameModel
{
    public readonly SaveStore Store;
    public MetaProgress Meta;
    public RunStats Stats;
    public bool FreeRepair, Victory;
    public GameFlow Flow { get; private set; } = GameFlow.Hangar;
    public GameOverlay Overlay { get; private set; } = GameOverlay.None;
    /// <summary>开始页（Menu）也是“不在远征中”。</summary>
    public bool InRun => Flow != GameFlow.Hangar && Flow != GameFlow.Menu;
    public bool Clear => Flow == GameFlow.RoomClear;
    public string Panel => Overlay switch
    {
        GameOverlay.Build => "build",
        GameOverlay.Tech => "tech",
        GameOverlay.Passives => "passives",
        GameOverlay.Pause => "pause",
        _ => Flow == GameFlow.Result ? "result" : ""
    };
    public string Route = "arms", Message = "";
    public Vector2 Position = new(750, 650), Aim = new(750, 300), Movement;
    public float Angle, Elapsed, RoomElapsed, WaveTimer, ContactCooldown, Shake, MessageTime;
    public int Room, Wave, Scrap, Kills, Earned, Found;
    private bool _firing;
    public bool Firing { get => _firing; set { if (value && !_firing) FirePulse = true; _firing = value; } }
    public bool FirePulse;
    public float EnergyPool, EnergyMax;
    public bool Exhausted;
    public float DemandEnergy => BloxDungoen.Energy.Demand(Blocks);
    public List<Block> Blocks = [], Inventory = [], Wrecks = [];
    public readonly List<Enemy> Enemies = [];
    public readonly List<Bullet> Bullets = [];
    public readonly List<Loot> Drops = [];
    public readonly List<Spark> Sparks = [];
    public Action Changed = () => { };
    public Action<string> Sound = _ => { };
    public readonly Random Random;
    public RoomDefinition CurrentRoom => Definitions.Rooms.Length == 0 ? EmptyRoom : Definitions.Rooms[Math.Clamp(Room, 0, Definitions.Rooms.Length - 1)];
    private static readonly RoomDefinition EmptyRoom = new("未配置房间", "battle", "资产里还没有房间。");
    public bool Functional => InRun && Clear && CurrentRoom.Kind is "workshop" or "research";
    public GameModel(SaveStore store, int? seed = null)
    {
        Store = store; Random = seed.HasValue ? new Random(seed.Value) : new Random(); Meta = store.Load(); Stats = RunStats.From(Meta); ReturnToHub();
        Flow = GameFlow.Menu; // 启动先停在开始页，由玩家进入机库
    }
    public float Rand() => Random.NextSingle();
    public void Save() => Store.Save(Meta);
    public void RefreshEnergy(bool refill = false)
    {
        EnergyMax = MathF.Max(1, BloxDungoen.Energy.Supply(Blocks) * BloxDungoen.Energy.PoolFactor);
        EnergyPool = refill ? EnergyMax : Math.Clamp(EnergyPool, 0, EnergyMax);
        if (EnergyPool >= DemandEnergy) Exhausted = false;
    }
    public void Toast(string text) { Message = text; MessageTime = 4; Changed(); }
    public void Open(string panel)
    {
        var target = panel switch
        {
            "build" => GameOverlay.Build,
            "tech" => GameOverlay.Tech,
            "passives" => GameOverlay.Passives,
            "pause" => GameOverlay.Pause,
            _ => GameOverlay.None
        };
        bool workshop = Flow is GameFlow.Hangar or GameFlow.RoomClear;
        if ((target is GameOverlay.Build or GameOverlay.Tech or GameOverlay.Passives) && !workshop) return;
        if (target == GameOverlay.Pause && Flow == GameFlow.Result) return;
        Overlay = target; Firing = false; Movement = Vector2.Zero; Changed();
    }
    public void ReturnToHub()
    {
        Flow = GameFlow.Hangar; Overlay = GameOverlay.None; Stats = RunStats.From(Meta); Blocks = Rules.FromLayout(Meta.Layout, Stats);
        if (Rules.Validate(Blocks, Stats) != null) Blocks = Rules.FromLayout(Definitions.StartingLayout, Stats);
        Inventory.Clear(); Wrecks.Clear(); Enemies.Clear(); Bullets.Clear(); Drops.Clear(); Sparks.Clear();
        Position = new(750, 650); Angle = 0; Aim = Position + Vector2.Up * 200; Firing = false; RefreshEnergy(true); Changed();
    }
    /// <summary>开始页 → 机库。</summary>
    public void EnterHangar()
    {
        if (Flow != GameFlow.Menu) return;
        Flow = GameFlow.Hangar; Overlay = GameOverlay.None; Firing = false; Movement = Vector2.Zero; Changed();
    }
    public void Start()
    {
        var error = Rules.Validate(Blocks, Stats); if (error != null) { Toast(error); return; }
        Meta.Layout = Blocks.Where(b => b.Kind != "core").Select(b => new LayoutItem(b.Kind, b.X, b.Y)).ToList();
        Meta.Runs++; Save(); Stats = RunStats.From(Meta); Blocks = Rules.FromLayout(Meta.Layout, Stats);
        Inventory.Clear(); Wrecks.Clear(); Overlay = GameOverlay.None; Room = 0; Scrap = Kills = Earned = Found = 0; Elapsed = 0; Victory = false; Route = "arms";
        RefreshEnergy(true);
        EnterRoom(); Toast("远征开始 · 保护核心，带回新的发现");
    }
    public void EnterRoom()
    {
        Position = new(750, 800); Angle = 0; Aim = new(750, 200); Movement = Vector2.Zero; Firing = false;
        Enemies.Clear(); Bullets.Clear(); Drops.Clear(); Sparks.Clear(); Wave = 0; WaveTimer = 1.4f; RoomElapsed = 0; ContactCooldown = 1.5f;
        Flow = CurrentRoom.Kind is "workshop" or "research" ? GameFlow.RoomClear : GameFlow.Combat;
        FreeRepair = Clear;
        RefreshEnergy(true);
        if (CurrentRoom.Kind == "boss") { Spawn("boss", new(750, 240)); Wave = 1; }
        Changed();
    }
    public void Next(string route)
    {
        if (Flow != GameFlow.RoomClear || Room >= Math.Max(1, Definitions.Rooms.Length) - 1) return; Route = route; Room++; Overlay = GameOverlay.None; EnterRoom();
    }
    public void Finish(bool victory)
    {
        if (Flow == GameFlow.Result) return; Victory = victory;
        if (victory) { Meta.Wins++; Meta.Points += 40; Earned += 40; Save(); }
        Flow = GameFlow.Result; Overlay = GameOverlay.None; Firing = false; Bullets.Clear(); Sound(victory ? "collect" : "explode"); Changed();
    }
    public List<Station> Stations()
    {
        if (!InRun) return [new(new(430, 390), "组装工作台", "build", "b5f58b"), new(new(1050, 390), "载具科技", "tech", "8ebcf2"), new(new(430, 740), "被动终端", "passives", "c8a3ec"), new(new(1050, 740), "开始远征", "start", "edc78a")];
        if (!Clear) return [];
        List<Station> stations = [new(new(750, 125), "下一间", "leave", "b5f58b")];
        if (Functional) stations.Add(new(new(540, 500), "组装与维修", "build", "b5f58b"));
        if (CurrentRoom.Kind == "research") stations.Add(new(new(960, 500), "永久研究", "tech", "8ebcf2"));
        return stations;
    }
    public void Interact()
    {
        if (Panel != "") return;
        var station = Stations().FirstOrDefault(s => s.Position.DistanceTo(Position) < 125);
        if (station == null) { Toast("靠近设施或出口，按 F 交互"); return; }
        if (station.Action == "start") Start(); else Open(station.Action);
    }
    public void Purchase(string key, bool passive = false)
    {
        var defs = passive ? Definitions.Passives : Definitions.Techs; if (!defs.TryGetValue(key, out var d)) return;
        var levels = passive ? Meta.Passives : Meta.Tech; int level = levels[key], price = Rules.Cost(level);
        if (level >= d.Max || Meta.Points < price) return;
        Meta.Points -= price; levels[key]++; Save();
        if (!InRun) { Stats = RunStats.From(Meta); foreach (var b in Blocks) b.Hp = Rules.MaxHp(b, Stats); }
        Sound("click"); Changed();
    }
    public void Equip(string key)
    {
        if (InRun || !Meta.Passives.TryGetValue(key, out int level) || level == 0) return;
        if (Meta.Equipped.Contains(key)) Meta.Equipped.Remove(key);
        else if (Meta.Equipped.Count < 2) Meta.Equipped.Add(key);
        else { Toast("最多装配两个被动，请先卸下一个"); return; }
        Stats = RunStats.From(Meta); Save(); Changed();
    }
    public void Repair()
    {
        if (!Functional) return;
        int price = FreeRepair ? 0 : Rules.RepairCost(Stats); if (Scrap < price) { Toast("废料不足"); return; }
        Scrap -= price; FreeRepair = false; Rules.RepairAll(Blocks, Inventory, Wrecks, Stats); RefreshEnergy(); Sound("collect"); Toast("整修完成 · 堡垒已恢复");
    }
    public void Improve(string id)
    {
        if (!Functional) return; var b = Blocks.Concat(Inventory).FirstOrDefault(p => p.Id == id);
        if (b == null || b.Level >= 3) return;
        int price = 16 * b.Level; if (Scrap < price) { Toast("废料不足"); return; }
        Scrap -= price; Rules.Upgrade(b, Stats); Sound("click"); Changed();
    }
    public Vector2 WorldBlock(Block b) => Position + Rules.Local(b).Rotated(Angle);
    public void Hit(Block b, float amount)
    {
        amount = BloxDungoen.Energy.ApplyDefense(amount, b.Def.Defense);
        b.Hp -= amount; b.Flash = .12f; Shake = MathF.Max(Shake, 3); Sound("hit"); Particles(WorldBlock(b), b.Def.Color, 4);
        if (b.Hp > 0) return;
        if (b.Kind == "core") { Finish(false); return; }
        var position = WorldBlock(b); Blocks.Remove(b); Wrecks.Add(b); Particles(position, b.Def.Color, 20); Sound("explode");
        var links = Rules.Connected(Blocks);
        foreach (var lost in Blocks.Where(p => !links.Contains(p.Id)).ToArray())
        {
            Drops.Add(new() { Position = WorldBlock(lost), Kind = "module", Module = lost }); Blocks.Remove(lost);
        }
        Changed();
    }
    public void Spawn(string kind, Vector2 p)
    {
        float scaling = 1 + Room * .13f;
        var def = AssetDatabase.Monsters.FirstOrDefault(m => m.Id == kind);
        if (def != null)
        {
            float hp = 0, minX = 0, maxX = 0, minY = 0, maxY = 0;
            bool first = true;
            TurretAsset? turret = null;
            foreach (var part in def.Parts)
            {
                var split = part.Asset.Split(':', 2);
                if (split.Length != 2) continue;
                float partHp = 0; int size = 1;
                if (split[0] == "block" && Definitions.Modules.TryGetValue(split[1], out var block))
                { partHp = block.Hp; size = block.Size; }
                else if (split[0] == "turret" && Definitions.Modules.TryGetValue(split[1], out var gun))
                { partHp = gun.Hp; size = gun.Size; turret ??= AssetDatabase.Turrets.FirstOrDefault(t => t.Id == split[1]); }
                hp += partHp;
                if (first) { minX = part.X; maxX = part.X + size; minY = part.Y; maxY = part.Y + size; first = false; }
                else { minX = MathF.Min(minX, part.X); maxX = MathF.Max(maxX, part.X + size); minY = MathF.Min(minY, part.Y); maxY = MathF.Max(maxY, part.Y + size); }
            }
            hp *= def.HpScale * scaling;
            if (hp <= 1) hp = 30 * scaling;
            string behavior = string.IsNullOrWhiteSpace(def.Behavior) || def.Behavior == "{}" ? (turret != null ? "shooter" : "rush") : def.Behavior;
            float radius = MathF.Max(maxX - minX, maxY - minY) * 8f + 8;
            Enemies.Add(new()
            {
                Kind = def.Id,
                Def = def,
                Behavior = behavior,
                Position = p,
                Hp = hp,
                Max = hp,
                Radius = radius,
                Timer = 1 + Rand(),
                Speed = def.Speed,
                AttackDamage = turret?.Damage ?? 10,
                AttackInterval = turret == null ? 2.6f : MathF.Max(1.2f, turret.Interval * 5),
                ProjectileSpeed = turret?.ProjectileSpeed ?? 290,
                Spread = turret?.Spread ?? .16f,
                Pellets = turret?.Pellets ?? 1,
                ContactDamage = behavior == "boss" ? 28 : behavior == "heavy" ? 19 : 12
            });
            return;
        }
        // 没有对应的怪物资产就不生成：空白工程里怪物完全由 monsters.json 决定。
    }
    public void SpawnWave()
    {
        Wave++; int count = 4 + (int)(Room * .7f) + Wave;
        for (int i = 0; i < count; i++) { float a = i / (float)count * MathF.Tau + Rand() * .3f; Spawn(Room > 1 && i % 4 == 0 ? "heavy" : i % 3 == 0 ? "shooter" : "rush", new(750 + MathF.Cos(a) * 600, 500 + MathF.Sin(a) * 350)); }
        WaveTimer = Definitions.WaveDelay; Toast($"警戒波次 {Wave} / {Definitions.Waves}");
    }
    public void EnemyFire(Enemy e)
    {
        bool boss = e.Behavior == "boss";
        int count = boss ? e.Hp < e.Max / 2 ? 13 : 9 : Math.Max(1, e.Pellets);
        for (int i = 0; i < count; i++)
        {
            float a = e.Angle + (i - (count - 1) / 2f) * (boss ? .2f : count > 1 ? e.Spread * 2 / (count - 1) : 0);
            var dir = Vector2.Right.Rotated(a);
            Bullets.Add(new() { Position = e.Position + dir * (e.Radius + 4), Velocity = dir * e.ProjectileSpeed, Damage = e.AttackDamage, Life = 7, Hostile = true, Radius = boss ? 5 : 4, Color = "f4bb86" });
        }
    }
    public void Kill(Enemy e)
    {
        Kills++; bool boss = e.Behavior == "boss"; Shake = boss ? 14 : 5; Sound("explode"); Particles(e.Position, "eea18d", boss ? 60 : 20);
        Drops.Add(new() { Position = e.Position, Kind = "scrap", Value = e.Behavior == "heavy" ? 9 : 4 });
        if (Rand() < .45f) Drops.Add(new() { Position = e.Position + new Vector2(15, 0), Kind = "point", Value = 2 });
        if (Rand() < .1f) DropModule(e.Position - new Vector2(20, 0));
        var core = Blocks.First(b => b.Kind == "core"); core.Hp = MathF.Min(Rules.MaxHp(core, Stats), core.Hp + Stats.Passives["siphon"] * 2);
        if (boss) { foreach (var drop in Drops) Collect(drop); Drops.Clear(); Finish(true); }
        Changed();
    }
    public void DropModule(Vector2 position, bool gun = false)
    {
        var pool = Definitions.ModuleKinds
            .Where(k => Definitions.Modules.TryGetValue(k, out var def) && def.Size <= Stats.Size)
            .ToArray();
        if (pool.Length == 0) return;
        string kind = gun && Definitions.Modules.ContainsKey("gun") ? "gun" : pool[Random.Next(pool.Length)];
        float r = Rand(); int rarity = r < .05f + .015f * Stats.Luck ? 2 : r < .3f + .06f * Stats.Luck ? 1 : 0;
        Drops.Add(new() { Position = position, Kind = "module", Module = Rules.Create(kind, Stats, rarity: rarity) });
    }
    public void RoomCleared()
    {
        Flow = GameFlow.RoomClear; Bullets.Clear(); DropModule(new(700, 450), Room == 0); if (Route == "arms") DropModule(new(800, 450));
        Drops.Add(new() { Position = new(750, 500), Kind = "scrap", Value = 20 + Room * 4 });
        Drops.Add(new() { Position = new(750, 420), Kind = "point", Value = Route == "research" ? 14 : 8 });
        var locked = Definitions.ModuleKinds.Except(Meta.Blueprints).ToArray();
        if (locked.Length > 0 && (Room == 2 || Rand() < .3f)) Drops.Add(new() { Position = new(850, 480), Kind = "blueprint", Blueprint = locked[Random.Next(locked.Length)] });
        Toast("区域肃清 · 收集战利品，前往北侧出口");
    }
    public void Collect(Loot d)
    {
        switch (d.Kind)
        {
            case "module" when d.Module != null: if (!Blocks.Concat(Inventory).Any(b => b.Id == d.Module.Id)) { Inventory.Add(d.Module); Found++; } break;
            case "scrap": Scrap += (int)MathF.Round(d.Value * (1 + .15f * Stats.Passives["salvage"])); break;
            case "point": Meta.Points += d.Value; Earned += d.Value; Save(); break;
            case "blueprint":
                if (!Meta.Blueprints.Contains(d.Blueprint)) { Meta.Blueprints.Add(d.Blueprint); Toast("蓝图已永久解锁：" + Definitions.Modules[d.Blueprint].Name); }
                else { Meta.Points += 10; Earned += 10; }
                Save(); break;
        }
        Sound("collect"); Particles(d.Position, d.Kind == "point" ? "8ebcf2" : "b5f58b", 5); Changed();
    }
    public void Particles(Vector2 p, string color, int count)
    {
        for (int i = 0; i < count; i++) { float life = .2f + Rand() * .5f; Sparks.Add(new() { Position = p, Velocity = Vector2.Right.Rotated(Rand() * MathF.Tau) * (30 + Rand() * 180), Life = life, Max = life, Color = color, Size = 1 + Rand() * 3 }); }
        if (Sparks.Count > 450) Sparks.RemoveRange(0, Sparks.Count - 450);
    }
    public void Update(float dt)
    {
        MessageTime = MathF.Max(0, MessageTime - dt); if (Panel != "" || Flow == GameFlow.Menu) return;
        Shake = MathF.Max(0, Shake - 30 * dt);
        foreach (var p in Sparks) { p.Position += p.Velocity * dt; p.Velocity *= .96f; p.Life -= dt; }
        Sparks.RemoveAll(p => p.Life <= 0);
        if (!Exhausted) Position += Movement.LimitLength() * (205 + Blocks.Sum(b => b.Def.SpeedBonus)) * Stats.Speed * BloxDungoen.Energy.SpeedFactor(Blocks) * dt;
        if (Position.DistanceTo(Aim) > 12) Angle = Rules.Turn(Angle, (Aim - Position).Angle() + MathF.PI / 2, MathF.Tau * dt);
        float extent = 25; foreach (var b in Blocks) extent = MathF.Max(extent, Rules.Local(b).Length() + b.Def.Size * Definitions.Cell * .71f);
        Position = new(Math.Clamp(Position.X, extent + 35, 1465 - extent), Math.Clamp(Position.Y, extent + 35, 965 - extent));
        foreach (var b in Blocks) b.Flash = MathF.Max(0, b.Flash - dt);
        if (!InRun) return;
        EnergyPool = MathF.Min(EnergyMax, EnergyPool + BloxDungoen.Energy.Regen * dt);
        if (Exhausted && EnergyPool >= DemandEnergy) Exhausted = false;
        Elapsed += dt; RoomElapsed += dt; ContactCooldown -= dt;
        var core = Blocks.First(b => b.Kind == "core"); bool low = core.Hp < Rules.MaxHp(core, Stats) * .35f;
        if (FirePulse) { foreach (var b in Blocks) b.TriggerArmed = true; FirePulse = false; }
        foreach (var b in Blocks)
        {
            var d = b.Def;
            if (d.Damage <= 0) continue;

            if (b.ReloadTimer > 0)
            {
                b.ReloadTimer -= dt;
                if (b.ReloadTimer <= 0) { b.Rounds = Math.Max(1, d.Magazine); b.TriggerArmed = false; }
                continue;
            }

            b.Cooldown -= dt;

            if (d.Mode == AttackMode.Burst)
            {
                if (b.TriggerArmed) { b.TriggerArmed = false; b.BurstLeft = Math.Max(1, d.Magazine / 4); b.BurstTimer = 0; }
                if (b.BurstLeft <= 0) continue;
                b.BurstTimer -= dt;
                if (b.BurstTimer > 0) continue;
            }
            else
            {
                bool want = d.Mode == AttackMode.Semi ? b.TriggerArmed : Firing;
                if (!want || b.Cooldown > 0) continue;
            }

            if (b.Rounds <= 0) { b.ReloadTimer = Math.Max(.05f, d.Reload); b.TriggerArmed = false; continue; }
            if (Exhausted || EnergyPool < d.EnergyCost) continue;

            b.Cooldown = d.Interval;
            b.Rounds--;
            EnergyPool = MathF.Max(0, EnergyPool - d.EnergyCost);
            if (EnergyPool <= 0) Exhausted = true;
            if (d.Mode == AttackMode.Semi) b.TriggerArmed = false;
            if (d.Mode == AttackMode.Burst) { b.BurstLeft--; b.BurstTimer = .09f; }
            if (b.Rounds <= 0) b.ReloadTimer = Math.Max(.05f, d.Reload);

            Vector2 p = WorldBlock(b); float a = (Aim - p).Angle();
            for (int i = 0; i < d.Pellets; i++)
            {
                float spread = d.Pellets > 1
                    ? (i / (float)(d.Pellets - 1) - .5f) * 2 * d.Spread
                    : (Rand() - .5f) * 2 * d.Spread;
                Bullets.Add(new() { Position = p + Vector2.Right.Rotated(a) * 22, Velocity = Vector2.Right.Rotated(a + spread) * d.Speed, Damage = Rules.Damage(b, Stats, low), Life = d.ProjectileLife, Radius = d.ProjectileRadius, Color = d.Color });
            }
            Sound("shot");
        }
        if (!Clear && CurrentRoom.Kind == "battle")
        {
            WaveTimer -= dt; if (Wave < Definitions.Waves && WaveTimer <= 0) SpawnWave();
            if (Wave >= Definitions.Waves && Enemies.Count == 0) RoomCleared();
        }
        foreach (var e in Enemies)
        {
            e.Flash = MathF.Max(0, e.Flash - dt); Vector2 delta = Position - e.Position; float distance = MathF.Max(1, delta.Length()); bool boss = e.Behavior == "boss";
            if (e.Charge > 0) { e.Charge -= dt; e.Position += Vector2.Right.Rotated(e.Angle) * 420 * dt; }
            else if (e.Warn > 0)
            {
                e.Warn -= dt;
                if (e.Warn <= 0) { if (e.Behavior == "rush" || boss && e.Phase % 3 == 2) e.Charge = boss ? .85f : .45f; else EnemyFire(e); e.Timer = boss ? 1.45f : e.AttackInterval; }
            }
            else
            {
                e.Timer -= dt; float speed = e.Speed;
                float keep = e.Behavior == "rush" ? 45 : boss ? 340 : e.Behavior == "heavy" ? 260 : 300;
                if (distance > keep) e.Position += delta / distance * speed * dt;
                if (e.Timer <= 0) { e.Warn = boss ? 1 : .7f; e.Phase++; e.Angle = delta.Angle(); }
            }
            e.Position = new(Math.Clamp(e.Position.X, e.Radius + 38, 1462 - e.Radius), Math.Clamp(e.Position.Y, e.Radius + 38, 962 - e.Radius));
            if (distance < extent + e.Radius + 10 && ContactCooldown <= 0)
            {
                Block? nearest = null; float best = float.PositiveInfinity;
                foreach (var b in Blocks) { float d = WorldBlock(b).DistanceTo(e.Position); if (d < best && d < e.Radius + b.Def.Size * Definitions.Cell * .7f) { nearest = b; best = d; } }
                if (nearest != null) { Hit(nearest, e.ContactDamage); ContactCooldown = .6f; e.Position -= delta / distance * MathF.Max(8, e.Radius + 25 - best); if (Panel != "") return; }
            }
        }
        foreach (var bullet in Bullets)
        {
            Vector2 from = bullet.Position; bullet.Position += bullet.Velocity * dt; bullet.Life -= dt;
            if (bullet.Hostile)
            {
                Block? first = null; float nearest = float.PositiveInfinity;
                foreach (var b in Blocks) { float? t = Rules.SegmentBlock(from, bullet.Position, b, Position, Angle, bullet.Radius); if (t.HasValue && t.Value < nearest) { nearest = t.Value; first = b; } }
                if (first != null) { bullet.Life = 0; Hit(first, bullet.Damage); if (Panel != "") return; }
            }
            else
            {
                Enemy? first = null; float nearest = float.PositiveInfinity; Vector2 direction = bullet.Position - from;
                foreach (var e in Enemies)
                {
                    if (e.Hp <= 0) continue;
                    float t = Math.Clamp((e.Position - from).Dot(direction) / MathF.Max(.0001f, direction.LengthSquared()), 0, 1);
                    if ((from + direction * t).DistanceTo(e.Position) < e.Radius + bullet.Radius && t < nearest) { nearest = t; first = e; }
                }
                if (first != null) { first.Hp -= bullet.Damage; first.Flash = .09f; bullet.Life = 0; Particles(bullet.Position, "e7e6bc", 2); if (first.Hp <= 0) { Kill(first); if (Panel != "") return; } }
            }
        }
        Enemies.RemoveAll(e => e.Hp <= 0); Bullets.RemoveAll(b => b.Life <= 0 || b.Position.X < 20 || b.Position.X > 1480 || b.Position.Y < 20 || b.Position.Y > 980);
        if (Bullets.Count > 700) Bullets.RemoveRange(0, Bullets.Count - 700);
        for (int i = Drops.Count - 1; i >= 0; i--) { var d = Drops[i]; d.Age += dt; if (d.Age > .35f && d.Position.DistanceTo(Position) < 68) { Drops.RemoveAt(i); Collect(d); } }
    }
}
