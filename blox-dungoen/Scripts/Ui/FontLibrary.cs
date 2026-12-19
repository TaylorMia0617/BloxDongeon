using Godot;

namespace BloxDungoen.Ui;

/// <summary>
/// 字体库：从 ui.json 的 fonts 读取槽位（body / display / …），加载 Assets/Fonts 下的字体文件。
/// 文件缺失或损坏时退回系统字体，启动不失败；每个字体都挂系统字体作为缺字回退。
/// </summary>
public static class FontLibrary
{
    public const string InternalRoot = "res://Assets/Fonts/";
    /// <summary>系统字体候选，既是缺省正文字体，也是所有字体文件的缺字回退。</summary>
    public static readonly string[] SystemNames = ["Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI"];

    private static readonly Dictionary<string, Font> Slots = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Warned = new(StringComparer.Ordinal);
    private static Font? _system;

    /// <summary>正文字体（槽位 body），没有配置时就是系统字体。</summary>
    public static Font Body => Slots.TryGetValue("body", out var font) ? font : SystemDefault;

    /// <summary>标题字体（槽位 display），没有配置时退回正文字体。</summary>
    public static Font Display => Slots.TryGetValue("display", out var font) ? font : Body;

    public static Font SystemDefault => _system ??= new SystemFont
    {
        FontNames = SystemNames,
        AllowSystemFallback = true,
        MultichannelSignedDistanceField = false
    };

    public static IEnumerable<string> LoadedSlots => Slots.Keys;

    /// <summary>按 ui.json 的 fonts 重建全部槽位。可重复调用（F5 重载界面时会用到）。</summary>
    public static void Reload()
    {
        Slots.Clear();
        Warned.Clear();
        _system = null;
        foreach (var (name, config) in UiDatabase.Fonts)
        {
            var font = Load(name, config);
            if (font != null) Slots[name] = font;
        }
        if (!Slots.ContainsKey("body")) Slots["body"] = SystemDefault;
    }

    /// <summary>取某个槽位的字体；空槽位或未知槽位一律回退到正文。</summary>
    public static Font Resolve(string slot) =>
        string.IsNullOrEmpty(slot) ? Body
        : Slots.TryGetValue(slot, out var font) ? font
        : Body;

    private static Font? Load(string slot, UiFontSlot config)
    {
        var fallbacks = BuildFallbacks(config.Fallback);
        if (string.IsNullOrWhiteSpace(config.Path))
        {
            // 只配置了系统字体名，没有外部文件。
            return new SystemFont { FontNames = config.Fallback.Length > 0 ? config.Fallback : SystemNames, AllowSystemFallback = true };
        }

        var path = config.Path;
        if (!path.StartsWith("res://")) path = InternalRoot + path;
        try
        {
            if (ResourceLoader.Exists(path))
            {
                var file = GD.Load<FontFile>(path);
                if (file != null)
                {
                    // 字体文件缺字时（比如只放了拉丁子集）继续用系统字体补中日韩。
                    foreach (var fallback in fallbacks) file.Fallbacks.Add(fallback);
                    return file;
                }
            }
            else
            {
                // 没被编辑器导入过也尝试动态加载，避免必须先进一次编辑器。
                var absolute = ProjectSettings.GlobalizePath(path);
                if (System.IO.File.Exists(absolute))
                {
                    var file = new FontFile();
                    var error = file.LoadDynamicFont(absolute);
                    if (error == Error.Ok)
                    {
                        foreach (var fallback in fallbacks) file.Fallbacks.Add(fallback);
                        return file;
                    }
                }
            }
        }
        catch (Exception e)
        {
            Warn(slot, $"加载失败：{e.Message}");
            return null;
        }

        Warn(slot, $"找不到字体文件 {path}（已退回系统字体）");
        return null;
    }

    private static List<Font> BuildFallbacks(string[] names)
    {
        var list = new List<Font>();
        if (names.Length == 0) return list;
        list.Add(new SystemFont { FontNames = names, AllowSystemFallback = true });
        return list;
    }

    private static void Warn(string slot, string message)
    {
        if (!Warned.Add(slot + message)) return;
        GD.PushWarning($"字体槽位 {slot}：{message}");
    }
}
