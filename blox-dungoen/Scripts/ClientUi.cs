using Godot;
using BloxDungoen.Ui;
namespace BloxDungoen;

/// <summary>
/// 弹窗与系统提示层。页面本身完全由 ui.json 驱动（见 <see cref="UiRuntime"/>），这里只保留
/// 组装 / 科技 / 被动 / 暂停 / 路线 / 结算六个弹窗，以及跨越弹窗的顶部提示。
/// </summary>
public sealed class ClientUi(Main owner)
{
    private GameModel G => owner.Game;
    public UiRuntime Runtime = null!;
    private Label _toast = null!;
    private string _lastPanel = "";
    private List<Block>? _draft, _inventory;
    private string? _choiceKind, _choiceId, _selected;
    private bool _edited;
    public static StyleBoxFlat Style(string color, string border = "34432d", int width = 1, int radius = 3) => new()
    {
        BgColor = ArenaView.C(color),
        BorderColor = ArenaView.C(border),
        BorderWidthLeft = width,
        BorderWidthRight = width,
        BorderWidthTop = width,
        BorderWidthBottom = width,
        CornerRadiusBottomLeft = radius,
        CornerRadiusBottomRight = radius,
        CornerRadiusTopLeft = radius,
        CornerRadiusTopRight = radius,
        ContentMarginLeft = 16,
        ContentMarginRight = 16,
        ContentMarginTop = 14,
        ContentMarginBottom = 14
    };
    private static void Clear(Node node) { foreach (Node child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); } }
    private static T Expand<T>(T c) where T : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return c; }
    private Label Label(Node parent, string text, int size = 14, string color = "d7dfd0")
    {
        var l = new Label { Text = text }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", ArenaView.C(color)); parent.AddChild(l); return l;
    }
    private Button Button(Node parent, string text, Action action, bool primary = false, bool disabled = false)
    {
        var b = new Button { Text = text, Disabled = disabled, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (primary) { b.AddThemeStyleboxOverride("normal", Style("b5f58b", "b5f58b")); b.AddThemeStyleboxOverride("hover", Style("cbffab", "cbffab")); b.AddThemeColorOverride("font_color", ArenaView.C("203019")); b.AddThemeColorOverride("font_hover_color", ArenaView.C("203019")); }
        b.Pressed += () => { G.Sound("click"); action(); }; parent.AddChild(b); return b;
    }
    private VBoxContainer Column(Node parent, int gap = 10)
    { var c = new VBoxContainer(); c.AddThemeConstantOverride("separation", gap); parent.AddChild(c); return c; }
    private HBoxContainer Row(Node parent, int gap = 12)
    { var c = new HBoxContainer(); c.AddThemeConstantOverride("separation", gap); parent.AddChild(c); return c; }
    private static void Rule(Node parent) => parent.AddChild(new HSeparator());
    private static readonly Dictionary<string, Texture2D?> ArtCache = new();
    private static Texture2D? Art(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (ArtCache.TryGetValue(path, out var cached)) return cached;
        Texture2D? texture = null;
        if (ResourceLoader.Exists(path)) { try { texture = GD.Load<Texture2D>(path); } catch { } }
        if (texture == null)
        {
            var absolute = ProjectSettings.GlobalizePath(path);
            if (System.IO.File.Exists(absolute))
            {
                var image = Image.LoadFromFile(absolute);
                if (image != null) texture = ImageTexture.CreateFromImage(image);
            }
        }
        ArtCache[path] = texture;
        return texture;
    }
    public void Create()
    {
        Runtime = new UiRuntime { Game = G, UiFont = owner.GameFont };
        owner.AddChild(Runtime);
        owner.Arena = Runtime.Arena;
        owner.Runtime = Runtime;
        _toast = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, ZIndex = 100 };
        _toast.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide); _toast.OffsetTop = 100; _toast.AddThemeFontSizeOverride("font_size", 17); _toast.AddThemeColorOverride("font_color", ArenaView.C("dbffc0")); _toast.AddThemeColorOverride("font_shadow_color", Colors.Black); _toast.AddThemeConstantOverride("shadow_outline_size", 6); owner.AddChild(_toast);
        Refresh();
    }
    public void Refresh()
    {
        if (_lastPanel != G.Panel) { _draft = null; _inventory = null; _edited = false; _selected = _choiceId = _choiceKind = null; _lastPanel = G.Panel; }
        Runtime.EnsurePage();
        DrawPanel();
        Tick();
    }
    public void Tick()
    {
        _toast.Text = G.Message; _toast.Visible = G.MessageTime > 0;
    }
    private VBoxContainer Modal(string title, string subtitle)
    {
        var host = Runtime.ModalHost;
        if (host == null) return new VBoxContainer(); // 当前状态没有弹窗页：不画任何东西
        Clear(host);
        var box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        box.AddThemeStyleboxOverride("panel", Style("172019", "526046", 1, 5));
        host.AddChild(box);
        var column = Column(box, 14); var heading = Row(column); var titles = Expand(Column(heading, 5)); Label(titles, subtitle, 11, "98a786"); Label(titles, title, 27);
        if (G.Panel != "result") Button(heading, "关闭 ×", () => G.Open(""));
        Rule(column);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; column.AddChild(scroll);
        var body = Expand(Column(scroll, 12)); return body;
    }
    private void DrawPanel()
    {
        if (G.Panel == "") return;
        switch (G.Panel)
        {
            case "build": Build(); break;
            case "tech": Research(false); break;
            case "passives": Research(true); break;
            case "pause": Pause(); break;
            case "leave": Routes(); break;
            case "result": Result(); break;
        }
    }
    private void Research(bool passive)
    {
        var body = Modal(passive ? "被动协议" : "载具科技", passive ? "PASSIVE LOADOUT / MAX 2" : "PERMANENT RESEARCH");
        Label(body, $"永久研究点：◇ {G.Meta.Points}    " + (G.InRun ? "本次购买下一局生效" : passive ? "选择最多两个被动，构筑你的风格" : "研究扩展下一次出击的可能"), 14, "a1b58d");
        var grid = new GridContainer { Columns = passive ? 2 : 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; grid.AddThemeConstantOverride("h_separation", 12); grid.AddThemeConstantOverride("v_separation", 12); body.AddChild(grid);
        var defs = passive ? Definitions.Passives : Definitions.Techs; var levels = passive ? G.Meta.Passives : G.Meta.Tech;
        foreach (var (key, d) in defs)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new(passive ? 440 : 215, 210) }; card.AddThemeStyleboxOverride("panel", Style("1c271d", G.Meta.Equipped.Contains(key) && passive ? "a5bf84" : "3a4933")); grid.AddChild(card);
            var col = Column(card, 10); int level = levels[key]; Label(col, $"{level} / {d.Max}", 12, passive ? "c8a3ec" : "b5f58b"); Label(col, d.Name, 19);
            var desc = Label(col, d.Description, 12, "899c7a"); desc.AutowrapMode = TextServer.AutowrapMode.WordSmart; desc.CustomMinimumSize = new(175, 45); desc.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            int price = Rules.Cost(level); Button(col, level >= d.Max ? "已完成研究" : $"{(level == 0 ? "研究" : "升级")} · ◇ {price}", () => G.Purchase(key, passive), false, level >= d.Max || G.Meta.Points < price);
            if (passive) Button(col, G.Meta.Equipped.Contains(key) ? "✓ 已装配 · 卸下" : "装配协议", () => G.Equip(key), G.Meta.Equipped.Contains(key), level == 0 || G.InRun);
        }
    }
    private void Build()
    {
        _draft ??= G.Blocks.Select(b => b.Copy()).ToList(); _inventory ??= G.Inventory.Select(b => b.Copy()).ToList();
        bool hub = !G.InRun; var body = Modal(hub ? "构筑你的堡垒" : "战地组装与维修", hub ? "ASSEMBLY / FREE LOADOUT" : "FIELD WORKSHOP");
        Label(body, $"模块 {Math.Max(0, _draft.Count - 1)} / {G.Stats.Count}      容量 {Rules.Capacity(_draft)} / {G.Stats.Capacity}      接口 {G.Stats.Size}×{G.Stats.Size}", 13, "a1b58d");
        var preview = CombatReadout.From(_draft, G.Stats);
        Label(body, $"能量 供给 {preview.Supply:0.#} / 需求 {preview.Demand:0.#}（上限 {preview.Cap:0}）    速度 {preview.Speed:0}    炮塔 {preview.Weapons} · 齐射 {preview.SalvoCost:0.#}    总生命 {preview.Hp:0}", 13, preview.SupplyRatio < .75f ? "e6a389" : preview.SupplyRatio < 1 ? "e1c48d" : "8cbffd");
        var row = Row(body, 25); var left = Expand(Column(row, 8));
        Label(left, "选择模块，再点击空格放置；点击已有模块可拆下。", 12, "829674");
        var grid = new GridContainer { Columns = 9, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter }; grid.AddThemeConstantOverride("h_separation", 3); grid.AddThemeConstantOverride("v_separation", 3); left.AddChild(grid);
        var connected = Rules.Connected(_draft);
        for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++)
            {
                int px = x, py = y; var b = _draft.FirstOrDefault(b => Rules.Cells(b).Contains(new Vector2I(px, py))); bool anchor = b != null && b.X == px && b.Y == py;
                var button = Button(grid, anchor ? b!.Def.Glyph : "", () => Cell(px, py)); button.CustomMinimumSize = new(38, 38);
                var cellArt = b == null ? null : Art(b.Def.Image); if (cellArt != null) { button.Icon = cellArt; button.Text = ""; }
                var style = Style(b == null ? "182419" : b.Kind == "core" ? "3b562f" : "32402f", b == null ? "34432c" : !connected.Contains(b.Id) ? "d0846d" : b.Id == _selected ? "eddb9d" : b.Def.Color, b?.Id == _selected ? 2 : 1, 1);
                style.ContentMarginLeft = style.ContentMarginRight = style.ContentMarginTop = style.ContentMarginBottom = 0; button.AddThemeStyleboxOverride("normal", style);
                button.TooltipText = b == null ? $"{x},{y}" : $"{b.Def.Name} · Lv.{b.Level} · {MathF.Ceiling(b.Hp)} HP";
            }
        string? error = Rules.Validate(_draft, G.Stats); Label(left, error ?? "✓ 结构连接完整，可以出发", 12, error == null ? "b5f58b" : "e6a389");
        Label(left, _edited ? "有未应用改动；关闭会取消。请先应用再维修或升级。" : "所有模块通过边相邻连接核心；角相邻不算连接。", 11, "829674");
        var right = Column(row, 8); right.CustomMinimumSize = new(350, 0); Label(right, hub ? "已解锁蓝图 · 免费组装" : $"本局实体仓库 · {_inventory.Count} 件", 16);
        var scroll = new ScrollContainer { CustomMinimumSize = new(340, 220), SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; right.AddChild(scroll); var palette = Expand(Column(scroll, 7));
        if (hub) foreach (string kind in G.Meta.Blueprints)
            {
                if (!Definitions.Modules.TryGetValue(kind, out var def)) continue;
                bool locked = def.Size > G.Stats.Size;
                var paletteButton = Button(palette, $"{(_choiceKind == kind ? "▶ " : "")}{def.Glyph}  {def.Name}  {def.Size}×{def.Size}" + (locked ? " · 需大型接口" : " · 免费"), () => { _choiceKind = kind; _choiceId = null; _selected = null; owner.Refresh(); }, false, locked);
                var paletteArt = Art(def.Image); if (paletteArt != null) paletteButton.Icon = paletteArt;
            }
        else foreach (var b in _inventory)
            {
                var inventoryButton = Button(palette, $"{(_choiceId == b.Id ? "▶ " : "")}{b.Def.Name} · {Definitions.RarityNames[b.Rarity]} · L{b.Level} · {MathF.Ceiling(b.Hp)}HP", () => { _choiceId = b.Id; _choiceKind = null; _selected = b.Id; owner.Refresh(); });
                var inventoryArt = Art(b.Def.Image); if (inventoryArt != null) inventoryButton.Icon = inventoryArt;
            }
        if (!hub && _inventory.Count == 0) Label(palette, "仓库还没有模块。\n战斗中靠近掉落物拾取。", 13, "829674");
        if (hub) Button(right, "恢复基础配置", () => { _draft = Rules.FromLayout(Definitions.StartingLayout, G.Stats); _edited = true; _selected = null; owner.Refresh(); });
        else
        {
            Rule(right); Label(right, $"被毁模块：{G.Wrecks.Count} 件    废料：{G.Scrap}", 12, "a1b58d");
            Button(right, G.FreeRepair ? "本站免费整修 · 恢复血量与被毁模块" : $"完整整修 · ⬡ {Rules.RepairCost(G.Stats)}", () => { _draft = null; _inventory = null; G.Repair(); }, false, _edited);
        }
        var selected = _draft.Concat(_inventory).FirstOrDefault(b => b.Id == _selected);
        if (selected != null)
        {
            Rule(body); var info = Row(body); Label(info, $"{selected.Def.Name} · Lv.{selected.Level}     {MathF.Ceiling(selected.Hp)} / {Rules.MaxHp(selected, G.Stats)} HP", 13);
            info.AddChild(Expand(new Control()));
            if (selected.Kind != "core")
            {
                Button(info, "拆下", () => { _draft.Remove(selected); if (!hub) _inventory.Add(selected); _selected = null; _edited = true; owner.Refresh(); }, false, !_draft.Contains(selected));
                if (!hub) Button(info, selected.Level >= 3 ? "已满级" : $"升级 · ⬡ {16 * selected.Level}", () => { _draft = null; _inventory = null; G.Improve(selected.Id); }, false, _edited || selected.Level >= 3 || G.Scrap < 16 * selected.Level);
            }
        }
        Rule(body); var footer = Row(body); Label(footer, "大型模块以点击位置为左上角。", 11, "829674"); footer.AddChild(Expand(new Control()));
        Button(footer, "应用配置 ✓", ApplyBuild, true, error != null);
    }
    private void Cell(int x, int y)
    {
        if (_draft == null || _inventory == null) return; var existing = _draft.FirstOrDefault(b => Rules.Cells(b).Contains(new Vector2I(x, y)));
        if (existing != null) { _selected = existing.Id; _choiceKind = _choiceId = null; owner.Refresh(); return; }
        Block? b = _choiceId != null ? _inventory.FirstOrDefault(b => b.Id == _choiceId) : _choiceKind != null ? Rules.Create(_choiceKind, G.Stats) : null;
        if (b == null) { G.Toast("先从右侧选择一个模块"); return; }
        var item = b.Copy(); item.X = x; item.Y = y; var error = Rules.PlacementError(_draft, item, G.Stats); if (error != null) { G.Toast(error); return; }
        _draft.Add(item); _inventory.RemoveAll(p => p.Id == item.Id); _selected = item.Id; if (_choiceId != null) _choiceId = null; _edited = true; owner.Refresh();
    }
    private void ApplyBuild()
    {
        if (_draft == null || _inventory == null) return; string? error = Rules.Validate(_draft, G.Stats); if (error != null) { G.Toast(error); return; }
        G.Blocks = _draft.Select(b => b.Copy()).ToList(); G.Inventory = _inventory.Select(b => b.Copy()).ToList();
        if (!G.InRun) { G.Meta.Layout = G.Blocks.Where(b => b.Kind != "core").Select(b => new LayoutItem(b.Kind, b.X, b.Y)).ToList(); G.Save(); }
        _edited = false; G.Toast("配置已应用");
    }
    private void Pause()
    {
        var body = Modal("稍作停留", "EXPEDITION PAUSED"); Label(body, "世界已经暂停。让引擎喘口气。", 16, "a1b58d");
        Button(body, "音效：" + (G.Meta.Settings.Sound ? "开启" : "关闭"), () => { G.Meta.Settings.Sound = !G.Meta.Settings.Sound; G.Save(); owner.Refresh(); });
        Button(body, "屏幕震动：" + (G.Meta.Settings.Shake ? "开启" : "关闭"), () => { G.Meta.Settings.Shake = !G.Meta.Settings.Shake; G.Save(); owner.Refresh(); });
        Button(body, "窗口模式：" + (G.Meta.Settings.Fullscreen ? "全屏" : "窗口") + "  [F11]", () => { G.Meta.Settings.Fullscreen = !G.Meta.Settings.Fullscreen; owner.ApplyWindowSettings(); G.Save(); owner.Refresh(); });
        Button(body, "继续  →", () => G.Open(""), true); if (G.InRun) Button(body, "结束远征并回城", () => G.Finish(false));
        Label(body, "已拾取的研究点和蓝图永久保留。\n当前远征不支持退出续玩。", 13, "829674");
        Button(body, "退出游戏", () => { G.Save(); owner.GetTree().Quit(); });
    }
    private void Routes()
    {
        var body = Modal("下一段旅程", "CHOOSE YOUR ROUTE"); int left = G.Drops.Count(d => d.Kind is "module" or "blueprint");
        Label(body, left > 0 ? $"还有 {left} 件模块或蓝图留在场上。离开后无法返回。" : "战利品已收好，选择接下来奖励的倾向。", 14, "e1c48d");
        string nextName = Definitions.Rooms.Length == 0 ? "未配置房间" : Definitions.Rooms[Math.Min(G.Room + 1, Definitions.Rooms.Length - 1)].Name;
        Label(body, "下一站：" + nextName, 21);
        Button(body, "▦ 军械补给   ·   下一战斗房额外奖励一个实体模块  →", () => G.Next("arms"), true);
        Button(body, "◇ 研究档案   ·   下一战斗房获得更多永久研究点  →", () => G.Next("research"));
        Label(body, "功能房会保留奖励倾向，直至下一次战斗。", 12, "829674");
    }
    private void Result()
    {
        var body = Modal(G.Victory ? "带着希望归来。" : "核心熄灭，远征未完。", G.Victory ? "EXPEDITION COMPLETE" : "CORE SIGNAL LOST");
        Label(body, G.Victory ? "◇" : "▦", 90, G.Victory ? "b5f58b" : "c79475").HorizontalAlignment = HorizontalAlignment.Center;
        Label(body, G.Victory ? "守门者已被摧毁。下一次，造一座更强的堡垒。" : "堡垒可以重建，发现不会丢失。下一次再向前一步。", 15, "acbd9d");
        Label(body, $"击破敌人   {G.Kills}      永久研究点   {G.Earned}      回收模块   {G.Found}", 19, "d6e3c4");
        Label(body, "永久研究点与蓝图已保留 · 回城免费重整", 14, "98a786"); Button(body, "返回准备房  →", G.ReturnToHub, true);
    }
}
