using Godot;
using System.Text.Json;
using System.Text.RegularExpressions;
using GFileAccess = Godot.FileAccess;

namespace BloxDungoen.Assets;

/// <summary>
/// 资产库：读写 Assets/Data/*.json，校验后合成为运行时的模块定义。
/// 数据文件就是唯一来源：文件缺失或为空时得到空资产，游戏照样启动（空白工程）。
/// </summary>
public static class AssetDatabase
{
    public const string DataDir = "res://Assets/Data";
    public const string BlocksPath = DataDir + "/blocks.json";
    public const string TurretsPath = DataDir + "/turrets.json";
    public const string MonstersPath = DataDir + "/monsters.json";
    public const string TechsPath = DataDir + "/techs.json";
    public const string PassivesPath = DataDir + "/passives.json";
    public const string RoomsPath = DataDir + "/rooms.json";
    public const string RulesPath = DataDir + "/rules.json";

    public static List<BlockAsset> Blocks { get; } = new();
    public static List<TurretAsset> Turrets { get; } = new();
    public static List<MonsterAsset> Monsters { get; } = new();
    public static List<TechAsset> Techs { get; } = new();
    public static List<TechAsset> Passives { get; } = new();
    public static List<RoomAsset> Rooms { get; } = new();
    public static RulesAsset Rules { get; private set; } = new();

    public static Dictionary<string, ModuleDefinition> Modules { get; private set; } = new();
    public static Dictionary<string, ResearchDefinition> TechDefs { get; private set; } = new();
    public static Dictionary<string, ResearchDefinition> PassiveDefs { get; private set; } = new();
    public static RoomDefinition[] RoomDefs { get; private set; } = [];
    public static string[] DropPool { get; private set; } = [];
    public static LayoutItem[] StartingLayout { get; private set; } = [];

    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        Load();
    }

    public static void Load()
    {
        Blocks.Clear(); Turrets.Clear(); Monsters.Clear();
        Techs.Clear(); Passives.Clear(); Rooms.Clear();
        ReadFile(BlocksPath, Blocks);
        ReadFile(TurretsPath, Turrets);
        ReadFile(MonstersPath, Monsters);
        ReadFile(TechsPath, Techs);
        ReadFile(PassivesPath, Passives);
        ReadFile(RoomsPath, Rooms);
        Rules = ReadObject(RulesPath, new RulesAsset());
        BuildModules();
        BuildContent();
        _loaded = true;
    }

    private static T ReadObject<T>(string path, T fallback) where T : class
    {
        try
        {
            using var file = GFileAccess.Open(path, GFileAccess.ModeFlags.Read);
            if (file == null) return fallback;
            return JsonSerializer.Deserialize<T>(file.GetAsText(), AssetJson.Options) ?? fallback;
        }
        catch (Exception e)
        {
            GD.PushError($"配置文件解析失败：{path}\n{e.Message}\n已按空数据处理。");
            return fallback;
        }
    }

    private static void ReadFile<T>(string path, List<T> target)
    {
        try
        {
            using var file = GFileAccess.Open(path, GFileAccess.ModeFlags.Read);
            if (file == null) return;
            var parsed = JsonSerializer.Deserialize<AssetFile<T>>(file.GetAsText(), AssetJson.Options);
            if (parsed?.Items == null) { GD.PushWarning($"资产文件缺少 items：{path}，按空数据处理。"); return; }
            target.AddRange(parsed.Items);
        }
        catch (Exception e)
        {
            target.Clear();
            GD.PushError($"资产文件解析失败：{path}\n{e.Message}\n已按空数据处理。");
        }
    }

    public static void BuildModules()
    {
        var modules = new Dictionary<string, ModuleDefinition>();
        foreach (var b in Blocks)
        {
            modules[b.Id] = new ModuleDefinition(b.Name, b.Glyph, b.Size, b.Hp, b.Color)
            {
                Id = b.Id,
                Kind = b.Type == BlockType.Core ? "core" : "block",
                BlockType = b.Type,
                Weight = b.Weight,
                Defense = b.Defense,
                Image = b.Image,
                Supply = b.Supply,
                SpeedBonus = b.SpeedBonus,
                Efficiency = b.Efficiency,
                Demand = b.Demand
            };
        }
        foreach (var t in Turrets)
        {
            modules[t.Id] = new ModuleDefinition(t.Name, t.Glyph, t.Size, t.Hp, t.Color, t.Damage, t.Interval, t.ProjectileSpeed, t.Pellets)
            {
                Id = t.Id,
                Kind = "turret",
                Weight = t.Weight,
                Image = t.Image,
                HeadImage = t.HeadImage,
                Mode = t.Mode,
                Magazine = t.Magazine,
                Reload = t.Reload,
                Spread = t.Spread,
                EnergyCost = t.EnergyCost,
                ProjectileLife = t.ProjectileLife,
                ProjectileRadius = t.ProjectileRadius
            };
        }
        Modules = modules;
    }

    public static void BuildContent()
    {
        TechDefs = Techs.ToDictionary(t => t.Id, t => new ResearchDefinition(t.Name, t.Description, Math.Max(1, t.Max)));
        PassiveDefs = Passives.ToDictionary(p => p.Id, p => new ResearchDefinition(p.Name, p.Description, Math.Max(1, p.Max)));
        RoomDefs = Rooms.Select(r => new RoomDefinition(r.Name, r.Kind, r.Description)).ToArray();
        DropPool = Rules.DropPool.ToArray();
        StartingLayout = Rules.StartingLayout.Select(l => new LayoutItem(l.Kind, l.X, l.Y)).ToArray();
    }

    /// <summary>返回全部校验错误；空列表表示可以保存 / 加载。空工程（没有资产）是合法状态。</summary>
    public static List<string> Validate()
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var idPattern = new Regex("^[a-z][a-z0-9_-]*$");

        void CheckId(string id, string what)
        {
            if (string.IsNullOrWhiteSpace(id)) { errors.Add($"{what}：id 不能为空"); return; }
            if (!idPattern.IsMatch(id)) errors.Add($"{what}：id \"{id}\" 只能用小写字母、数字、_ 或 -，且以字母开头");
            if (!ids.Add(id)) errors.Add($"{what}：id \"{id}\" 与其它资产重复");
        }

        foreach (var b in Blocks)
        {
            CheckId(b.Id, "方块");
            if (string.IsNullOrWhiteSpace(b.Name)) errors.Add($"方块 {b.Id}：名称不能为空");
            if (b.Hp <= 0) errors.Add($"方块 {b.Id}：生命必须大于 0");
            if (b.Weight < 0) errors.Add($"方块 {b.Id}：重量不能为负");
            if (b.Defense < 0) errors.Add($"方块 {b.Id}：防御不能为负");
            if (b.Size is < 1 or > 2) errors.Add($"方块 {b.Id}：尺寸只能是 1 或 2");
            if (b.Type == BlockType.Core && b.Supply <= 0) errors.Add($"方块 {b.Id}：核心的能量供给必须大于 0");
            if (b.Type == BlockType.Energy && b.Efficiency <= 0) errors.Add($"方块 {b.Id}：能量块必须提供正能量增效");
            if (b.Type == BlockType.Engine && b.SpeedBonus <= 0) errors.Add($"方块 {b.Id}：引擎的移速加成必须大于 0");
        }

        foreach (var t in Turrets)
        {
            CheckId(t.Id, "炮塔");
            if (string.IsNullOrWhiteSpace(t.Name)) errors.Add($"炮塔 {t.Id}：名称不能为空");
            if (t.Hp <= 0) errors.Add($"炮塔 {t.Id}：生命必须大于 0");
            if (t.Weight < 0) errors.Add($"炮塔 {t.Id}：重量不能为负");
            if (t.Interval <= 0) errors.Add($"炮塔 {t.Id}：攻击间隔必须大于 0");
            if (t.Damage <= 0) errors.Add($"炮塔 {t.Id}：攻击必须大于 0");
            if (t.Magazine < 1) errors.Add($"炮塔 {t.Id}：弹夹量至少为 1");
            if (t.Reload < 0) errors.Add($"炮塔 {t.Id}：装填时间不能为负");
            if (t.Spread < 0) errors.Add($"炮塔 {t.Id}：散布不能为负");
            if (t.EnergyCost < 0) errors.Add($"炮塔 {t.Id}：发射能量消耗不能为负");
            if (t.Pellets < 1) errors.Add($"炮塔 {t.Id}：弹丸数至少为 1");
            if (t.ProjectileSpeed <= 0) errors.Add($"炮塔 {t.Id}：弹速必须大于 0");
            if (t.Size is < 1 or > 2) errors.Add($"炮塔 {t.Id}：尺寸只能是 1 或 2");
        }

        var turretIds = Turrets.Select(t => t.Id).ToHashSet();
        var blockIds = Blocks.Select(b => b.Id).ToHashSet();
        int SizeOf(string asset)
        {
            var split = asset.Split(':', 2);
            if (split.Length != 2) return 0;
            if (split[0] == "block") return Blocks.FirstOrDefault(b => b.Id == split[1])?.Size ?? 0;
            if (split[0] == "turret") return Turrets.FirstOrDefault(t => t.Id == split[1])?.Size ?? 0;
            return 0;
        }
        foreach (var m in Monsters)
        {
            CheckId(m.Id, "怪物");
            if (string.IsNullOrWhiteSpace(m.Name)) errors.Add($"怪物 {m.Id}：名称不能为空");
            if (m.HpScale <= 0) errors.Add($"怪物 {m.Id}：生命倍率必须大于 0");
            if (m.Speed < 0) errors.Add($"怪物 {m.Id}：移速不能为负");
            if (m.Parts.Count == 0) { errors.Add($"怪物 {m.Id}：至少要有一个核心"); continue; }
            if (!m.Parts.Any(p => p.Asset == "block:core" && p.X == 0 && p.Y == 0))
                errors.Add($"怪物 {m.Id}：核心必须放在中心 (0, 0)");

            var occupied = new Dictionary<(int X, int Y), MonsterPart>();
            bool layoutOk = true;
            foreach (var part in m.Parts)
            {
                var split = part.Asset.Split(':', 2);
                if (split.Length != 2 || split[0] is not ("block" or "turret"))
                {
                    errors.Add($"怪物 {m.Id}：部件 \"{part.Asset}\" 格式应为 block:id 或 turret:id");
                    layoutOk = false;
                    continue;
                }
                if (split[0] == "block" && !blockIds.Contains(split[1])) { errors.Add($"怪物 {m.Id}：引用了不存在的方块 \"{split[1]}\""); layoutOk = false; continue; }
                if (split[0] == "turret" && !turretIds.Contains(split[1])) { errors.Add($"怪物 {m.Id}：引用了不存在的炮塔 \"{split[1]}\""); layoutOk = false; continue; }
                int size = SizeOf(part.Asset);
                if (size <= 0) { errors.Add($"怪物 {m.Id}：无法确定 \"{part.Asset}\" 的尺寸"); layoutOk = false; continue; }
                if (part.X < -4 || part.Y < -4 || part.X + size - 1 > 4 || part.Y + size - 1 > 4)
                {
                    errors.Add($"怪物 {m.Id}：{part.Asset} 超出 9×9 网格");
                    layoutOk = false;
                    continue;
                }
                for (int dx = 0; dx < size; dx++)
                for (int dy = 0; dy < size; dy++)
                {
                    var cell = (part.X + dx, part.Y + dy);
                    if (!occupied.TryAdd(cell, part))
                    {
                        errors.Add($"怪物 {m.Id}：{part.Asset} 与其它部件在 ({cell.Item1}, {cell.Item2}) 重叠");
                        layoutOk = false;
                    }
                }
            }
            if (!layoutOk) continue;

            var linked = new HashSet<MonsterPart>();
            var queue = new Queue<MonsterPart>();
            var corePart = m.Parts.First(p => p.Asset == "block:core");
            linked.Add(corePart); queue.Enqueue(corePart);
            (int DX, int DY)[] dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                int size = SizeOf(current.Asset);
                for (int dx = 0; dx < size; dx++)
                for (int dy = 0; dy < size; dy++)
                {
                    int cellX = current.X + dx, cellY = current.Y + dy;
                    foreach (var (ddx, ddy) in dirs)
                    {
                        if (!occupied.TryGetValue((cellX + ddx, cellY + ddy), out var next) || linked.Contains(next)) continue;
                        linked.Add(next); queue.Enqueue(next);
                    }
                }
            }
            if (linked.Count != m.Parts.Count) errors.Add($"怪物 {m.Id}：所有部件必须边相邻连接到核心");
        }

        var moduleIds = Blocks.Select(b => b.Id).Concat(Turrets.Select(t => t.Id)).ToHashSet();

        var techIds = new HashSet<string>();
        foreach (var tech in Techs)
        {
            if (string.IsNullOrWhiteSpace(tech.Id)) errors.Add("科技：id 不能为空");
            else if (!techIds.Add(tech.Id)) errors.Add($"科技 {tech.Id}：id 重复");
            if (string.IsNullOrWhiteSpace(tech.Name)) errors.Add($"科技 {tech.Id}：名称不能为空");
            if (tech.Max < 1) errors.Add($"科技 {tech.Id}：最大等级至少为 1");
        }

        var passiveIds = new HashSet<string>();
        foreach (var passive in Passives)
        {
            if (string.IsNullOrWhiteSpace(passive.Id)) errors.Add("被动：id 不能为空");
            else if (!passiveIds.Add(passive.Id)) errors.Add($"被动 {passive.Id}：id 重复");
            if (string.IsNullOrWhiteSpace(passive.Name)) errors.Add($"被动 {passive.Id}：名称不能为空");
            if (passive.Max < 1) errors.Add($"被动 {passive.Id}：最大等级至少为 1");
        }

        foreach (var room in Rooms)
        {
            if (string.IsNullOrWhiteSpace(room.Name)) errors.Add("房间：名称不能为空");
            if (room.Kind is not ("battle" or "workshop" or "research" or "boss")) errors.Add($"房间 {room.Name}：类型只能是 battle / workshop / research / boss");
        }

        foreach (var id in Rules.DropPool)
            if (!moduleIds.Contains(id)) errors.Add($"掉落池：模块 \"{id}\" 不存在");
        foreach (var item in Rules.StartingLayout)
        {
            if (!moduleIds.Contains(item.Kind)) errors.Add($"初始布局：模块 \"{item.Kind}\" 不存在");
            if (item.Kind == "core") errors.Add("初始布局：核心由代码自动添加，不要写进 startingLayout");
        }

        return errors;
    }

    /// <summary>写入七个 JSON 文件；校验失败时不写。</summary>
    public static bool Save(out List<string> errors)
    {
        errors = Validate();
        if (errors.Count > 0) return false;
        var dir = ProjectSettings.GlobalizePath(DataDir);
        Directory.CreateDirectory(dir);
        WriteFile(BlocksPath, new AssetFile<BlockAsset> { Items = Blocks });
        WriteFile(TurretsPath, new AssetFile<TurretAsset> { Items = Turrets });
        WriteFile(MonstersPath, new AssetFile<MonsterAsset> { Items = Monsters });
        WriteFile(TechsPath, new AssetFile<TechAsset> { Items = Techs });
        WriteFile(PassivesPath, new AssetFile<TechAsset> { Items = Passives });
        WriteFile(RoomsPath, new AssetFile<RoomAsset> { Items = Rooms });
        WriteObject(RulesPath, Rules);
        BuildModules();
        BuildContent();
        return true;
    }

    private static void WriteFile<T>(string path, AssetFile<T> data)
    {
        WriteObject(path, data);
    }

    private static void WriteObject<T>(string path, T data)
    {
        using var file = GFileAccess.Open(path, GFileAccess.ModeFlags.Write);
        if (file == null) throw new IOException($"无法写入 {path}：{GFileAccess.GetOpenError()}");
        file.StoreString(JsonSerializer.Serialize(data, AssetJson.Options) + "\n");
    }
}
