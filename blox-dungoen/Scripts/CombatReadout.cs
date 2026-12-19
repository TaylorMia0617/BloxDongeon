namespace BloxDungoen;

/// <summary>单门炮塔的显示数据：每发耗能、射速、理论伤害与弹夹。</summary>
public readonly record struct GunReadout(string Name, int Level, int Rarity, float Cost, float Rate, float Damage, float Dps, int Magazine);

/// <summary>
/// 战斗界面的只读数值快照：总生命、武器、能量与机动。
/// 派生公式集中在这里，HUD 只负责显示，自检和组装预览也读同一份数据。
/// </summary>
public sealed class CombatReadout
{
    public int Weapons, Modules, ModuleLimit, Capacity, CapacityLimit;
    public float Hp, MaxHp, CoreHp, CoreMax;
    public float Pool, Cap, Supply, Demand, WeightLoad, EngineLoad, Regen = Energy.Regen;
    public float BaseSpeed, SpeedBonus, TechSpeed, SupplyFactor, Speed;
    public float SalvoCost, SalvoRate, SalvoDps, SalvosLeft;
    public bool Exhausted;
    public readonly List<GunReadout> Guns = [];

    public float SupplyRatio => Demand <= 0 ? 1 : Supply / Demand;
    public float SalvoShotsFullPool => SalvoCost <= 0 ? 0 : Cap / SalvoCost;

    public static CombatReadout From(GameModel game) => From(game.Blocks, game.Stats, game.EnergyPool, game.Exhausted);

    /// <summary>也能直接喂组装草稿：_draft 还没应用时同样能预览供给、需求与速度。</summary>
    public static CombatReadout From(IReadOnlyList<Block> blocks, RunStats stats, float pool = 0, bool exhausted = false)
    {
        var core = blocks.FirstOrDefault(b => b.Kind == "core");
        var readout = new CombatReadout
        {
            Exhausted = exhausted,
            Pool = pool,
            Supply = Energy.Supply(blocks),
            Demand = Energy.Demand(blocks),
            TechSpeed = stats.Speed,
            ModuleLimit = stats.Count,
            CapacityLimit = stats.Capacity,
            Capacity = Rules.Capacity(blocks),
            CoreHp = MathF.Max(0, core?.Hp ?? 0),
            CoreMax = core == null ? 0 : Rules.MaxHp(core, stats)
        };
        readout.Cap = MathF.Max(1, readout.Supply * Energy.PoolFactor);

        bool low = readout.CoreMax > 0 && readout.CoreHp < readout.CoreMax * .35f;
        foreach (var b in blocks)
        {
            readout.MaxHp += Rules.MaxHp(b, stats);
            readout.Hp += MathF.Max(0, b.Hp);
            readout.SpeedBonus += b.Def.SpeedBonus;
            if (b.Kind != "core") readout.Modules++;
            if (b.Def.Damage <= 0) continue;

            float interval = MathF.Max(.01f, b.Def.Interval);
            float damage = Rules.Damage(b, stats, low);
            readout.Weapons++;
            readout.Guns.Add(new GunReadout(b.Def.Name, b.Level, b.Rarity, b.Def.EnergyCost, 1f / interval, damage, damage * b.Def.Pellets / interval, b.Def.Magazine));
        }

        readout.WeightLoad = blocks.Where(b => b.Kind != "core").Sum(b => b.Def.Weight * Energy.WeightDemand);
        readout.EngineLoad = blocks.Where(b => b.Kind != "core").Sum(b => b.Def.Demand);
        readout.BaseSpeed = 205 + readout.SpeedBonus;
        readout.SupplyFactor = Energy.SpeedFactor(blocks);
        readout.Speed = readout.BaseSpeed * readout.TechSpeed * readout.SupplyFactor;
        foreach (var gun in readout.Guns)
        {
            readout.SalvoCost += gun.Cost;
            readout.SalvoRate += gun.Cost * gun.Rate;
            readout.SalvoDps += gun.Dps;
        }
        readout.SalvosLeft = readout.SalvoCost <= 0 ? 0 : readout.Pool / readout.SalvoCost;
        return readout;
    }
}
