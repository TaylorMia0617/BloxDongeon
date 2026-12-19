using Godot;

namespace BloxDungoen.Ui;

/// <summary>
/// 战斗 HUD 的单张卡片（能量 / 结构 / 火力 / 机动）。由 ui.json 的 card_* 元素放置，
/// 只画图不接收鼠标：悬停靠轮询指针位置，所以不会挡住射击。
/// </summary>
public partial class HudCard : Control
{
    public GameModel Game = null!;
    public Font UiFont = null!;
    /// <summary>card_energy / card_structure / card_weapons / card_mobility。</summary>
    public string Kind = "card_energy";
    /// <summary>截图验收用：强制展开明细。</summary>
    public bool ForceOpen;

    private static readonly string[] Tags = ["ENERGY", "STRUCTURE", "WEAPONS", "MOBILITY", "VEHICLE", "RELOAD"];
    private static readonly string[] Titles = ["能量", "结构", "火力", "机动", "载具状态", "火炮装填"];
    private static readonly string[] Kinds = ["card_energy", "card_structure", "card_weapons", "card_mobility", "card_vehicle", "card_reload"];
    private static readonly Color[] Accents =
    [
        ArenaView.C("8cbffd"),
        ArenaView.C("b5f58b"),
        ArenaView.C("edc78a"),
        ArenaView.C("8ed6c8"),
        ArenaView.C("b5f58b"),
        ArenaView.C("edc78a")
    ];
    private static readonly Color CardFill = ArenaView.C("0b140e", .9f);
    private static readonly Color CardFillHot = ArenaView.C("12200f", .95f);
    private static readonly Color CardEdge = ArenaView.C("3c4e37");
    private static readonly Color CardEdgeHot = ArenaView.C("c9dcae");
    private static readonly Color Ink = ArenaView.C("d7dfd0");
    private static readonly Color Dim = ArenaView.C("8d9f83");
    private static readonly Color Faint = ArenaView.C("5f705b");
    private static readonly Color Warn = ArenaView.C("e5947b");
    private static readonly Color TooltipFill = ArenaView.C("0e1a12", .97f);

    private CombatReadout? _readout;
    private bool _open;

    /// <summary>当前是否展开明细（截图验收用来确认真实悬停生效）。</summary>
    public bool Open => _open;

    public static bool IsCard(string kind) => Kinds.Contains(kind);

    public int Slot => Math.Max(0, Array.IndexOf(Kinds, Kind));

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ClipContents = false;
    }

    public override void _Process(double delta)
    {
        var game = Game;
        bool shown = game != null && game.InRun && game.Panel == "" && game.Blocks.Count > 0;
        if (Visible != shown) Visible = shown;
        if (!shown) { _open = false; return; }
        _readout = CombatReadout.From(game!);
        _open = ForceOpen || new Rect2(Vector2.Zero, Size).Grow(2).HasPoint(GetLocalMousePosition());
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Game == null || _readout == null || Size.X < 60 || Size.Y < 40) return;
        DrawCard(_readout);
        if (_open) DrawDetail(_readout);
    }

    private void DrawCard(CombatReadout r)
    {
        if (Slot == 4) { DrawVehicle(r); return; }
        if (Slot == 5) { DrawReload(r); return; }
        var box = new Rect2(Vector2.Zero, Size);
        var accent = Accents[Slot];
        bool hot = _open;
        if (hot) accent = accent.Lightened(.25f);

        DrawRect(box, hot ? CardFillHot : CardFill);
        DrawRect(box, hot ? CardEdgeHot : CardEdge, false, hot ? 1.5f : 1f);
        if (hot) DrawRect(new Rect2(0, 0, 3, Size.Y), accent);

        DrawString(UiFont, new Vector2(12, 17), Titles[Slot], fontSize: 11, modulate: accent);
        DrawString(UiFont, new Vector2(Size.X - 12 - Width(Tags[Slot], 9), 17), Tags[Slot], fontSize: 9, modulate: hot ? CardEdgeHot : Faint);

        var (value, detail) = Slot switch
        {
            0 => ($"{MathF.Ceiling(r.Pool)} / {MathF.Ceiling(r.Cap)}", $"供给 {r.Supply:0.#} · 需求 {r.Demand:0.#}"),
            1 => ($"{MathF.Ceiling(r.Hp)} / {MathF.Ceiling(r.MaxHp)}", $"模块 {r.Modules}/{r.ModuleLimit} · 容量 {r.Capacity}/{r.CapacityLimit}"),
            2 => ($"{r.Weapons} 门", $"齐射 {r.SalvoCost:0.#} · {r.SalvoDps:0} DPS"),
            _ => ($"{r.Speed:0}", $"阈值 {r.Demand:0.#} · 供给 {r.SupplyRatio * 100:0}%")
        };
        if (Slot == 0 && r.Exhausted) detail = "能量耗尽 · 停驶装填";
        DrawString(UiFont, new Vector2(12, 43), value, fontSize: 21, modulate: Slot == 0 && r.Exhausted ? Warn : Ink);

        var bar = new Rect2(12, 52, Size.X - 24, 5);
        DrawRect(bar, ArenaView.C("050b07", .9f));
        if (Slot == 2) DrawPips(bar, r);
        else
        {
            float ratio = Slot switch
            {
                0 => r.Pool / r.Cap,
                1 => r.MaxHp > 0 ? r.Hp / r.MaxHp : 0,
                _ => r.SupplyFactor / Energy.SpeedCap
            };
            DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(ratio, 0, 1), bar.Size.Y)), Slot == 0 && r.Exhausted ? Warn : accent);
            if (Slot == 3) DrawRect(new Rect2(bar.Position.X + bar.Size.X * (Energy.SpeedFloor / Energy.SpeedCap), bar.Position.Y - 1, 1, bar.Size.Y + 2), Faint);
        }

        DrawString(UiFont, new Vector2(12, 71), detail, fontSize: 10, modulate: Dim);
    }

    /// <summary>火力条换成炮塔格：每门一格，颜色取稀有度，溢出显示 +N。</summary>
    private void DrawPips(Rect2 bar, CombatReadout r)
    {
        const int slots = 10;
        float cell = bar.Size.X / slots;
        for (int i = 0; i < Math.Min(r.Guns.Count, slots); i++)
            DrawRect(new Rect2(bar.Position.X + i * cell + 1, bar.Position.Y - 1, cell - 2, bar.Size.Y + 2), ArenaView.C(Definitions.RarityColors[Math.Clamp(r.Guns[i].Rarity, 0, 2)]));
        if (r.Guns.Count > slots)
            DrawString(UiFont, new Vector2(bar.Position.X + bar.Size.X - 22, bar.Position.Y - 2), $"+{r.Guns.Count - slots}", fontSize: 9, modulate: Dim);
    }

    private void DrawDetail(CombatReadout r)
    {
        var rows = new List<(string Left, string Right, Color Color)>();
        switch (Slot)
        {
            case 0: EnergyRows(rows, r); break;
            case 1: StructureRows(rows, r); break;
            case 2: WeaponRows(rows, r); break;
            case 4: VehicleRows(rows, r); break;
            case 5: ReloadRows(rows, r); break;
            default: MobilityRows(rows, r); break;
        }

        const float width = 300, rowHeight = 17;
        float height = 38 + rows.Count * rowHeight + 6;
        float pageWidth = (GetParent() as Control)?.Size.X ?? 1440;
        float x = Math.Clamp(0, 8 - Position.X, MathF.Max(8 - Position.X, pageWidth - width - 8 - Position.X));
        float y = MathF.Max(8 - Position.Y, -height - 10);
        var rect = new Rect2(x, y, width, height);
        var accent = Accents[Slot];

        DrawRect(rect, ArenaView.C("050a06", .9f));
        DrawRect(new Rect2(x, y, 2, height), accent);

        DrawString(UiFont, new Vector2(x + 12, y + 18), Titles[Slot] + "明细", fontSize: 11, modulate: Ink);
        DrawString(UiFont, new Vector2(x + width - 12 - Width(Tags[Slot], 9), y + 17), Tags[Slot], fontSize: 9, modulate: Faint);
        DrawRect(new Rect2(x + 12, y + 26, width - 24, 1), ArenaView.C("243121"));

        float top = y + 42;
        for (int i = 0; i < rows.Count; i++)
        {
            var (left, right, color) = rows[i];
            float baseline = top + i * rowHeight;
            if (left.Length == 0 && right.Length == 0) { DrawRect(new Rect2(x + 12, baseline - 6, width - 24, 1), ArenaView.C("243121")); continue; }
            if (color == default) color = Dim;
            DrawString(UiFont, new Vector2(x + 12, baseline), left, fontSize: 11, modulate: Dim);
            if (right.Length > 0)
                DrawString(UiFont, new Vector2(x + width - 12 - Width(right, 11), baseline), right, fontSize: 11, modulate: color);
        }
    }

    private void EnergyRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("能量上限", $"{r.Cap:0}  ·  供给 {r.Supply:0.#} × {Energy.PoolFactor:0}", Ink));
        rows.Add(($"当前能量{(r.Exhausted ? " · 耗尽" : "")}", $"{r.Pool:0.#} / {r.Cap:0}", r.Exhausted ? Warn : Ink));
        rows.Add(("恢复速度", $"+{r.Regen:0.0} / 秒", Ink));
        rows.Add(("", "", default));
        rows.Add(("移动所需能量", $"{r.Demand:0.#}", Accents[3]));
        rows.Add(("移动速度", $"{r.Speed:0} / 秒", Accents[3]));
        rows.Add(("基础 · 重量 · 引擎", $"{Energy.BaseDemand:0} · {r.WeightLoad:0.#} · {r.EngineLoad:0.#}", Dim));
        rows.Add(("供给率", $"{r.SupplyRatio * 100:0}%  (上限 {Energy.SpeedCap * 100:0}%)", r.SupplyRatio < 1 ? Warn : Ink));
        rows.Add(("", "", default));
        rows.Add(("攻击所需能量 · 齐射", $"{r.SalvoCost:0.#}", Accents[2]));
        rows.Add(("持续射击消耗", $"{r.SalvoRate:0.0} / 秒", Accents[2]));
        rows.Add(("满池可齐射", $"{r.SalvoShotsFullPool:0} 次", Ink));
        rows.Add(("当前可齐射", $"{r.SalvosLeft:0} 次", Ink));
    }

    private void StructureRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("总生命值", $"{MathF.Ceiling(r.Hp)} / {MathF.Ceiling(r.MaxHp)}", r.Hp < r.MaxHp * .35f ? Warn : Ink));
        rows.Add(("核心", $"{MathF.Ceiling(r.CoreHp)} / {MathF.Ceiling(r.CoreMax)}", r.CoreHp < r.CoreMax * .35f ? Warn : Accents[1]));
        rows.Add(("模块", $"{r.Modules} / {r.ModuleLimit} 个", Dim));
        rows.Add(("容量", $"{r.Capacity} / {r.CapacityLimit}", Dim));
        rows.Add(("", "", default));
        foreach (var b in Game.Blocks.OrderBy(b => b.Hp / MathF.Max(1, Rules.MaxHp(b, Game.Stats))).Take(6))
        {
            float max = Rules.MaxHp(b, Game.Stats), ratio = MathF.Max(0, b.Hp) / max;
            rows.Add(($"{b.Def.Name} Lv.{b.Level}", $"{MathF.Ceiling(MathF.Max(0, b.Hp))} / {MathF.Ceiling(max)}", ratio < .35f ? Warn : Dim));
        }
        if (Game.Wrecks.Count > 0) rows.Add(("已脱落", $"{Game.Wrecks.Count} 件待回收", Faint));
    }

    private void WeaponRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("总武器数量", $"{r.Weapons} 门", Accents[2]));
        rows.Add(("理论总 DPS", $"{r.SalvoDps:0}", Ink));
        rows.Add(("齐射耗能", $"{r.SalvoCost:0.#}", Ink));
        rows.Add(("", "", default));
        if (r.Guns.Count == 0) rows.Add(("尚未安装炮塔", "", Faint));
        foreach (var gun in r.Guns.Take(7))
            rows.Add(($"{gun.Name} Lv.{gun.Level}", $"{gun.Cost:0.#}/发 · {gun.Rate:0.0}/秒 · {gun.Dps:0} DPS", ArenaView.C(Definitions.RarityColors[Math.Clamp(gun.Rarity, 0, 2)])));
        if (r.Guns.Count > 7) rows.Add(($"另有 {r.Guns.Count - 7} 门", "", Faint));
        rows.Add(("", "", default));
        rows.Add(("满池可齐射", $"{r.SalvoShotsFullPool:0} 次", Ink));
        rows.Add(("当前可齐射", $"{r.SalvosLeft:0} 次", Ink));
        rows.Add(("持续射击", $"{r.SalvoRate:0.0} / 秒  (恢复 {r.Regen:0.0}/秒)", r.SalvoRate > r.Regen ? Warn : Dim));
    }

    private void MobilityRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("实际速度", $"{r.Speed:0} / 秒", r.Exhausted ? Warn : Accents[3]));
        rows.Add(("基础速度", $"{r.BaseSpeed:0}", Dim));
        rows.Add(("引擎加成", $"+{r.SpeedBonus:0}", Dim));
        rows.Add(("科技倍率", $"×{r.TechSpeed:0.00}", Dim));
        rows.Add(("能量供给倍率", $"×{r.SupplyFactor:0.00}", r.SupplyFactor < 1 ? Warn : Ink));
        rows.Add(("", "", default));
        rows.Add(("移动所需能量", $"{r.Demand:0.#}", Accents[0]));
        rows.Add(("当前状态", r.Exhausted ? "能量耗尽 · 停驶" : r.Pool >= r.Demand ? "可移动" : "低于阈值 · 停驶", r.Exhausted || r.Pool < r.Demand ? Warn : Ink));
        if (r.Pool >= r.Demand) rows.Add(("能量余量", $"{r.Pool - r.Demand:0.#}", Dim));
        else rows.Add(("补给后恢复", $"需 {r.Demand - r.Pool:0.#} 点", Dim));
    }

    // ---------- 无边框贴边面板：左下角载具状态 / 右侧竖排弹药 ----------

    private void DrawVehicle(CombatReadout r)
    {
        var accent = _open ? Accents[Slot].Lightened(.25f) : Accents[Slot];
        float ratio = r.MaxHp > 0 ? Math.Clamp(r.Hp / r.MaxHp, 0, 1) : 0;
        var hpColor = r.Hp < r.MaxHp * .35f ? Warn : Ink;

        DrawString(UiFont, new Vector2(0, 11), "结构", fontSize: 9, modulate: _open ? accent : Faint);
        DrawString(UiFont, new Vector2(0, 38), $"{MathF.Ceiling(r.Hp)} / {MathF.Ceiling(r.MaxHp)}", fontSize: 21, modulate: hpColor);
        var bar = new Rect2(0, 45, Size.X - 6, 4);
        DrawRect(bar, ArenaView.C("050b07", .85f));
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * ratio, bar.Size.Y)), r.Hp < r.MaxHp * .35f ? Warn : accent);

        DrawString(UiFont, new Vector2(0, 64),
            $"核心 {MathF.Ceiling(r.CoreHp)}/{MathF.Ceiling(r.CoreMax)}   ·   能量 {MathF.Ceiling(r.Pool)}/{MathF.Ceiling(r.Cap)}",
            fontSize: 10, modulate: r.Exhausted ? Warn : Dim);
        DrawString(UiFont, new Vector2(0, 79),
            r.Exhausted ? "能量耗尽 · 停驶"
            : $"速度 {r.Speed:0}   ·   供给 {r.SupplyRatio * 100:0}%   ·   模块 {r.Modules}/{r.ModuleLimit}",
            fontSize: 10, modulate: r.Exhausted || r.Pool < r.Demand ? Warn : Faint);
    }

    private void DrawReload(CombatReadout r)
    {
        var guns = Game.Blocks.Where(b => b.Def.Damage > 0).ToList();
        if (guns.Count == 0)
        {
            DrawString(UiFont, new Vector2(0, 12), "无炮塔", fontSize: 9, modulate: Faint);
            return;
        }
        var accent = _open ? Accents[Slot].Lightened(.25f) : Accents[Slot];
        for (int i = 0; i < Math.Min(8, guns.Count); i++)
        {
            var b = guns[i];
            float y = i * 26;
            bool reloading = b.ReloadTimer > 0;
            float reload = MathF.Max(.05f, b.Def.Reload);
            float progress = reloading ? 1 - b.ReloadTimer / reload : 1;
            var tint = reloading ? Accents[2] : ArenaView.C(Definitions.RarityColors[Math.Clamp(b.Rarity, 0, 2)]);

            var chip = new Rect2(Size.X - 20, y, 20, 20);
            DrawRect(chip, ArenaView.C("0a120c", .5f));
            if (reloading)
                DrawRect(new Rect2(chip.Position.X, chip.Position.Y + 20 * (1 - progress), 20, 20 * progress),
                    new Color(tint.R, tint.G, tint.B, .42f));
            DrawRect(chip, _open ? accent : tint, false, 1);
            string glyph = b.Def.Glyph;
            if (!string.IsNullOrEmpty(glyph))
                DrawString(UiFont, new Vector2(chip.Position.X + (20 - Width(glyph, 10)) / 2, chip.Position.Y + 14),
                    glyph, fontSize: 10, modulate: tint);

            string text = reloading ? $"{b.ReloadTimer:0.0}s" : $"{b.Rounds}/{b.Def.Magazine}";
            DrawString(UiFont, new Vector2(chip.Position.X - 8 - Width(text, 12), chip.Position.Y + 15),
                text, fontSize: 12, modulate: reloading ? Accents[2] : Ink);
        }
        if (guns.Count > 8)
            DrawString(UiFont, new Vector2(0, 8 * 26 + 2), $"+{guns.Count - 8}", fontSize: 9, modulate: Faint);
    }

    private void VehicleRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("总生命值", $"{MathF.Ceiling(r.Hp)} / {MathF.Ceiling(r.MaxHp)}", r.Hp < r.MaxHp * .35f ? Warn : Ink));
        rows.Add(("核心", $"{MathF.Ceiling(r.CoreHp)} / {MathF.Ceiling(r.CoreMax)}", r.CoreHp < r.CoreMax * .35f ? Warn : Accents[1]));
        rows.Add(("能量", $"{MathF.Ceiling(r.Pool)} / {MathF.Ceiling(r.Cap)}", r.Exhausted ? Warn : Accents[0]));
        rows.Add(("速度", $"{r.Speed:0} / 秒", r.Exhausted ? Warn : Accents[3]));
        rows.Add(("供给率", $"{r.SupplyRatio * 100:0}%", r.SupplyRatio < 1 ? Warn : Ink));
        rows.Add(("", "", default));
        rows.Add(("模块 · 容量", $"{r.Modules}/{r.ModuleLimit}  ·  {r.Capacity}/{r.CapacityLimit}", Dim));
        rows.Add(("基础 · 重量 · 引擎", $"{Energy.BaseDemand:0} · {r.WeightLoad:0.#} · {r.EngineLoad:0.#}", Dim));
        if (Game.Wrecks.Count > 0) rows.Add(("已脱落", $"{Game.Wrecks.Count} 件待回收", Faint));
    }

    private void ReloadRows(List<(string Left, string Right, Color Color)> rows, CombatReadout r)
    {
        rows.Add(("齐射耗能", $"{r.SalvoCost:0.#}", Accents[2]));
        rows.Add(("理论总 DPS", $"{r.SalvoDps:0}", Ink));
        rows.Add(("", "", default));
        var guns = Game.Blocks.Where(b => b.Def.Damage > 0).ToList();
        if (guns.Count == 0) rows.Add(("尚未安装炮塔", "", Faint));
        foreach (var b in guns.Take(7))
        {
            string state = b.ReloadTimer > 0 ? $"装填 {b.ReloadTimer:0.0}s" : $"{b.Rounds}/{b.Def.Magazine} 待发";
            rows.Add(($"{b.Def.Name} Lv.{b.Level}", state, b.ReloadTimer > 0 ? Accents[2] : ArenaView.C(Definitions.RarityColors[Math.Clamp(b.Rarity, 0, 2)])));
        }
        if (guns.Count > 7) rows.Add(($"另有 {guns.Count - 7} 门", "", Faint));
    }

    private float Width(string text, int size) => UiFont.GetStringSize(text, fontSize: size).X;
}
