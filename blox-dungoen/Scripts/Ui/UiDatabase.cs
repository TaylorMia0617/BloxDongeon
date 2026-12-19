using Godot;
using System.Text.Json;
using System.Text.RegularExpressions;
using GFileAccess = Godot.FileAccess;

namespace BloxDungoen.Ui;

/// <summary>页面上的一个界面元素。坐标基于 1440×900 设计稿，运行时按窗口等比缩放。</summary>
public sealed class UiElement
{
    public string Id { get; set; } = "";
    /// <summary>panel / label / button / image / bar / roomlist / arena / minimap / card_*。</summary>
    public string Kind { get; set; } = "panel";
    public string Text { get; set; } = "";
    public string Image { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; } = 200;
    public float Height { get; set; } = 60;
    public int FontSize { get; set; } = 18;
    public string Color { get; set; } = "d7dfd0";
    public string Align { get; set; } = "left"; // left / center / right
    /// <summary>按钮行为，见 UiDatabase.Actions。</summary>
    public string Action { get; set; } = "";
    /// <summary>动态文字 / 进度条取值的来源，见 UiDatabase.Bindings。</summary>
    public string Binding { get; set; } = "";
    /// <summary>显示条件，见 UiDatabase.Conditions；留空表示始终显示。</summary>
    public string VisibleWhen { get; set; } = "";
    /// <summary>按钮使用高亮配色（主操作）。</summary>
    public bool Primary { get; set; }
    /// <summary>字体槽位（见 ui.json 的 fonts）；留空表示正文。</summary>
    public string Font { get; set; } = "";
}

/// <summary>一个字体槽位：字体文件路径（相对 Assets/Fonts 或 res://）+ 缺字回退的系统字体名。</summary>
public sealed class UiFontSlot
{
    public string Path { get; set; } = "";
    public string[] Fallback { get; set; } = ["Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI"];
}

public sealed class UiPage
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>绑定到哪个游戏状态：hangar / combat / clear / result；留空表示任意状态。</summary>
    public string State { get; set; } = "";
    public string Background { get; set; } = "";
    public List<UiElement> Elements { get; set; } = new();
}

public sealed class UiFile
{
    public int Version { get; set; } = 1;
    /// <summary>字体槽位：body 是正文，display 是标题；其它名字都可以自定义。</summary>
    public Dictionary<string, UiFontSlot> Fonts { get; set; } = new();
    public List<UiPage> Pages { get; set; } = new();
}

/// <summary>
/// 界面数据：全部页面与元素都来自 Assets/Data/ui.json，代码里没有内置布局。
/// 没有文件或文件为空时 Pages 为空 —— 运行时就只剩空画布，由资产工坊负责填写。
/// </summary>
public static class UiDatabase
{
    public const string Path = "res://Assets/Data/ui.json";
    public const float PageWidth = 1440, PageHeight = 900;

    public static readonly string[] Kinds =
    [
        "panel", "label", "button", "image", "bar", "roomlist", "arena", "minimap",
        "card_energy", "card_structure", "card_weapons", "card_mobility",
        "card_vehicle", "card_reload", "shade",
        "modal_build", "modal_tech", "modal_passives", "modal_pause", "modal_leave", "modal_result"
    ];
    public static readonly string[] KindNames =
    [
        "面板", "文字", "按钮", "图片", "进度条", "房间列表", "战场", "结构缩略",
        "能量卡", "结构卡", "火力卡", "机动卡", "载具状态卡", "装填卡", "遮罩",
        "组装弹窗", "科技弹窗", "被动弹窗", "暂停弹窗", "路线弹窗", "结算弹窗"
    ];
    public static readonly string[] States = ["", "menu", "hangar", "combat", "clear", "result", "build", "tech", "passives", "pause", "leave"];
    public static readonly string[] StateNames = ["任意状态", "开始页", "机库", "战斗", "清房/功能房", "结算", "组装弹窗", "科技弹窗", "被动弹窗", "暂停弹窗", "路线弹窗"];
    public static readonly string[] Actions =
    [
        "begin", "start", "build", "tech", "passives", "pause", "leave", "repair", "result_hub", "quit"
    ];
    public static readonly string[] ActionNames =
    [
        "进入机库", "开始远征", "打开组装", "打开科技", "打开被动", "暂停/设置", "下一间", "整修", "返回机库", "退出游戏"
    ];
    public static readonly string[] Bindings =
    [
        "points", "scrap", "energy", "room_name", "room_sector", "room_desc", "scene", "clock",
        "modules", "inventory", "passives", "hp_text", "core_text", "context_title", "context_text",
        "message", "save", "hp", "core", "boss", "wave", "wave_hint", "clear_banner", "clear_hint", "boss_name"
    ];
    public static readonly string[] BindingNames =
    [
        "永久研究点", "废料", "能量文本", "房间名", "房间编号", "房间描述", "区域标题", "计时/击破",
        "模块与容量", "仓库", "被动", "总生命文本", "核心生命文本", "指令标题", "指令说明",
        "提示消息", "存档状态", "总生命条（进度条）", "核心生命条（进度条）", "首领生命条（进度条）",
        "波次", "增援倒计时", "肃清横幅", "肃清提示", "首领名"
    ];
    /// <summary>进度条可用的绑定。</summary>
    public static readonly string[] BarBindings = ["hp", "core", "energy", "boss"];
    public static readonly string[] Conditions =
    [
        "hangar", "in_run", "clear", "functional", "research", "battle", "boss"
    ];
    public static readonly string[] ConditionNames =
    [
        "机库", "远征中", "已清房", "功能房", "研究房", "战斗房", "首领房"
    ];

    public static List<UiPage> Pages { get; } = new();
    /// <summary>ui.json 里的字体槽位；Key 是槽位名。</summary>
    public static Dictionary<string, UiFontSlot> Fonts { get; } = new(StringComparer.Ordinal);
    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        Load();
    }

    public static void Load()
    {
        Pages.Clear();
        Fonts.Clear();
        try
        {
            using var file = GFileAccess.Open(Path, GFileAccess.ModeFlags.Read);
            if (file != null)
            {
                var parsed = JsonSerializer.Deserialize<UiFile>(file.GetAsText(), Assets.AssetJson.Options);
                if (parsed?.Fonts != null)
                    foreach (var (name, slot) in parsed.Fonts) Fonts[name] = slot;
                if (parsed?.Pages != null)
                    foreach (var page in parsed.Pages)
                    {
                        if (string.IsNullOrWhiteSpace(page.State)) page.State = InferState(page.Id);
                        Pages.Add(page);
                    }
            }
        }
        catch (Exception e)
        {
            GD.PushError($"界面布局解析失败：{e.Message}\n已按空白界面运行。");
        }
        _loaded = true;
        FontLibrary.Reload();
    }

    private static string InferState(string id) => id switch
    {
        "home" => "hangar",
        "room" => "clear",
        "combat" => "combat",
        _ => ""
    };

    /// <summary>取某个状态使用的页面：精确匹配优先，其次任意状态页面；都没有就返回 null（空白）。</summary>
    public static UiPage? PageFor(string state)
    {
        EnsureLoaded();
        return Pages.LastOrDefault(p => p.State == state) ?? Pages.FirstOrDefault(p => string.IsNullOrEmpty(p.State));
    }

    public static bool Save(out List<string> errors)
    {
        errors = Validate();
        if (errors.Count > 0) return false;
        var dir = ProjectSettings.GlobalizePath("res://Assets/Data");
        Directory.CreateDirectory(dir);
        using var file = GFileAccess.Open(Path, GFileAccess.ModeFlags.Write);
        if (file == null) throw new IOException($"无法写入 {Path}：{GFileAccess.GetOpenError()}");
        file.StoreString(JsonSerializer.Serialize(new UiFile { Fonts = new(Fonts), Pages = Pages }, Assets.AssetJson.Options) + "\n");
        return true;
    }

    public static List<string> Validate()
    {
        var errors = new List<string>();
        var pageIds = new HashSet<string>();
        var pattern = new Regex("^[a-z][a-z0-9_-]*$");
        foreach (var (name, slot) in Fonts)
        {
            if (!pattern.IsMatch(name)) errors.Add($"字体槽位 \"{name}\"：只能用小写字母、数字、- 或 _");
            if (!string.IsNullOrEmpty(slot.Path) && !Regex.IsMatch(slot.Path, @"\.(ttf|otf|woff2?|ttc)$", RegexOptions.IgnoreCase))
                errors.Add($"字体槽位 {name}：路径需要是 ttf / otf / woff / woff2");
        }
        foreach (var page in Pages)
        {
            if (string.IsNullOrWhiteSpace(page.Id)) errors.Add("页面：id 不能为空");
            else if (!pattern.IsMatch(page.Id)) errors.Add($"页面 \"{page.Id}\"：id 只能用小写字母、数字、_ 或 -");
            else if (!pageIds.Add(page.Id)) errors.Add($"页面 \"{page.Id}\"：id 重复");
            if (string.IsNullOrWhiteSpace(page.Name)) errors.Add($"页面 {page.Id}：名称不能为空");
            if (!States.Contains(page.State ?? "")) errors.Add($"页面 {page.Id}：状态 \"{page.State}\" 不存在");

            var ids = new HashSet<string>();
            int arenas = 0, modals = 0;
            foreach (var element in page.Elements)
            {
                if (string.IsNullOrWhiteSpace(element.Id)) errors.Add($"页面 {page.Id}：元素 id 不能为空");
                else if (!ids.Add(element.Id)) errors.Add($"页面 {page.Id}：元素 id \"{element.Id}\" 重复");
                if (!Kinds.Contains(element.Kind)) errors.Add($"页面 {page.Id} 元素 {element.Id}：类型 \"{element.Kind}\" 不存在");
                if (element.Kind == "arena" && ++arenas > 1) errors.Add($"页面 {page.Id}：只能有一个战场元素");
                if (element.Kind.StartsWith("modal_") && ++modals > 1) errors.Add($"页面 {page.Id}：只能有一个弹窗容器");
                if (element.Width <= 0 || element.Height <= 0) errors.Add($"页面 {page.Id} 元素 {element.Id}：宽高必须大于 0");
                if (element.FontSize < 6) errors.Add($"页面 {page.Id} 元素 {element.Id}：字号不能小于 6");
                if (element.X < -PageWidth || element.X > PageWidth || element.Y < -PageHeight || element.Y > PageHeight)
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：位置超出 1440×900 画布");
                if (element.Kind is "label" or "button" && string.IsNullOrWhiteSpace(element.Text) && string.IsNullOrWhiteSpace(element.Binding))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：文字元素需要文本或绑定");
                if (!string.IsNullOrEmpty(element.Action) && !Actions.Contains(element.Action))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：按钮行为 \"{element.Action}\" 不存在");
                if (!string.IsNullOrEmpty(element.Binding) && !Bindings.Contains(element.Binding))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：绑定 \"{element.Binding}\" 不存在");
                if (element.Kind == "bar" && !BarBindings.Contains(element.Binding))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：进度条绑定只能是 hp / core / energy / boss");
                if (element.Kind != "bar" && element.Binding is "hp" or "core" or "boss")
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：绑定 \"{element.Binding}\" 只能用于进度条");
                if (!string.IsNullOrEmpty(element.VisibleWhen) && !Conditions.Contains(element.VisibleWhen))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：显示条件 \"{element.VisibleWhen}\" 不存在");
                if (!string.IsNullOrEmpty(element.Font) && !Fonts.ContainsKey(element.Font))
                    errors.Add($"页面 {page.Id} 元素 {element.Id}：字体槽位 \"{element.Font}\" 不存在");
            }
        }
        return errors;
    }
}
