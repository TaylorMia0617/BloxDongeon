using Godot;
using BloxDungoen.Assets;
namespace BloxDungoen;

public record ModuleDefinition(string Name, string Glyph, int Size, float Hp, string Color, float Damage = 0, float Interval = 0, float Speed = 0, int Pellets = 1)
{
    public string Id { get; init; } = "";
    /// <summary>"core" / "block" / "turret"。</summary>
    public string Kind { get; init; } = "block";
    public BlockType BlockType { get; init; } = BlockType.Armor;
    public float Weight { get; init; }
    public float Defense { get; init; }
    public string Image { get; init; } = "";
    /// <summary>炮塔上层贴图，随瞄准旋转；Image 是底座。</summary>
    public string HeadImage { get; init; } = "";
    public AttackMode Mode { get; init; } = AttackMode.Auto;
    public int Magazine { get; init; }
    public float Reload { get; init; }
    /// <summary>散布（弧度）。</summary>
    public float Spread { get; init; }
    public float EnergyCost { get; init; }
    public float ProjectileLife { get; init; } = 1.6f;
    public float ProjectileRadius { get; init; } = 2.5f;
    public float Supply { get; init; }
    public float SpeedBonus { get; init; }
    public float Efficiency { get; init; }
    public float Demand { get; init; }
}
public record ResearchDefinition(string Name, string Description, int Max = 3);
public record RoomDefinition(string Name, string Kind, string Description);

public static class Definitions
{
    public const int Cell = 30;
    public const int Waves = 4;
    public const float WaveDelay = 18;
    public static readonly Vector2 World = new(1500, 1000);
    public static Dictionary<string, ModuleDefinition> Modules
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.Modules; }
    }
    public static string[] ModuleKinds
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.DropPool; }
    }
    public static readonly string[] RarityNames = ["普通", "稀有", "史诗"];
    public static readonly string[] RarityColors = ["99aba0", "8cbffd", "d7a0ff"];
    public static Dictionary<string, ResearchDefinition> Techs
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.TechDefs; }
    }
    public static Dictionary<string, ResearchDefinition> Passives
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.PassiveDefs; }
    }
    public static RoomDefinition[] Rooms
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.RoomDefs; }
    }
    public static LayoutItem[] StartingLayout
    {
        get { AssetDatabase.EnsureLoaded(); return AssetDatabase.StartingLayout; }
    }
}
