using Godot;

namespace BloxDungoen.Ui;

/// <summary>
/// 运行时界面：把 ui.json 的页面画成游戏界面，并按元素上的 action / binding / visibleWhen 交互。
/// 代码里没有任何固定布局；页面为空时只剩空画布。战场、结构缩略与四张 HUD 卡作为子控件放进缩放的页面容器。
/// </summary>
public partial class UiRuntime : Control
{
    public GameModel Game = null!;
    public Font UiFont = null!;
    public ArenaView Arena = null!;
    public Control PageRoot = null!;
    public UiLayer Layer = null!;
    /// <summary>当前弹窗页里 modal_* 元素提供的容器；ClientUi 把弹窗内容建在这里。</summary>
    public Control? ModalHost;

    private UiPage? _page;
    private float _scale = 1, _originX, _originY;
    private bool _outline;
    private int _hot = -1;
    private readonly Dictionary<string, Texture2D?> _textures = new();
    private readonly Dictionary<string, Control> _extras = new();
    private readonly Dictionary<(string Color, bool Primary, bool Hot), StyleBoxFlat> _buttonStyles = new();

    public UiPage? Page => _page;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        PageRoot = new Control { MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None, Size = new(1440, 900) };
        AddChild(PageRoot);
        Arena = new ArenaView { Game = Game, GameFont = UiFont, MouseFilter = MouseFilterEnum.Stop };
        PageRoot.AddChild(Arena);
        Layer = new UiLayer { Host = this };
        PageRoot.AddChild(Layer);
    }

    public void Reload()
    {
        UiDatabase.Load();
        _page = null;
        ClearExtras();
        Arena.Visible = false;
        QueueRedraw();
    }

    public void ToggleOutline()
    {
        _outline = !_outline;
        QueueRedraw();
    }

    /// <summary>截图验收用：取某张 HUD 卡。</summary>
    public HudCard? Card(string kind) =>
        _extras.Values.OfType<HudCard>().FirstOrDefault(c => c.Kind == kind);

    /// <summary>卡片中心在窗口里的位置（截图验收用来移动真实鼠标）。</summary>
    public Vector2 CardCenter(string kind)
    {
        var card = Card(kind);
        if (card == null) return Vector2.Zero;
        return new Vector2(
            _originX + (card.Position.X + card.Size.X / 2) * _scale,
            _originY + (card.Position.Y + card.Size.Y / 2) * _scale);
    }

    public override void _Process(double delta)
    {
        EnsurePage();
        QueueRedraw();
        if (Layer != null) Layer.QueueRedraw();
    }

    /// <summary>立刻按当前状态同步页面与子控件。ClientUi 建弹窗前先调它，保证顺序正确。</summary>
    public void EnsurePage()
    {
        if (Game == null || Size.X <= 0 || Size.Y <= 0) return;
        _scale = MathF.Max(.01f, MathF.Min(Size.X / UiDatabase.PageWidth, Size.Y / UiDatabase.PageHeight));
        var pageSize = new Vector2(UiDatabase.PageWidth, UiDatabase.PageHeight) * _scale;
        PageRoot.Position = ((Size - pageSize) / 2).Round();
        PageRoot.Scale = new Vector2(_scale, _scale);
        _originX = PageRoot.Position.X;
        _originY = PageRoot.Position.Y;

        UiDatabase.EnsureLoaded();
        var page = UiDatabase.PageFor(StateId);
        if (!ReferenceEquals(page, _page))
        {
            _page = page;
            _hot = -1;
            ClearExtras();
            if (page == null) Arena.Visible = false;
        }
        if (page != null) SyncChildren(page);
        UpdateHot();
    }

    private static void EnsureLoaded() => UiDatabase.EnsureLoaded();

    private string StateId => !string.IsNullOrEmpty(Game.Panel) ? Game.Panel : Game.Flow switch
    {
        GameFlow.Menu => "menu",
        GameFlow.Combat => "combat",
        GameFlow.RoomClear => "clear",
        GameFlow.Result => "result",
        _ => "hangar"
    };

    private RoomDefinition? Room => Game.Room >= 0 && Game.Room < Definitions.Rooms.Length ? Definitions.Rooms[Game.Room] : null;

    private void ClearExtras()
    {
        foreach (var child in _extras.Values) { PageRoot.RemoveChild(child); child.QueueFree(); }
        _extras.Clear();
        if (ModalHost != null && IsInstanceValid(ModalHost)) { PageRoot.RemoveChild(ModalHost); ModalHost.QueueFree(); }
        ModalHost = null;
    }

    /// <summary>战场、结构缩略、HUD 卡、弹窗容器都是真正的控件，按页面矩形摆进缩放容器。</summary>
    private void SyncChildren(UiPage page)
    {
        var keep = new HashSet<string>();
        UiElement? arena = null, modal = null;
        foreach (var element in page.Elements)
        {
            if (!Shown(element)) continue;
            if (element.Kind == "arena") { arena ??= element; continue; }
            if (element.Kind.StartsWith("modal_")) { modal ??= element; continue; }
            if (element.Kind != "minimap" && !HudCard.IsCard(element.Kind)) continue;
            keep.Add(element.Id);
            if (!_extras.TryGetValue(element.Id, out var child) || child == null || !IsInstanceValid(child))
            {
                child = element.Kind == "minimap"
                    ? new StructureView { Game = Game }
                    : new HudCard { Game = Game, UiFont = UiFont, Kind = element.Kind };
                PageRoot.AddChild(child);
                _extras[element.Id] = child;
            }
            child.Position = new Vector2(element.X, element.Y);
            child.Size = new Vector2(element.Width, element.Height);
        }
        foreach (var (id, child) in _extras.ToArray())
        {
            if (keep.Contains(id)) continue;
            PageRoot.RemoveChild(child); child.QueueFree(); _extras.Remove(id);
        }

        if (modal != null && (ModalHost == null || !IsInstanceValid(ModalHost)))
        {
            ModalHost = new Control { MouseFilter = MouseFilterEnum.Stop, FocusMode = FocusModeEnum.None };
            PageRoot.AddChild(ModalHost);
        }
        if (ModalHost != null)
        {
            ModalHost.Visible = modal != null;
            if (modal != null)
            {
                ModalHost.Position = new Vector2(modal.X, modal.Y);
                ModalHost.Size = new Vector2(modal.Width, modal.Height);
            }
        }

        Arena.Visible = arena != null;
        if (arena != null)
        {
            Arena.Position = new Vector2(arena.X, arena.Y);
            Arena.Size = new Vector2(arena.Width, arena.Height);
        }
        if (Layer != null && Layer.GetParent() == PageRoot && PageRoot.GetChildCount() > 0)
            PageRoot.MoveChild(Layer, PageRoot.GetChildCount() - 1);
    }

    // ---------- 绘制 ----------

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), ArenaView.C("0e1711"));
        var page = _page;
        if (page == null)
        {
            Hint("界面为空 · 打开资产工坊 → 界面 添加页面与元素");
            return;
        }

        var pageRect = new Rect2(new Vector2(_originX, _originY), new Vector2(UiDatabase.PageWidth, UiDatabase.PageHeight) * _scale);
        var background = Texture(page.Background);
        if (background != null) DrawTextureRect(background, pageRect, false);
        else DrawRect(pageRect, ArenaView.C("101812"));

        DrawSetTransform(new Vector2(_originX, _originY), 0, Vector2.One * _scale);
        foreach (var element in page.Elements)
        {
            if (!Shown(element)) continue;
            DrawElement(this, element, front: false);
        }
        DrawSetTransform(Vector2.Zero);

        if (page.Elements.Count == 0) Hint("这个页面还是空的 · 在资产工坊里拖入元素");
    }

    /// <summary>顶层：文字 / 按钮 / 进度条画在战场与卡片之上，并负责 F9 元素边框。</summary>
    public void DrawFront(CanvasItem canvas)
    {
        var page = _page;
        if (page == null || UiFont == null) return;
        canvas.DrawSetTransform(new Vector2(_originX, _originY), 0, Vector2.One * _scale);
        foreach (var element in page.Elements)
        {
            if (!Shown(element)) continue;
            if (element.Kind is not ("label" or "button" or "bar")) continue;
            DrawElement(canvas, element, front: true);
        }
        if (_outline)
            foreach (var element in page.Elements)
            {
                canvas.DrawRect(new Rect2(element.X, element.Y, element.Width, element.Height), ArenaView.C("d7ffb0", .9f), false, 1);
                canvas.DrawString(UiFont, new Vector2(element.X + 2, element.Y + 12), $"{element.Id} · {element.Kind}", fontSize: 10, modulate: ArenaView.C("d7ffb0"));
            }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    private void Hint(string text)
    {
        float width = UiFont.GetStringSize(text, fontSize: 15).X;
        DrawString(UiFont, new Vector2((Size.X - width) / 2, Size.Y / 2), text, fontSize: 15, modulate: ArenaView.C("6b7c64"));
    }

    private void DrawElement(CanvasItem canvas, UiElement element, bool front)
    {
        var color = ArenaView.C(element.Color);
        var rect = new Rect2(element.X, element.Y, element.Width, element.Height);
        bool frontKind = element.Kind is "label" or "button" or "bar";
        if (frontKind != front) return;
        switch (element.Kind)
        {
            case "panel":
                canvas.DrawRect(rect, new Color(color.R, color.G, color.B, .35f));
                canvas.DrawRect(rect, color, false, 1);
                break;
            case "button":
                DrawButton(canvas, element, rect);
                break;
            case "image":
                var texture = Texture(element.Image);
                if (texture != null) canvas.DrawTextureRect(texture, rect, false);
                else canvas.DrawRect(rect, new Color(color.R, color.G, color.B, .12f));
                break;
            case "bar":
                DrawBar(canvas, element, rect, color);
                break;
            case "roomlist":
                DrawRoomList(canvas, element, rect, color);
                break;
            case "shade":
                canvas.DrawRect(rect, new Color(0, .02f, .01f, .88f));
                break;
            case "label":
                DrawText(canvas, rect, FontLibrary.Resolve(element.Font), element.FontSize, BindingText(element), color, element.Align);
                break;
            case "arena":
            case "minimap":
                break;
            default:
                break; // card_* / modal_* 由子控件绘制
        }
    }

    private void DrawText(CanvasItem canvas, Rect2 rect, Font font, int fontSize, string text, Color color, string align)
    {
        if (string.IsNullOrEmpty(text)) return;
        var lines = text.Split('\n');
        float lineHeight = fontSize * 1.28f;
        float top = rect.Position.Y + (rect.Size.Y - lines.Length * lineHeight) / 2 + fontSize * .82f;
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            float width = font.GetStringSize(line, fontSize: fontSize).X;
            float x = align switch
            {
                "center" => rect.Position.X + (rect.Size.X - width) / 2,
                "right" => rect.Position.X + rect.Size.X - width,
                _ => rect.Position.X
            };
            canvas.DrawString(font, new Vector2(x, top + i * lineHeight), line, fontSize: fontSize, modulate: color);
        }
    }

    private void DrawButton(CanvasItem canvas, UiElement element, Rect2 rect)
    {
        bool hot = _hot >= 0 && _page != null && _hot < _page.Elements.Count && _page.Elements[_hot] == element;
        var style = ButtonStyle(element, hot);
        canvas.DrawStyleBox(style, rect);
        var text = BindingText(element);
        if (string.IsNullOrEmpty(text)) return;
        var ink = element.Primary ? ArenaView.C("203019") : ArenaView.C(hot ? "e7f4d6" : "d7dfd0");
        DrawText(canvas, rect, FontLibrary.Resolve(element.Font), element.FontSize, text, ink, "center");
    }

    private StyleBoxFlat ButtonStyle(UiElement element, bool hot)
    {
        var key = (element.Color, element.Primary, hot);
        if (_buttonStyles.TryGetValue(key, out var cached)) return cached;
        var accent = ArenaView.C(element.Color);
        var style = element.Primary
            ? new StyleBoxFlat { BgColor = hot ? accent.Lightened(.12f) : accent }
            : new StyleBoxFlat { BgColor = ArenaView.C(hot ? "30402b" : "222d22"), BorderColor = hot ? accent : ArenaView.C("43503d") };
        if (!element.Primary) style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(4);
        _buttonStyles[key] = style;
        return style;
    }

    private void DrawBar(CanvasItem canvas, UiElement element, Rect2 rect, Color color)
    {
        canvas.DrawRect(rect, ArenaView.C("0a130c"));
        float ratio = element.Binding switch
        {
            "hp" => Ratio(TotalHp, TotalMaxHp),
            "core" => Ratio(CoreHp, CoreMaxHp),
            "boss" => Ratio(BossHp, BossMaxHp),
            _ => Ratio(Game.EnergyPool, Game.EnergyMax)
        };
        if (ratio <= 0) return;
        var fill = new Rect2(rect.Position, new Vector2(rect.Size.X * Math.Clamp(ratio, 0, 1), rect.Size.Y));
        var tint = element.Binding == "hp" && ratio < .3f ? ArenaView.C("ee927a") : element.Binding == "hp" && ratio < .6f ? ArenaView.C("d9c07a") : color;
        canvas.DrawRect(fill, tint);
    }

    private static float Ratio(float value, float max) => max <= 0 ? 0 : Math.Clamp(value / max, 0, 1);

    private void DrawRoomList(CanvasItem canvas, UiElement element, Rect2 rect, Color color)
    {
        var font = FontLibrary.Resolve(element.Font);
        var rooms = Definitions.Rooms;
        if (rooms.Length == 0)
        {
            DrawText(canvas, rect, font, 12, "未配置房间", ArenaView.C("6b7c64"), "left");
            return;
        }
        float rowHeight = MathF.Min(36, rect.Size.Y / rooms.Length);
        for (int i = 0; i < rooms.Length; i++)
        {
            bool active = Game.InRun && Game.Room == i, done = Game.InRun && Game.Room > i;
            float y = rect.Position.Y + i * rowHeight;
            var nameColor = active ? ArenaView.C("b5f58b") : done ? ArenaView.C("a4b58a") : ArenaView.C("71826c");
            string mark = done ? "✓" : active ? "▶" : (i + 1).ToString("00");
            canvas.DrawString(font, new Vector2(rect.Position.X, y + 14), $"{mark}   {rooms[i].Name}", fontSize: 14, modulate: nameColor);
            if (rowHeight >= 26)
                canvas.DrawString(font, new Vector2(rect.Position.X + 26, y + 28), RoomKindName(rooms[i].Kind), fontSize: 10, modulate: ArenaView.C("5f705b"));
        }
        _ = color;
    }

    private static string RoomKindName(string kind) => kind switch
    {
        "battle" => "战斗区域",
        "boss" => "首领区域",
        _ => "安全功能房"
    };

    private Texture2D? Texture(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_textures.TryGetValue(path, out var cached)) return cached;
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
        _textures[path] = texture;
        return texture;
    }

    // ---------- 交互 ----------

    private Vector2 PagePoint() => (GetLocalMousePosition() - new Vector2(_originX, _originY)) / _scale;

    private void UpdateHot()
    {
        int hot = -1;
        if (_page != null && Game.Panel == "")
        {
            var point = PagePoint();
            for (int i = _page.Elements.Count - 1; i >= 0; i--)
            {
                var element = _page.Elements[i];
                if (element.Kind != "button" || !Shown(element) || string.IsNullOrEmpty(element.Action)) continue;
                if (new Rect2(element.X, element.Y, element.Width, element.Height).HasPoint(point)) { hot = i; break; }
            }
        }
        _hot = hot;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (Game.Panel != "" || _page == null) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && InvokeAt(PagePoint()))
            AcceptEvent();
    }

    /// <summary>在页面坐标处按下按钮（鼠标点击与自动化验收共用同一套命中逻辑）。</summary>
    public bool InvokeAt(Vector2 pagePoint)
    {
        var page = _page;
        if (page == null) return false;
        for (int i = page.Elements.Count - 1; i >= 0; i--)
        {
            var element = page.Elements[i];
            if (element.Kind != "button" || !Shown(element) || string.IsNullOrEmpty(element.Action)) continue;
            if (!new Rect2(element.X, element.Y, element.Width, element.Height).HasPoint(pagePoint)) continue;
            Act(element.Action);
            return true;
        }
        return false;
    }

    private void Act(string action)
    {
        Game.Sound("click");
        switch (action)
        {
            case "begin": Game.EnterHangar(); break;
            case "start": Game.Start(); break;
            case "build": Game.Open("build"); break;
            case "tech": Game.Open("tech"); break;
            case "passives": Game.Open("passives"); break;
            case "pause": Game.Open("pause"); break;
            case "leave": Game.Open("leave"); break;
            case "repair": Game.Repair(); break;
            case "result_hub": Game.ReturnToHub(); break;
            case "quit": Game.Save(); GetTree().Quit(); break;
        }
    }

    private bool Shown(UiElement element)
    {
        if (string.IsNullOrEmpty(element.VisibleWhen)) return true;
        var room = Room;
        return element.VisibleWhen switch
        {
            "hangar" => !Game.InRun,
            "in_run" => Game.InRun,
            "clear" => Game.Clear,
            "functional" => Game.Functional,
            "research" => Game.InRun && Game.Clear && room?.Kind == "research",
            "battle" => Game.InRun && room?.Kind == "battle",
            "boss" => Game.InRun && room?.Kind == "boss",
            _ => true
        };
    }

    // ---------- 绑定 ----------

    private float TotalMaxHp => Game.Blocks.Sum(b => Rules.MaxHp(b, Game.Stats));
    private float TotalHp => Game.Blocks.Sum(b => MathF.Max(0, b.Hp));
    private float CoreMaxHp => Game.Blocks.Where(b => b.Kind == "core").Sum(b => Rules.MaxHp(b, Game.Stats));
    private float CoreHp => Game.Blocks.Where(b => b.Kind == "core").Sum(b => MathF.Max(0, b.Hp));
    private Enemy? Boss => Game.Enemies.FirstOrDefault(e => e.Kind == "boss");
    private float BossMaxHp => Boss?.Max ?? 0;
    private float BossHp => Boss == null ? 0 : MathF.Max(0, Boss.Hp);

    private string BindingText(UiElement element)
    {
        if (string.IsNullOrEmpty(element.Binding)) return element.Text;
        var room = Room;
        bool battle = Game.InRun && room?.Kind == "battle";
        return element.Binding switch
        {
            "points" => $"◇  永久研究点  {Game.Meta.Points}",
            "scrap" => Game.InRun ? $"⬡  废料  {Game.Scrap}" : "⬡  废料  —",
            "energy" => Game.InRun
                ? $"⚡ 能量  {MathF.Ceiling(Game.EnergyPool)} / {MathF.Ceiling(Game.EnergyMax)}{(Game.Exhausted ? "  耗尽·装填中" : "")}"
                : "⚡ 能量  —",
            "room_name" => Game.InRun ? room?.Name ?? "未配置房间" : "出发之前",
            "room_sector" => Game.InRun ? $"SECTOR {Game.Room + 1:00} / {Math.Max(1, Definitions.Rooms.Length):00}" : "整备你的移动堡垒",
            "room_desc" => Game.InRun ? room?.Description ?? "" : "研究、组装，然后深入废墟。",
            "scene" => Game.InRun ? $"区域 {Game.Room + 1:00} · {room?.Name ?? ""}" : "机库 · 准备区域",
            "clock" => Game.InRun ? $"{(int)Game.Elapsed / 60:00}:{(int)Game.Elapsed % 60:00} / {Game.Kills} 击破" : "HANGAR / SAFE ZONE",
            "modules" => $"模块 {Math.Max(0, Game.Blocks.Count - 1)} / {Game.Stats.Count}     容量 {Rules.Capacity(Game.Blocks)} / {Game.Stats.Capacity}",
            "inventory" => $"本局仓库：{Game.Inventory.Count} 件模块",
            "passives" => "被动：" + (Game.Meta.Equipped.Count == 0 ? "尚未装配  0/2" : string.Join(" / ", Game.Meta.Equipped.Select(k => Definitions.Passives.TryGetValue(k, out var d) ? d.Name : k))),
            "hp_text" => $"总生命值   {MathF.Ceiling(TotalHp)} / {MathF.Ceiling(TotalMaxHp)}   核心 {MathF.Ceiling(CoreHp)} / {MathF.Ceiling(CoreMaxHp)}   ",
            "core_text" => $"核心 {MathF.Ceiling(CoreHp)} / {MathF.Ceiling(CoreMaxHp)}",
            "context_title" => ContextTitle(),
            "context_text" => ContextText(),
            "wave" => battle && !Game.Clear ? $"WAVE {Game.Wave} / {Definitions.Waves}" : "",
            "wave_hint" => battle && !Game.Clear && Game.Wave < Definitions.Waves ? $"增援 {MathF.Ceiling(Game.WaveTimer)}s" : "",
            "clear_banner" => battle && Game.Clear ? "区域肃清" : "",
            "clear_hint" => battle && Game.Clear ? "拾取战利品 · 前往北侧出口" : "",
            "boss_name" => Boss != null ? "失控守门者" : "",
            "message" => Game.MessageTime > 0 ? Game.Message : "",
            "save" => Game.Store.Error ?? "永久进度已自动保存 · 本地 Windows 存档",
            _ => ""
        };
    }

    private string ContextTitle()
    {
        if (!Game.InRun) return "整备指令";
        if (Game.Clear) return Game.Functional ? "安全功能房 · 每站一次免费整修" : "区域肃清 · 收集战利品后继续深入";
        return "战斗指令";
    }

    private string ContextText()
    {
        if (!Game.InRun) return "靠近设施按 F 交互，或使用快捷入口。死亡后免费重新出击。";
        if (Game.Clear) return "";
        return "装甲拦截敌弹。转向保护缺口，靠近拾取掉落模块。";
    }
}
