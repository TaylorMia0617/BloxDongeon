#if TOOLS
using BloxDungoen.Assets;
using Godot;

/// <summary>怪物拼装网格：9×9，核心固定在中心，点格子放置/移除部件。</summary>
[Tool]
public partial class AssetForgeMonsterGrid : Control
{
    public const int GridMin = -4, GridMax = 4;
    private const float Cell = 38f;

    public List<MonsterPart> Parts { get; private set; } = new();
    public string Selected { get; set; } = "";
    public Action? Changed;

    private Vector2I? _hover;
    private readonly Dictionary<string, Texture2D?> _textures = new();

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2((GridMax - GridMin + 1) * Cell + 20, (GridMax - GridMin + 1) * Cell + 20);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
    }

    public void SetParts(List<MonsterPart> parts)
    {
        Parts = parts;
        QueueRedraw();
    }

    private Vector2 Origin => (Size - Vector2.One * (GridMax - GridMin + 1) * Cell) / 2;
    private Vector2 CellTopLeft(int x, int y) => Origin + new Vector2((x - GridMin) * Cell, (y - GridMin) * Cell);

    private Vector2I? CellAt(Vector2 position)
    {
        var local = position - Origin;
        if (local.X < 0 || local.Y < 0) return null;
        int x = GridMin + (int)(local.X / Cell), y = GridMin + (int)(local.Y / Cell);
        if (x > GridMax || y > GridMax) return null;
        return new Vector2I(x, y);
    }

    private static (int Size, string Color, string Glyph, string Image) Info(string asset)
    {
        var split = asset.Split(':', 2);
        if (split.Length != 2) return (1, "526046", "?", "");
        if (split[0] == "block")
        {
            var b = AssetDatabase.Blocks.FirstOrDefault(x => x.Id == split[1]);
            return b == null ? (1, "526046", "?", "") : (b.Size, b.Color, string.IsNullOrEmpty(b.Glyph) ? "块" : b.Glyph, b.Image);
        }
        if (split[0] == "turret")
        {
            var t = AssetDatabase.Turrets.FirstOrDefault(x => x.Id == split[1]);
            return t == null ? (1, "526046", "?", "") : (t.Size, t.Color, string.IsNullOrEmpty(t.Glyph) ? "炮" : t.Glyph, t.Image);
        }
        return (1, "526046", "?", "");
    }

    private Dictionary<Vector2I, MonsterPart> Occupied()
    {
        var map = new Dictionary<Vector2I, MonsterPart>();
        foreach (var part in Parts)
        {
            int size = Info(part.Asset).Size;
            for (int dx = 0; dx < size; dx++)
            for (int dy = 0; dy < size; dy++)
                map[new Vector2I(part.X + dx, part.Y + dy)] = part;
        }
        return map;
    }

    private bool CanPlace(string asset, int x, int y, Dictionary<Vector2I, MonsterPart> occupied)
    {
        int size = Info(asset).Size;
        if (x < GridMin || y < GridMin || x + size - 1 > GridMax || y + size - 1 > GridMax) return false;
        bool touches = false;
        for (int dx = 0; dx < size; dx++)
        for (int dy = 0; dy < size; dy++)
        {
            var cell = new Vector2I(x + dx, y + dy);
            if (occupied.ContainsKey(cell)) return false;
            foreach (var (ox, oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (occupied.ContainsKey(new Vector2I(cell.X + ox, cell.Y + oy))) touches = true;
        }
        return touches;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            var next = CellAt(motion.Position);
            if (next != _hover) { _hover = next; QueueRedraw(); }
            return;
        }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return;
        var cell = CellAt(click.Position);
        if (cell == null) return;
        var occupied = Occupied();
        if (occupied.TryGetValue(cell.Value, out var existing))
        {
            if (existing.Asset == "block:core") return;
            Parts.Remove(existing);
            Changed?.Invoke();
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (string.IsNullOrWhiteSpace(Selected) || Selected == "block:core") return;
        if (!CanPlace(Selected, cell.Value.X, cell.Value.Y, occupied))
        {
            AcceptEvent();
            return;
        }
        Parts.Add(new MonsterPart { Asset = Selected, X = cell.Value.X, Y = cell.Value.Y });
        Changed?.Invoke();
        QueueRedraw();
        AcceptEvent();
    }

    public override void _Draw()
    {
        var board = new Rect2(Origin - Vector2.One * 4, Vector2.One * ((GridMax - GridMin + 1) * Cell + 8));
        DrawRect(board, Color.FromHtml("161d17"));
        DrawRect(board, Color.FromHtml("3d4c38"), false, 1f);

        var gridColor = Color.FromHtml("2b3729");
        for (int i = 0; i <= GridMax - GridMin + 1; i++)
        {
            float offset = i * Cell;
            DrawLine(new Vector2(Origin.X + offset, Origin.Y), new Vector2(Origin.X + offset, Origin.Y + (GridMax - GridMin + 1) * Cell), gridColor);
            DrawLine(new Vector2(Origin.X, Origin.Y + offset), new Vector2(Origin.X + (GridMax - GridMin + 1) * Cell, Origin.Y + offset), gridColor);
        }

        if (_hover is { } hover)
        {
            var topLeft = CellTopLeft(hover.X, hover.Y);
            var color = Occupied().ContainsKey(hover) ? new Color(1f, .45f, .35f, .12f) : new Color(.7f, 1f, .6f, .10f);
            DrawRect(new Rect2(topLeft, Vector2.One * Cell), color);
        }

        foreach (var part in Parts)
        {
            var (size, color, glyph, image) = Info(part.Asset);
            var rect = new Rect2(CellTopLeft(part.X, part.Y) + Vector2.One * 1.5f, Vector2.One * (size * Cell - 3));
            var fill = Color.FromHtml(color);
            fill.A = part.Asset == "block:core" ? .55f : .38f;
            DrawRect(rect, fill);
            DrawRect(rect, Color.FromHtml(color), false, 1.5f);

            var texture = Texture(image);
            if (texture != null) DrawTextureRect(texture, rect.Grow(-4), false);
            else
            {
                var font = GetThemeDefaultFont();
                var textSize = font.GetStringSize(glyph, fontSize: 15);
                DrawString(font, rect.Position + (rect.Size - textSize) / 2 + new Vector2(0, textSize.Y), glyph, fontSize: 15, modulate: Color.FromHtml(color));
            }

            if (part.Asset.StartsWith("turret:"))
            {
                var muzzle = rect.Position + new Vector2(rect.Size.X - 9, 7);
                DrawRect(new Rect2(muzzle, new Vector2(5, 2)), Color.FromHtml("d7dfd0"));
            }
        }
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
