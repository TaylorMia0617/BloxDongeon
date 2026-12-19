using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BloxDungoen.Assets;

public enum BlockType { Core, Engine, Energy, Armor, Plate }

public enum AttackMode { Auto, Semi, Burst }

/// <summary>方块资产：载具的结构、动力与能量。</summary>
public sealed class BlockAsset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Image { get; set; } = "";
    public BlockType Type { get; set; } = BlockType.Armor;
    public float Hp { get; set; } = 100;
    public float Weight { get; set; } = 10;
    public float Defense { get; set; }
    public int Size { get; set; } = 1;
    public string Color { get; set; } = "b5f58b";
    public string Glyph { get; set; } = "";
    /// <summary>核心能量供给，速度 = 基础速度 × 供给 / 需求。</summary>
    public float Supply { get; set; }
    /// <summary>引擎附加移速（px/s）。</summary>
    public float SpeedBonus { get; set; }
    /// <summary>能量块提供的额外供给。</summary>
    public float Efficiency { get; set; }
    /// <summary>引擎额外推高的能量需求。</summary>
    public float Demand { get; set; }
}

/// <summary>炮塔资产。</summary>
public sealed class TurretAsset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>底座图片，随车体旋转。</summary>
    public string Image { get; set; } = "";
    /// <summary>炮塔上层图片，只随瞄准方向旋转。</summary>
    public string HeadImage { get; set; } = "";
    public float Hp { get; set; } = 75;
    public float Weight { get; set; } = 6;
    public float Interval { get; set; } = .5f;
    public float Damage { get; set; } = 10;
    public AttackMode Mode { get; set; } = AttackMode.Auto;
    public int Magazine { get; set; } = 10;
    public float Reload { get; set; } = 1.5f;
    /// <summary>散布，弧度。单发随机 ±spread，多弹丸铺满 ±spread。</summary>
    public float Spread { get; set; } = .03f;
    /// <summary>每次发射消耗的能量。</summary>
    public float EnergyCost { get; set; } = .5f;
    public float ProjectileSpeed { get; set; } = 700;
    public float ProjectileLife { get; set; } = 1.6f;
    public float ProjectileRadius { get; set; } = 2.5f;
    public int Pellets { get; set; } = 1;
    public int Size { get; set; } = 1;
    public string Color { get; set; } = "b5f58b";
    public string Glyph { get; set; } = "炮";
}

/// <summary>怪物由方块与炮塔在 9×9 网格上拼装而成；行为树字段先留空。</summary>
public sealed class MonsterAsset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Image { get; set; } = "";
    public float HpScale { get; set; } = 1;
    public float Speed { get; set; } = 60;
    public float Weight { get; set; }
    public string Behavior { get; set; } = "{}";
    public List<MonsterPart> Parts { get; set; } = new();
}

/// <summary>怪物拼装的一块：asset 形如 block:core 或 turret:gun，(x, y) 是网格左上角。</summary>
public sealed class MonsterPart
{
    public string Asset { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class AssetFile<T>
{
    public int Version { get; set; } = 1;
    public List<T> Items { get; set; } = new();
}

public sealed class TechAsset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int Max { get; set; } = 3;
}

public sealed class RoomAsset
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "battle";
    public string Description { get; set; } = "";
}

public sealed class LayoutAsset
{
    public string Kind { get; set; } = "armor";
    public int X { get; set; }
    public int Y { get; set; }
}

/// <summary>战斗视野：跟随相机。Zoom = 1 表示整张地图铺满战场区域。</summary>
public sealed class ViewAsset
{
    public float Zoom { get; set; } = 2.2f;
    /// <summary>镜头朝准星方向偏移的比例，0 表示只跟车体。</summary>
    public float LookAhead { get; set; } = .18f;
}

public sealed class RulesAsset
{
    public List<string> DropPool { get; set; } = new();
    public List<LayoutAsset> StartingLayout { get; set; } = new();
    public ViewAsset View { get; set; } = new();
}

public static class AssetJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}
