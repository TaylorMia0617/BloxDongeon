#if TOOLS
using BloxDungoen.Ui;
using Godot;

/// <summary>界面操作台画布：1440×900 设计稿，拖动移动、右下角拖动改尺寸。</summary>
[Tool]
public partial class AssetForgeUiCanvas : Control
{
    public UiPage? Page { get; private set; }
    public UiElement? Selected { get; private set; }
    public Action? SelectionChanged;
    public Action? Changed;

    private const float PageW = UiDatabase.PageWidth, PageH = UiDatabase.PageHeight;
    private float _scale = .5f;
    private Vector2 _origin;
    private UiElement? _dragElement;
    private bool _resizing;
    private bool _dragging;
    private Vector2 _dragStart;
    private Vector2 _elementStart;
    private readonly Dictionary<string, Texture2D?> _textures = new();

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(680, 430);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
    }

    public void SetPage(UiPage? page)
    {
        Page = page;
        Selected = null;
        QueueRedraw();
    }

    public void Select(UiElement? element)
    {
        Selected = element;
        QueueRedraw();
    }

    private void UpdateScale()
    {
        _scale = MathF.Min((Size.X - 16) / PageW, (Size.Y - 16) / PageH);
        if (_scale <= .01f) _scale = .01f;
        _origin = (Size - new Vector2(PageW, PageH) * _scale) / 2;
    }

    private Vector2 ToPage(Vector2 local) => (local - _origin) / _scale;

    private static Rect2 RectOf(UiElement element) => new(element.X, element.Y, element.Width, element.Height);

    private bool NearHandle(Vector2 pagePoint)
    {
        if (Selected == null) return false;
        var corner = new Vector2(Selected.X + Selected.Width, Selected.Y + Selected.Height);
        return pagePoint.DistanceTo(corner) < 14 / MathF.Max(.2f, _scale);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (Page == null) return;
        UpdateScale();

        if (e is InputEventMouseMotion motion)
        {
            if (!_dragging || _dragElement == null) return;
            var point = ToPage(motion.Position);
            if (_resizing)
            {
                _dragElement.Width = MathF.Max(20, MathF.Round((point.X - _dragElement.X) / 2) * 2);
                _dragElement.Height = MathF.Max(16, MathF.Round((point.Y - _dragElement.Y) / 2) * 2);
            }
            else
            {
                var delta = point - _dragStart;
                _dragElement.X = MathF.Round((_elementStart.X + delta.X) / 2) * 2;
                _dragElement.Y = MathF.Round((_elementStart.Y + delta.Y) / 2) * 2;
            }
            QueueRedraw();
            return;
        }

        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click) return;
        if (click.Pressed)
        {
            var point = ToPage(click.Position);
            if (Selected != null && NearHandle(point))
            {
                _dragElement = Selected;
                _resizing = true;
                _dragging = true;
                AcceptEvent();
                return;
            }
            var hit = HitTest(point);
            if (hit != Selected)
            {
                Selected = hit;
                SelectionChanged?.Invoke();
            }
            if (hit != null)
            {
                _dragElement = hit;
                _resizing = false;
                _dragging = true;
                _dragStart = point;
                _elementStart = new Vector2(hit.X, hit.Y);
            }
            QueueRedraw();
            AcceptEvent();
        }
        else if (_dragging)
        {
            _dragging = false;
            _dragElement = null;
            _resizing = false;
            Changed?.Invoke();
            SelectionChanged?.Invoke();
            QueueRedraw();
        }
    }

    private UiElement? HitTest(Vector2 point)
    {
        for (int i = Page!.Elements.Count - 1; i >= 0; i--)
        {
            var element = Page.Elements[i];
            if (RectOf(element).HasPoint(point)) return element;
        }
        return null;
    }

    public override void _Draw()
    {
        UpdateScale();
        DrawRect(new Rect2(Vector2.Zero, Size), Color.FromHtml("0a0f0b"));
        var pageRect = new Rect2(_origin, new Vector2(PageW, PageH) * _scale);
        var background = Texture(Page?.Background ?? "");
        if (background != null) DrawTextureRect(background, pageRect, false);
        else DrawRect(pageRect, Color.FromHtml("101812"));
        DrawRect(pageRect, Color.FromHtml("3d4c38"), false, 1f);
        if (Page == null) return;

        DrawSetTransform(_origin, 0, Vector2.One * _scale);
        var grid = Color.FromHtml("2a3729");
        for (int x = 80; x < PageW; x += 80) DrawLine(new Vector2(x, 0), new Vector2(x, PageH), grid);
        for (int y = 80; y < PageH; y += 80) DrawLine(new Vector2(0, y), new Vector2(PageW, y), grid);

        var font = GetThemeDefaultFont();
        foreach (var element in Page.Elements) DrawElement(font, element);

        if (Selected != null)
        {
            var rect = RectOf(Selected);
            DrawRect(rect, Color.FromHtml("d7ffb0"), false, 2);
            var handle = new Rect2(rect.End - Vector2.One * 7, Vector2.One * 14);
            DrawRect(handle, Color.FromHtml("d7ffb0"));
        }
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawElement(Font font, UiElement element)
    {
        var rect = RectOf(element);
        var color = Color.FromHtml(element.Color);
        switch (element.Kind)
        {
            case "panel":
                var fill = color; fill.A = .35f;
                DrawRect(rect, fill);
                DrawRect(rect, color, false, 1.5f);
                break;
            case "button":
                var body = color; body.A = .16f;
                DrawRect(rect, body);
                DrawRect(rect, color, false, 2f);
                DrawText(font, element, color);
                break;
            case "image":
                var texture = Texture(element.Image);
                if (texture != null) DrawTextureRect(texture, rect, false);
                else
                {
                    var placeholder = color; placeholder.A = .12f;
                    DrawRect(rect, placeholder);
                    DrawRect(rect, color, false, 1.5f);
                    DrawString(font, rect.Position + new Vector2(8, 22), "缺图", fontSize: 14, modulate: color);
                }
                break;
            case "bar":
                DrawRect(rect, Color.FromHtml("0a130c"));
                DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X * .62f, rect.Size.Y)), color);
                break;
            case "roomlist":
                DrawRoomList(font, element, color);
                break;
            case "arena":
                DrawRect(rect, Color.FromHtml("17211c"));
                DrawRect(rect, Color.FromHtml("526046"), false, 1);
                DrawString(font, rect.Position + new Vector2(rect.Size.X / 2 - 18, rect.Size.Y / 2), "战场", fontSize: 20, modulate: Color.FromHtml("66755a"));
                break;
            case "minimap":
                for (int gy = 0; gy < 9; gy++)
                for (int gx = 0; gx < 9; gx++)
                    DrawRect(new Rect2(rect.Position + new Vector2(gx * 9, gy * 9), new Vector2(8, 8)), Color.FromHtml("253421"), false);
                break;
            case "shade":
                DrawRect(rect, new Color(0, .02f, .01f, .55f));
                DrawRect(rect, Color.FromHtml("526046"), false, 1);
                break;
            default:
                if (element.Kind.StartsWith("card_")) DrawCard(font, element, color);
                else if (element.Kind.StartsWith("modal_")) DrawModalPlaceholder(font, element, color);
                else DrawText(font, element, color);
                break;
        }
    }

    private void DrawText(Font font, UiElement element, Color color)
    {
        var text = DisplayText(element);
        if (string.IsNullOrEmpty(text)) return;
        var lines = text.Split('\n');
        float lineHeight = element.FontSize * 1.28f;
        float top = element.Y + (element.Height - lines.Length * lineHeight) / 2 + element.FontSize * .82f;
        for (int i = 0; i < lines.Length; i++)
        {
            var size = font.GetStringSize(lines[i], fontSize: element.FontSize);
            float x = element.Align switch
            {
                "center" => element.X + (element.Width - size.X) / 2,
                "right" => element.X + element.Width - size.X,
                _ => element.X
            };
            DrawString(font, new Vector2(x, top + i * lineHeight), lines[i], fontSize: element.FontSize, modulate: color);
        }
    }

    private static string DisplayText(UiElement element)
    {
        if (!string.IsNullOrEmpty(element.Text)) return element.Text;
        if (!string.IsNullOrEmpty(element.Binding))
        {
            int index = Array.IndexOf(UiDatabase.Bindings, element.Binding);
            return index >= 0 ? "〔" + UiDatabase.BindingNames[index] + "〕" : element.Binding;
        }
        if (!string.IsNullOrEmpty(element.Action))
        {
            int index = Array.IndexOf(UiDatabase.Actions, element.Action);
            return index >= 0 ? UiDatabase.ActionNames[index] : element.Action;
        }
        return "";
    }

    private void DrawRoomList(Font font, UiElement element, Color color)
    {
        var rooms = BloxDungoen.Assets.AssetDatabase.Rooms;
        float rowHeight = rooms.Count == 0 ? 30 : MathF.Min(36, element.Height / rooms.Count);
        if (rooms.Count == 0)
        {
            DrawString(font, new Vector2(element.X, element.Y + 14), "未配置房间", fontSize: 12, modulate: Color.FromHtml("6b7c64"));
            return;
        }
        for (int i = 0; i < rooms.Count; i++)
        {
            float y = element.Y + i * rowHeight;
            DrawString(font, new Vector2(element.X, y + 14), $"{i + 1:00}   {rooms[i].Name}", fontSize: 14, modulate: color);
            if (rowHeight >= 26) DrawString(font, new Vector2(element.X + 26, y + 28), rooms[i].Kind, fontSize: 10, modulate: Color.FromHtml("5f705b"));
        }
    }

    private void DrawModalPlaceholder(Font font, UiElement element, Color color)
    {
        var rect = RectOf(element);
        DrawRect(rect, Color.FromHtml("172019"));
        DrawRect(rect, Color.FromHtml("526046"), false, 1.5f);
        DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 3)), color);
        string name = element.Kind switch
        {
            "modal_build" => "组装弹窗",
            "modal_tech" => "科技弹窗",
            "modal_passives" => "被动弹窗",
            "modal_pause" => "暂停弹窗",
            "modal_leave" => "路线弹窗",
            _ => "结算弹窗"
        };
        DrawString(font, rect.Position + new Vector2(16, 30), name, fontSize: 16, modulate: color);
        DrawString(font, rect.Position + new Vector2(16, 52), "游戏内由代码填充内容，位置和尺寸由这里决定", fontSize: 11, modulate: Color.FromHtml("6b7c64"));
    }

    private void DrawCard(Font font, UiElement element, Color color)
    {
        var rect = RectOf(element);
        DrawRect(rect, Color.FromHtml("0b140e"));
        DrawRect(rect, Color.FromHtml("3c4e37"), false, 1);
        string title = element.Kind switch
        {
            "card_energy" => "能量",
            "card_structure" => "结构",
            "card_weapons" => "火力",
            _ => "机动"
        };
        var origin = new Vector2(element.X, element.Y);
        DrawString(font, origin + new Vector2(12, 17), title, fontSize: 11, modulate: color);
        DrawString(font, origin + new Vector2(12, 43), "36 / 36", fontSize: 21, modulate: Color.FromHtml("d7dfd0"));
        DrawRect(new Rect2(origin + new Vector2(12, 52), new Vector2(element.Width - 24, 5)), Color.FromHtml("050b07"));
        DrawRect(new Rect2(origin + new Vector2(12, 52), new Vector2((element.Width - 24) * .62f, 5)), color);
    }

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
}
#endif
