#if TOOLS
using BloxDungoen.Assets;
using BloxDungoen.Ui;
using Godot;

/// <summary>编辑器停靠面板：方块 / 炮塔 / 怪物 三个页签，读写 Assets/Data/*.json。</summary>
[Tool]
public partial class AssetForgeDock : VBoxContainer
{
    private Label _status = null!;
    private TabContainer _tabs = null!;

    private ItemList _blockList = null!;
    private LineEdit _blockId = null!, _blockName = null!, _blockColor = null!, _blockGlyph = null!, _blockImagePath = null!;
    private TextureRect _blockPreview = null!;
    private OptionButton _blockType = null!;
    private SpinBox _blockHp = null!, _blockWeight = null!, _blockDefense = null!, _blockSize = null!;
    private SpinBox _blockSupply = null!, _blockSpeedBonus = null!, _blockEfficiency = null!, _blockDemand = null!;
    private int _blockIndex = -1;

    private ItemList _turretList = null!;
    private LineEdit _turretId = null!, _turretName = null!, _turretColor = null!, _turretGlyph = null!, _turretImagePath = null!, _turretHeadImagePath = null!;
    private TextureRect _turretPreview = null!, _turretHeadPreview = null!;
    private OptionButton _turretMode = null!;
    private SpinBox _turretHp = null!, _turretWeight = null!, _turretInterval = null!, _turretDamage = null!;
    private SpinBox _turretMagazine = null!, _turretReload = null!, _turretSpread = null!, _turretEnergyCost = null!;
    private SpinBox _turretSpeed = null!, _turretLife = null!, _turretRadius = null!, _turretPellets = null!, _turretSize = null!;
    private int _turretIndex = -1;

    private ItemList _monsterList = null!, _monsterBlocks = null!, _monsterTurrets = null!;
    private AssetForgeMonsterGrid _monsterGrid = null!;
    private LineEdit _monsterId = null!, _monsterName = null!, _monsterImagePath = null!;
    private TextureRect _monsterPreview = null!;
    private SpinBox _monsterHp = null!, _monsterSpeed = null!, _monsterWeight = null!;
    private int _monsterIndex = -1;

    private EditorFileDialog _imageDialog = null!;
    private Action<string>? _imageTarget;
    private bool _syncing;

    private OptionButton _uiPageSelect = null!;
    private AssetForgeUiCanvas _uiCanvas = null!;
    private ItemList _uiList = null!;
    private OptionButton _uiKind = null!, _uiType = null!, _uiAlign = null!, _uiPageState = null!;
    private OptionButton _uiAction = null!, _uiBinding = null!, _uiVisible = null!;
    private CheckBox _uiPrimary = null!;
    private LineEdit _uiId = null!, _uiText = null!, _uiImage = null!, _uiColor = null!;
    private SpinBox _uiX = null!, _uiY = null!, _uiWidth = null!, _uiHeight = null!, _uiFont = null!;
    private UiPage? _uiPage;

    public override void _Ready()
    {
        AssetDatabase.EnsureLoaded();
        UiDatabase.EnsureLoaded();
        CustomMinimumSize = new Vector2(340, 420);
        BuildHeader();
        _tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        AddChild(_tabs);
        BuildBlocksTab();
        BuildTurretsTab();
        BuildMonstersTab();
        BuildUiTab();
        BuildImageDialog();
        RefreshBlocks(); RefreshTurrets(); RefreshMonsters(); RefreshMonsterPalette(); RefreshUiPages();
        SyncBlock(0); SyncTurret(0); SyncMonster(0);
        GD.Print($"[AssetForge] 面板就绪：{AssetDatabase.Blocks.Count} 方块 / {AssetDatabase.Turrets.Count} 炮塔 / {AssetDatabase.Monsters.Count} 怪物");
    }

    private void BuildHeader()
    {
        var bar = new HBoxContainer();
        var title = new Label { Text = "资产工坊" };
        title.AddThemeFontSizeOverride("font_size", 15);
        bar.AddChild(title);
        bar.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var save = new Button { Text = "保存全部" };
        save.Pressed += SaveAll;
        bar.AddChild(save);
        var reload = new Button { Text = "重新载入" };
        reload.Pressed += ReloadAll;
        bar.AddChild(reload);
        AddChild(bar);
        _status = new Label
        {
            Text = "编辑后点“保存全部”写入 Assets/Data/*.json。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _status.AddThemeColorOverride("font_color", new Color(.72f, .78f, .7f));
        AddChild(_status);
    }

    // ---------- tabs ----------

    private VBoxContainer NewTab(string name)
    {
        var root = new VBoxContainer { Name = name };
        root.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        root.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _tabs.AddChild(root);
        return root;
    }

    private static ScrollContainer NewScroll()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        return scroll;
    }

    private static GridContainer NewGrid()
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 6);
        return grid;
    }

    private static Label RowLabel(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };

    private static void Row(GridContainer grid, string label, Control control)
    {
        grid.AddChild(RowLabel(label));
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        grid.AddChild(control);
    }

    private static SpinBox Number(double value, double min = 0, double max = 1_000_000, double step = 1)
        => new() { Value = value, MinValue = min, MaxValue = max, Step = step };

    private static LineEdit Text(string value = "") => new() { Text = value };

    // ---------- 方块 ----------

    private void BuildBlocksTab()
    {
        var root = NewTab("方块");

        var listRow = new HBoxContainer();
        _blockList = new ItemList { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 110) };
        StyleList(_blockList);
        _blockList.ItemSelected += index => OnBlockSelected((int)index);
        listRow.AddChild(_blockList);
        var side = new VBoxContainer();
        side.AddChild(ActionButton("新建", NewBlock));
        side.AddChild(ActionButton("复制", DuplicateBlock));
        side.AddChild(ActionButton("删除", DeleteBlock));
        listRow.AddChild(side);
        root.AddChild(listRow);

        var scroll = NewScroll();
        root.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);

        var grid = NewGrid();
        form.AddChild(grid);

        _blockId = Text();
        Row(grid, "id", _blockId);
        _blockName = Text();
        Row(grid, "名称", _blockName);
        _blockType = new OptionButton();
        foreach (var (label, _) in BlockTypeNames()) _blockType.AddItem(label);
        Row(grid, "类型", _blockType);
        _blockHp = Number(100, 1);
        Row(grid, "生命", _blockHp);
        _blockWeight = Number(10);
        Row(grid, "重量", _blockWeight);
        _blockDefense = Number(0);
        Row(grid, "防御", _blockDefense);
        _blockSize = Number(1, 1, 2, 1);
        Row(grid, "尺寸", _blockSize);
        _blockSupply = Number(0);
        Row(grid, "能量供给(核心)", _blockSupply);
        _blockSpeedBonus = Number(0);
        Row(grid, "移速加成(引擎)", _blockSpeedBonus);
        _blockEfficiency = Number(0);
        Row(grid, "能量增效(能量块)", _blockEfficiency);
        _blockDemand = Number(0, 0, 1_000_000, .1);
        Row(grid, "能量负荷(引擎)", _blockDemand);
        _blockColor = Text();
        Row(grid, "颜色", _blockColor);
        _blockGlyph = Text();
        Row(grid, "字形", _blockGlyph);

        var image = new ImageField(
            () => PickImage(path => { _blockImagePath.Text = path; _blockPreview.Texture = LoadTexture(path); }),
            () => { _blockImagePath.Text = ""; _blockPreview.Texture = null; });
        _blockImagePath = image.Path;
        _blockPreview = image.Preview;
        form.AddChild(image.Root);
    }

    private void OnBlockSelected(int index)
    {
        if (_syncing) return;
        CommitBlock();
        SyncBlock(index);
    }

    private void RefreshBlocks()
    {
        _blockList.Clear();
        foreach (var b in AssetDatabase.Blocks) _blockList.AddItem($"{b.Name} · {b.Id}");
    }

    private void SyncBlock(int index)
    {
        if (index < 0 || index >= AssetDatabase.Blocks.Count) { _blockIndex = -1; return; }
        _blockIndex = index;
        var b = AssetDatabase.Blocks[index];
        _syncing = true;
        _blockId.Text = b.Id;
        _blockName.Text = b.Name;
        _blockType.Selected = (int)b.Type;
        _blockHp.Value = b.Hp;
        _blockWeight.Value = b.Weight;
        _blockDefense.Value = b.Defense;
        _blockSize.Value = b.Size;
        _blockSupply.Value = b.Supply;
        _blockSpeedBonus.Value = b.SpeedBonus;
        _blockEfficiency.Value = b.Efficiency;
        _blockDemand.Value = b.Demand;
        _blockColor.Text = b.Color;
        _blockGlyph.Text = b.Glyph;
        _blockImagePath.Text = b.Image;
        _blockPreview.Texture = LoadTexture(b.Image);
        _blockList.Select(index);
        _syncing = false;
    }

    private void CommitBlock()
    {
        if (_blockIndex < 0 || _blockIndex >= AssetDatabase.Blocks.Count) return;
        var b = AssetDatabase.Blocks[_blockIndex];
        b.Id = _blockId.Text.Trim();
        b.Name = _blockName.Text.Trim();
        b.Type = (BlockType)Math.Clamp(_blockType.Selected, 0, 4);
        b.Hp = (float)_blockHp.Value;
        b.Weight = (float)_blockWeight.Value;
        b.Defense = (float)_blockDefense.Value;
        b.Size = (int)_blockSize.Value;
        b.Supply = (float)_blockSupply.Value;
        b.SpeedBonus = (float)_blockSpeedBonus.Value;
        b.Efficiency = (float)_blockEfficiency.Value;
        b.Demand = (float)_blockDemand.Value;
        b.Color = _blockColor.Text.Trim();
        b.Glyph = _blockGlyph.Text.Trim();
        b.Image = _blockImagePath.Text.Trim();
        _blockList.SetItemText(_blockIndex, $"{b.Name} · {b.Id}");
    }

    private void NewBlock()
    {
        CommitBlock();
        var b = new BlockAsset
        {
            Id = UniqueId("block", AssetDatabase.Blocks.Select(x => x.Id)),
            Name = "新方块",
            Type = BlockType.Armor,
            Hp = 100,
            Weight = 8,
            Defense = 1,
            Size = 1,
            Color = "b5f58b",
            Glyph = "块"
        };
        AssetDatabase.Blocks.Add(b);
        RefreshBlocks();
        SyncBlock(AssetDatabase.Blocks.Count - 1);
        _status.Text = "已新建方块，编辑后点“保存全部”。";
    }

    private void DuplicateBlock()
    {
        CommitBlock();
        if (_blockIndex < 0) return;
        var b = AssetDatabase.Blocks[_blockIndex];
        var copy = new BlockAsset
        {
            Id = UniqueId(b.Id + "-copy", AssetDatabase.Blocks.Select(x => x.Id)),
            Name = b.Name + " 副本",
            Image = b.Image,
            Type = b.Type,
            Hp = b.Hp,
            Weight = b.Weight,
            Defense = b.Defense,
            Size = b.Size,
            Color = b.Color,
            Glyph = b.Glyph,
            Supply = b.Supply,
            SpeedBonus = b.SpeedBonus,
            Efficiency = b.Efficiency,
            Demand = b.Demand
        };
        AssetDatabase.Blocks.Add(copy);
        RefreshBlocks();
        SyncBlock(AssetDatabase.Blocks.Count - 1);
    }

    private void DeleteBlock()
    {
        if (_blockIndex < 0) return;
        AssetDatabase.Blocks.RemoveAt(_blockIndex);
        RefreshBlocks();
        SyncBlock(Math.Min(_blockIndex, AssetDatabase.Blocks.Count - 1));
        _status.Text = AssetDatabase.Blocks.Count == 0 ? "方块已清空：游戏会用空白载具启动。" : "方块已删除，点“保存全部”写入。";
    }

    // ---------- 炮塔 ----------

    private void BuildTurretsTab()
    {
        var root = NewTab("炮塔");

        var listRow = new HBoxContainer();
        _turretList = new ItemList { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 110) };
        StyleList(_turretList);
        _turretList.ItemSelected += index => OnTurretSelected((int)index);
        listRow.AddChild(_turretList);
        var side = new VBoxContainer();
        side.AddChild(ActionButton("新建", NewTurret));
        side.AddChild(ActionButton("复制", DuplicateTurret));
        side.AddChild(ActionButton("删除", DeleteTurret));
        listRow.AddChild(side);
        root.AddChild(listRow);

        var scroll = NewScroll();
        root.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);
        var grid = NewGrid();
        form.AddChild(grid);

        _turretId = Text();
        Row(grid, "id", _turretId);
        _turretName = Text();
        Row(grid, "名称", _turretName);
        _turretHp = Number(75, 1);
        Row(grid, "生命", _turretHp);
        _turretWeight = Number(6);
        Row(grid, "重量", _turretWeight);
        _turretInterval = Number(.5, .01, 60, .01);
        Row(grid, "攻击间隔(秒)", _turretInterval);
        _turretDamage = Number(10, 0);
        Row(grid, "攻击", _turretDamage);
        _turretMode = new OptionButton();
        foreach (var mode in new[] { "自动 auto", "半自动 semi", "爆发 burst" }) _turretMode.AddItem(mode);
        Row(grid, "攻击方式", _turretMode);
        _turretMagazine = Number(10, 1);
        Row(grid, "弹夹量", _turretMagazine);
        _turretReload = Number(1.5, 0, 60, .1);
        Row(grid, "装填时间(秒)", _turretReload);
        _turretSpread = Number(.03, 0, 3.14, .01);
        Row(grid, "散布(rad)", _turretSpread);
        _turretEnergyCost = Number(.5, 0);
        Row(grid, "发射能耗", _turretEnergyCost);
        _turretSpeed = Number(700, 1);
        Row(grid, "弹速", _turretSpeed);
        _turretLife = Number(1.6, .05, 30, .05);
        Row(grid, "弹丸寿命(秒)", _turretLife);
        _turretRadius = Number(2.5, .1, 64, .1);
        Row(grid, "弹丸半径", _turretRadius);
        _turretPellets = Number(1, 1, 64, 1);
        Row(grid, "弹丸数", _turretPellets);
        _turretSize = Number(1, 1, 2, 1);
        Row(grid, "尺寸", _turretSize);
        _turretColor = Text();
        Row(grid, "颜色", _turretColor);
        _turretGlyph = Text();
        Row(grid, "字形", _turretGlyph);

        form.AddChild(new Label { Text = "底座图片（随车体旋转）" });
        var image = new ImageField(
            () => PickImage(path => { _turretImagePath.Text = path; _turretPreview.Texture = LoadTexture(path); }),
            () => { _turretImagePath.Text = ""; _turretPreview.Texture = null; });
        _turretImagePath = image.Path;
        _turretPreview = image.Preview;
        form.AddChild(image.Root);

        form.AddChild(new Label { Text = "上层图片（只随瞄准旋转）" });
        var head = new ImageField(
            () => PickImage(path => { _turretHeadImagePath.Text = path; _turretHeadPreview.Texture = LoadTexture(path); }),
            () => { _turretHeadImagePath.Text = ""; _turretHeadPreview.Texture = null; });
        _turretHeadImagePath = head.Path;
        _turretHeadPreview = head.Preview;
        form.AddChild(head.Root);
    }

    private void OnTurretSelected(int index)
    {
        if (_syncing) return;
        CommitTurret();
        SyncTurret(index);
    }

    private void RefreshTurrets()
    {
        _turretList.Clear();
        foreach (var t in AssetDatabase.Turrets) _turretList.AddItem($"{t.Name} · {t.Id}");
    }

    private void SyncTurret(int index)
    {
        if (index < 0 || index >= AssetDatabase.Turrets.Count) { _turretIndex = -1; return; }
        _turretIndex = index;
        var t = AssetDatabase.Turrets[index];
        _syncing = true;
        _turretId.Text = t.Id;
        _turretName.Text = t.Name;
        _turretHp.Value = t.Hp;
        _turretWeight.Value = t.Weight;
        _turretInterval.Value = t.Interval;
        _turretDamage.Value = t.Damage;
        _turretMode.Selected = (int)t.Mode;
        _turretMagazine.Value = t.Magazine;
        _turretReload.Value = t.Reload;
        _turretSpread.Value = t.Spread;
        _turretEnergyCost.Value = t.EnergyCost;
        _turretSpeed.Value = t.ProjectileSpeed;
        _turretLife.Value = t.ProjectileLife;
        _turretRadius.Value = t.ProjectileRadius;
        _turretPellets.Value = t.Pellets;
        _turretSize.Value = t.Size;
        _turretColor.Text = t.Color;
        _turretGlyph.Text = t.Glyph;
        _turretImagePath.Text = t.Image;
        _turretPreview.Texture = LoadTexture(t.Image);
        _turretHeadImagePath.Text = t.HeadImage;
        _turretHeadPreview.Texture = LoadTexture(t.HeadImage);
        _turretList.Select(index);
        _syncing = false;
    }

    private void CommitTurret()
    {
        if (_turretIndex < 0 || _turretIndex >= AssetDatabase.Turrets.Count) return;
        var t = AssetDatabase.Turrets[_turretIndex];
        t.Id = _turretId.Text.Trim();
        t.Name = _turretName.Text.Trim();
        t.Hp = (float)_turretHp.Value;
        t.Weight = (float)_turretWeight.Value;
        t.Interval = (float)_turretInterval.Value;
        t.Damage = (float)_turretDamage.Value;
        t.Mode = (AttackMode)Math.Clamp(_turretMode.Selected, 0, 2);
        t.Magazine = (int)_turretMagazine.Value;
        t.Reload = (float)_turretReload.Value;
        t.Spread = (float)_turretSpread.Value;
        t.EnergyCost = (float)_turretEnergyCost.Value;
        t.ProjectileSpeed = (float)_turretSpeed.Value;
        t.ProjectileLife = (float)_turretLife.Value;
        t.ProjectileRadius = (float)_turretRadius.Value;
        t.Pellets = (int)_turretPellets.Value;
        t.Size = (int)_turretSize.Value;
        t.Color = _turretColor.Text.Trim();
        t.Glyph = _turretGlyph.Text.Trim();
        t.Image = _turretImagePath.Text.Trim();
        t.HeadImage = _turretHeadImagePath.Text.Trim();
        _turretList.SetItemText(_turretIndex, $"{t.Name} · {t.Id}");
    }

    private void NewTurret()
    {
        CommitTurret();
        var t = new TurretAsset
        {
            Id = UniqueId("turret", AssetDatabase.Turrets.Select(x => x.Id)),
            Name = "新炮塔",
            Hp = 80,
            Weight = 8,
            Interval = .5f,
            Damage = 10,
            Mode = AttackMode.Auto,
            Magazine = 10,
            Reload = 1.5f,
            Spread = .03f,
            EnergyCost = .5f,
            ProjectileSpeed = 700,
            Color = "b5f58b",
            Glyph = "炮"
        };
        AssetDatabase.Turrets.Add(t);
        RefreshTurrets();
        SyncTurret(AssetDatabase.Turrets.Count - 1);
    }

    private void DuplicateTurret()
    {
        CommitTurret();
        if (_turretIndex < 0) return;
        var t = AssetDatabase.Turrets[_turretIndex];
        var copy = new TurretAsset
        {
            Id = UniqueId(t.Id + "-copy", AssetDatabase.Turrets.Select(x => x.Id)),
            Name = t.Name + " 副本",
            Image = t.Image,
            Hp = t.Hp,
            Weight = t.Weight,
            Interval = t.Interval,
            Damage = t.Damage,
            Mode = t.Mode,
            Magazine = t.Magazine,
            Reload = t.Reload,
            Spread = t.Spread,
            EnergyCost = t.EnergyCost,
            ProjectileSpeed = t.ProjectileSpeed,
            ProjectileLife = t.ProjectileLife,
            ProjectileRadius = t.ProjectileRadius,
            Pellets = t.Pellets,
            Size = t.Size,
            Color = t.Color,
            Glyph = t.Glyph
        };
        AssetDatabase.Turrets.Add(copy);
        RefreshTurrets();
        SyncTurret(AssetDatabase.Turrets.Count - 1);
    }

    private void DeleteTurret()
    {
        if (_turretIndex < 0) return;
        AssetDatabase.Turrets.RemoveAt(_turretIndex);
        RefreshTurrets();
        SyncTurret(Math.Min(_turretIndex, AssetDatabase.Turrets.Count - 1));
        _status.Text = AssetDatabase.Turrets.Count == 0 ? "炮塔已清空：需要至少一门炮塔才能出击。" : "炮塔已删除，点“保存全部”写入。";
    }

    // ---------- 怪物 ----------

    private void BuildMonstersTab()
    {
        var root = NewTab("怪物");

        var listRow = new HBoxContainer();
        _monsterList = new ItemList { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 84) };
        StyleList(_monsterList);
        _monsterList.ItemSelected += index => OnMonsterSelected((int)index);
        listRow.AddChild(_monsterList);
        var side = new VBoxContainer();
        side.AddChild(ActionButton("新建", NewMonster));
        side.AddChild(ActionButton("删除", DeleteMonster));
        listRow.AddChild(side);
        root.AddChild(listRow);

        var scroll = NewScroll();
        root.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);
        var grid = NewGrid();
        form.AddChild(grid);

        _monsterId = Text();
        Row(grid, "id", _monsterId);
        _monsterName = Text();
        Row(grid, "名称", _monsterName);
        _monsterHp = Number(1, .1, 100, .1);
        Row(grid, "生命倍率", _monsterHp);
        _monsterSpeed = Number(60, 0);
        Row(grid, "移速", _monsterSpeed);
        _monsterWeight = Number(0);
        Row(grid, "重量", _monsterWeight);

        form.AddChild(new Label { Text = "拼装（选中素材后点格子放置，点已有部件移除，核心固定在中心）" });

        var boardRow = new HBoxContainer();
        var palette = new VBoxContainer { CustomMinimumSize = new Vector2(176, 0) };
        palette.AddChild(new Label { Text = "方块" });
        _monsterBlocks = new ItemList { CustomMinimumSize = new Vector2(0, 130) };
        StyleList(_monsterBlocks);
        _monsterBlocks.ItemSelected += index => { if ((int)index < 0) return; _monsterGrid.Selected = "block:" + AssetDatabase.Blocks[(int)index].Id; _monsterTurrets.DeselectAll(); };
        palette.AddChild(_monsterBlocks);
        palette.AddChild(new Label { Text = "炮塔" });
        _monsterTurrets = new ItemList { CustomMinimumSize = new Vector2(0, 130) };
        StyleList(_monsterTurrets);
        _monsterTurrets.ItemSelected += index => { if ((int)index < 0) return; _monsterGrid.Selected = "turret:" + AssetDatabase.Turrets[(int)index].Id; _monsterBlocks.DeselectAll(); };
        palette.AddChild(_monsterTurrets);
        boardRow.AddChild(palette);

        _monsterGrid = new AssetForgeMonsterGrid();
        _monsterGrid.Changed += () => _status.Text = "拼装已修改，点“保存全部”写入 JSON。";
        boardRow.AddChild(_monsterGrid);
        form.AddChild(boardRow);

        var image = new ImageField(
            () => PickImage(path => { _monsterImagePath.Text = path; _monsterPreview.Texture = LoadTexture(path); }),
            () => { _monsterImagePath.Text = ""; _monsterPreview.Texture = null; });
        _monsterImagePath = image.Path;
        _monsterPreview = image.Preview;
        form.AddChild(image.Root);
    }

    private void OnMonsterSelected(int index)
    {
        if (_syncing) return;
        CommitMonster();
        SyncMonster(index);
    }

    private void RefreshMonsters()
    {
        _monsterList.Clear();
        foreach (var m in AssetDatabase.Monsters) _monsterList.AddItem($"{m.Name} · {m.Id}");
    }

    private void SyncMonster(int index)
    {
        if (index < 0 || index >= AssetDatabase.Monsters.Count) { _monsterIndex = -1; return; }
        _monsterIndex = index;
        var m = AssetDatabase.Monsters[index];
        _syncing = true;
        _monsterId.Text = m.Id;
        _monsterName.Text = m.Name;
        _monsterHp.Value = m.HpScale;
        _monsterSpeed.Value = m.Speed;
        _monsterWeight.Value = m.Weight;
        _monsterImagePath.Text = m.Image;
        _monsterPreview.Texture = LoadTexture(m.Image);
        _monsterGrid.SetParts(m.Parts);
        _monsterList.Select(index);
        _syncing = false;
    }

    private void CommitMonster()
    {
        if (_monsterIndex < 0 || _monsterIndex >= AssetDatabase.Monsters.Count) return;
        var m = AssetDatabase.Monsters[_monsterIndex];
        m.Id = _monsterId.Text.Trim();
        m.Name = _monsterName.Text.Trim();
        m.HpScale = (float)_monsterHp.Value;
        m.Speed = (float)_monsterSpeed.Value;
        m.Weight = (float)_monsterWeight.Value;
        m.Image = _monsterImagePath.Text.Trim();
        m.Parts = _monsterGrid.Parts;
        _monsterList.SetItemText(_monsterIndex, $"{m.Name} · {m.Id}");
    }

    private void RefreshMonsterPalette()
    {
        _monsterBlocks.Clear();
        foreach (var b in AssetDatabase.Blocks) _monsterBlocks.AddItem($"{b.Name} · {b.Id}");
        _monsterTurrets.Clear();
        foreach (var t in AssetDatabase.Turrets) _monsterTurrets.AddItem($"{t.Name} · {t.Id}");
    }

    private void NewMonster()
    {
        CommitMonster();
        var m = new MonsterAsset
        {
            Id = UniqueId("monster", AssetDatabase.Monsters.Select(x => x.Id)),
            Name = "新怪物",
            HpScale = 1,
            Speed = 60,
            Parts = [new MonsterPart { Asset = "block:core", X = 0, Y = 0 }]
        };
        AssetDatabase.Monsters.Add(m);
        RefreshMonsters();
        SyncMonster(AssetDatabase.Monsters.Count - 1);
    }

    private void DeleteMonster()
    {
        if (_monsterIndex < 0) return;
        AssetDatabase.Monsters.RemoveAt(_monsterIndex);
        RefreshMonsters();
        SyncMonster(Math.Min(_monsterIndex, AssetDatabase.Monsters.Count - 1));
    }

    // ---------- 界面 ----------

    private void BuildUiTab()
    {
        var root = NewTab("界面");
        var bar = new HBoxContainer();
        bar.AddChild(new Label { Text = "页面" });
        _uiPageSelect = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        _uiPageSelect.ItemSelected += index => { if (_syncing) return; SetUiPage((int)index); };
        bar.AddChild(_uiPageSelect);
        bar.AddChild(new Label { Text = "状态" });
        _uiPageState = new OptionButton { CustomMinimumSize = new Vector2(120, 0) };
        foreach (var state in UiDatabase.StateNames) _uiPageState.AddItem(state);
        _uiPageState.ItemSelected += index => { if (_syncing || _uiPage == null) return; _uiPage.State = UiDatabase.States[Math.Clamp((int)index, 0, UiDatabase.States.Length - 1)]; RefreshUiPages(_uiPage); _status.Text = "页面状态已修改，点“保存全部”。"; };
        bar.AddChild(_uiPageState);
        bar.AddChild(ActionButton("新建页面", AddUiPage));
        bar.AddChild(ActionButton("删除页面", DeleteUiPage));
        var background = new Button { Text = "页面背景…" };
        background.Pressed += ApplyUiBackground;
        bar.AddChild(background);
        bar.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        bar.AddChild(new Label { Text = "拖动移动 · 右下角改尺寸 · 坐标基于 1440×900 · 空白 = 空画布" });
        root.AddChild(bar);

        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(body);

        _uiCanvas = new AssetForgeUiCanvas();
        _uiCanvas.SelectionChanged += UiSelectionChanged;
        _uiCanvas.Changed += () => { RefreshUiList(); SyncUiElement(_uiCanvas.Selected); };
        body.AddChild(_uiCanvas);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(300, 0) };
        body.AddChild(side);

        var addRow = new HBoxContainer();
        _uiKind = new OptionButton();
        foreach (var name in UiDatabase.KindNames) _uiKind.AddItem(name);
        addRow.AddChild(_uiKind);
        addRow.AddChild(ActionButton("添加元素", AddUiElement));
        side.AddChild(addRow);

        _uiList = new ItemList { CustomMinimumSize = new Vector2(0, 120), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        StyleList(_uiList);
        _uiList.ItemSelected += index =>
        {
            if (_syncing || _uiPage == null) return;
            var element = index >= 0 && index < _uiPage.Elements.Count ? _uiPage.Elements[(int)index] : null;
            _uiCanvas.Select(element);
            SyncUiElement(element);
        };
        side.AddChild(_uiList);

        var orderRow = new HBoxContainer();
        orderRow.AddChild(ActionButton("上移", () => MoveUiElement(-1)));
        orderRow.AddChild(ActionButton("下移", () => MoveUiElement(1)));
        orderRow.AddChild(ActionButton("删除", DeleteUiElement));
        side.AddChild(orderRow);

        var scroll = NewScroll();
        side.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);
        var grid = NewGrid();
        form.AddChild(grid);

        _uiId = Text(); Row(grid, "id", _uiId);
        _uiType = new OptionButton();
        foreach (var name in UiDatabase.KindNames) _uiType.AddItem(name);
        Row(grid, "类型", _uiType);
        _uiText = Text(); Row(grid, "文本", _uiText);
        _uiAction = new OptionButton();
        _uiAction.AddItem("无");
        foreach (var name in UiDatabase.ActionNames) _uiAction.AddItem(name);
        Row(grid, "按钮行为", _uiAction);
        _uiBinding = new OptionButton();
        _uiBinding.AddItem("无");
        foreach (var name in UiDatabase.BindingNames) _uiBinding.AddItem(name);
        Row(grid, "动态绑定", _uiBinding);
        _uiVisible = new OptionButton();
        _uiVisible.AddItem("始终显示");
        foreach (var name in UiDatabase.ConditionNames) _uiVisible.AddItem(name);
        Row(grid, "显示条件", _uiVisible);
        _uiPrimary = new CheckBox { Text = "主操作高亮" };
        Row(grid, "主按钮", _uiPrimary);
        _uiX = Number(0); Row(grid, "X", _uiX);
        _uiY = Number(0); Row(grid, "Y", _uiY);
        _uiWidth = Number(200, 1); Row(grid, "宽", _uiWidth);
        _uiHeight = Number(60, 1); Row(grid, "高", _uiHeight);
        _uiFont = Number(18, 6, 200, 1); Row(grid, "字号", _uiFont);
        _uiAlign = new OptionButton();
        foreach (var align in new[] { "left", "center", "right" }) _uiAlign.AddItem(align);
        Row(grid, "对齐", _uiAlign);
        _uiColor = Text("d7dfd0"); Row(grid, "颜色", _uiColor);

        form.AddChild(new Label { Text = "图片" });
        var image = new ImageField(
            () => PickImage(path => { _uiImage.Text = path; CommitUiElement(); _uiCanvas.QueueRedraw(); }),
            () => { _uiImage.Text = ""; CommitUiElement(); _uiCanvas.QueueRedraw(); });
        _uiImage = image.Path;
        form.AddChild(image.Root);

        _uiId.TextChanged += _ => ApplyUiChange();
        _uiText.TextChanged += _ => ApplyUiChange();
        _uiColor.TextChanged += _ => ApplyUiChange();
        _uiType.ItemSelected += _ => ApplyUiChange();
        _uiAlign.ItemSelected += _ => ApplyUiChange();
        _uiAction.ItemSelected += _ => ApplyUiChange();
        _uiBinding.ItemSelected += _ => ApplyUiChange();
        _uiVisible.ItemSelected += _ => ApplyUiChange();
        _uiPrimary.Toggled += _ => ApplyUiChange();
        _uiX.ValueChanged += _ => ApplyUiChange();
        _uiY.ValueChanged += _ => ApplyUiChange();
        _uiWidth.ValueChanged += _ => ApplyUiChange();
        _uiHeight.ValueChanged += _ => ApplyUiChange();
        _uiFont.ValueChanged += _ => ApplyUiChange();
    }

    private void RefreshUiPages(UiPage? select = null)
    {
        _syncing = true;
        _uiPageSelect.Clear();
        foreach (var page in UiDatabase.Pages) _uiPageSelect.AddItem(string.IsNullOrEmpty(page.State) ? page.Name : $"{page.Name} · {page.State}");
        if (UiDatabase.Pages.Count == 0)
        {
            _syncing = false;
            _uiPage = null;
            _uiCanvas.SetPage(null);
            RefreshUiList();
            SyncUiElement(null);
            return;
        }
        int index = select == null ? 0 : Math.Max(0, UiDatabase.Pages.IndexOf(select));
        _uiPageSelect.Selected = index;
        _syncing = false;
        SetUiPage(index);
    }

    private void SetUiPage(int index)
    {
        if (index < 0 || index >= UiDatabase.Pages.Count) return;
        CommitUiElement();
        _uiPage = UiDatabase.Pages[index];
        _syncing = true;
        _uiPageState.Selected = Math.Max(0, Array.IndexOf(UiDatabase.States, _uiPage.State ?? ""));
        _syncing = false;
        _uiCanvas.SetPage(_uiPage);
        RefreshUiList();
        SyncUiElement(null);
    }

    private void AddUiPage()
    {
        CommitUiElement();
        var page = new UiPage { Id = UniqueId("page", UiDatabase.Pages.Select(p => p.Id)), Name = "新页面", State = "combat" };
        UiDatabase.Pages.Add(page);
        RefreshUiPages(page);
        _uiCanvas.QueueRedraw();
        _status.Text = "已新建页面。添加元素后点“保存全部”写入 ui.json。";
    }

    private void DeleteUiPage()
    {
        if (_uiPage == null) return;
        var page = _uiPage;
        UiDatabase.Pages.Remove(page);
        RefreshUiPages();
        _uiCanvas.QueueRedraw();
        _status.Text = UiDatabase.Pages.Count == 0 ? "页面已全部删除：运行游戏将只剩空画布。" : "页面已删除，点“保存全部”写入。";
    }

    private void RefreshUiList()
    {
        _uiList.Clear();
        if (_uiPage == null) return;
        foreach (var element in _uiPage.Elements) _uiList.AddItem($"{element.Id} · {element.Kind}");
    }

    private void SyncUiElement(UiElement? element)
    {
        _syncing = true;
        bool has = element != null;
        _uiId.Editable = has; _uiText.Editable = has; _uiColor.Editable = has; _uiImage.Editable = false;
        _uiType.Disabled = !has; _uiAlign.Disabled = !has;
        _uiAction.Disabled = !has; _uiBinding.Disabled = !has; _uiVisible.Disabled = !has; _uiPrimary.Disabled = !has;
        _uiX.Editable = has; _uiY.Editable = has; _uiWidth.Editable = has; _uiHeight.Editable = has; _uiFont.Editable = has;
        if (element != null)
        {
            _uiId.Text = element.Id;
            _uiType.Selected = Math.Max(0, Array.IndexOf(UiDatabase.Kinds, element.Kind));
            _uiText.Text = element.Text;
            _uiAction.Selected = Math.Max(0, Array.IndexOf(UiDatabase.Actions, element.Action) + 1);
            _uiBinding.Selected = Math.Max(0, Array.IndexOf(UiDatabase.Bindings, element.Binding) + 1);
            _uiVisible.Selected = Math.Max(0, Array.IndexOf(UiDatabase.Conditions, element.VisibleWhen) + 1);
            _uiPrimary.ButtonPressed = element.Primary;
            _uiX.Value = element.X;
            _uiY.Value = element.Y;
            _uiWidth.Value = element.Width;
            _uiHeight.Value = element.Height;
            _uiFont.Value = element.FontSize;
            _uiAlign.Selected = element.Align switch { "center" => 1, "right" => 2, _ => 0 };
            _uiColor.Text = element.Color;
            _uiImage.Text = element.Image;
            var index = _uiPage?.Elements.IndexOf(element) ?? -1;
            if (index >= 0) _uiList.Select(index); else _uiList.DeselectAll();
        }
        else
        {
            _uiId.Text = ""; _uiText.Text = ""; _uiColor.Text = ""; _uiImage.Text = "";
            _uiX.Value = 0; _uiY.Value = 0; _uiWidth.Value = 200; _uiHeight.Value = 60; _uiFont.Value = 18;
            _uiType.Selected = 0; _uiAlign.Selected = 0;
            _uiAction.Selected = 0; _uiBinding.Selected = 0; _uiVisible.Selected = 0;
            _uiPrimary.ButtonPressed = false;
            _uiList.DeselectAll();
        }
        _syncing = false;
    }

    private void ApplyUiChange()
    {
        if (_syncing) return;
        CommitUiElement();
        _uiCanvas.QueueRedraw();
    }

    private void CommitUiElement()
    {
        var element = _uiCanvas?.Selected;
        if (element == null || _uiPage == null) return;
        element.Id = _uiId.Text.Trim();
        element.Kind = UiDatabase.Kinds[Math.Clamp(_uiType.Selected, 0, UiDatabase.Kinds.Length - 1)];
        element.Text = _uiText.Text;
        element.Image = _uiImage.Text.Trim();
        element.Action = _uiAction.Selected <= 0 ? "" : UiDatabase.Actions[Math.Clamp(_uiAction.Selected - 1, 0, UiDatabase.Actions.Length - 1)];
        element.Binding = _uiBinding.Selected <= 0 ? "" : UiDatabase.Bindings[Math.Clamp(_uiBinding.Selected - 1, 0, UiDatabase.Bindings.Length - 1)];
        element.VisibleWhen = _uiVisible.Selected <= 0 ? "" : UiDatabase.Conditions[Math.Clamp(_uiVisible.Selected - 1, 0, UiDatabase.Conditions.Length - 1)];
        element.Primary = _uiPrimary.ButtonPressed;
        element.X = (float)_uiX.Value;
        element.Y = (float)_uiY.Value;
        element.Width = (float)_uiWidth.Value;
        element.Height = (float)_uiHeight.Value;
        element.FontSize = (int)_uiFont.Value;
        element.Align = _uiAlign.Selected switch { 1 => "center", 2 => "right", _ => "left" };
        element.Color = _uiColor.Text.Trim();
        var index = _uiPage.Elements.IndexOf(element);
        if (index >= 0) _uiList.SetItemText(index, $"{element.Id} · {element.Kind}");
    }

    private void UiSelectionChanged() => SyncUiElement(_uiCanvas.Selected);

    private void AddUiElement()
    {
        if (_uiPage == null) return;
        CommitUiElement();
        string kind = UiDatabase.Kinds[Math.Clamp(_uiKind.Selected, 0, UiDatabase.Kinds.Length - 1)];
        bool modal = kind.StartsWith("modal_");
        var element = new UiElement
        {
            Id = UniqueId(kind == "label" ? "text" : kind, _uiPage.Elements.Select(x => x.Id)),
            Kind = kind,
            Text = kind switch { "label" => "文字", "button" => "按钮", _ => "" },
            X = kind == "shade" ? 0 : modal ? 330 : 120,
            Y = kind == "shade" ? 0 : modal ? 135 : 120,
            Width = kind switch
            {
                "panel" => 320,
                "image" => 220,
                "arena" => 900,
                "roomlist" => 210,
                "minimap" => 81,
                "bar" => 300,
                "shade" => 1440,
                _ when modal => 780,
                _ when kind.StartsWith("card_") => 176,
                _ => 240
            },
            Height = kind switch
            {
                "panel" => 200,
                "label" => 40,
                "image" => 220,
                "arena" => 520,
                "roomlist" => 250,
                "minimap" => 81,
                "bar" => 8,
                "shade" => 900,
                _ when modal => 630,
                _ when kind.StartsWith("card_") => 80,
                _ => 60
            },
            Color = kind switch { "bar" => "b5f58b", "button" => "a1c084", "shade" => "000000", "modal_build" => "526046", _ when modal => "526046", _ => "d7dfd0" },
            Align = kind == "button" ? "center" : "left"
        };
        _uiPage.Elements.Add(element);
        RefreshUiList();
        _uiCanvas.Select(element);
        SyncUiElement(element);
        _uiCanvas.QueueRedraw();
    }

    private void DeleteUiElement()
    {
        var element = _uiCanvas.Selected;
        if (element == null || _uiPage == null) return;
        _uiPage.Elements.Remove(element);
        RefreshUiList();
        _uiCanvas.Select(null);
        SyncUiElement(null);
        _uiCanvas.QueueRedraw();
    }

    private void MoveUiElement(int delta)
    {
        var element = _uiCanvas.Selected;
        if (element == null || _uiPage == null) return;
        int index = _uiPage.Elements.IndexOf(element);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= _uiPage.Elements.Count) return;
        (_uiPage.Elements[index], _uiPage.Elements[target]) = (_uiPage.Elements[target], _uiPage.Elements[index]);
        RefreshUiList();
        _uiCanvas.Select(element);
        SyncUiElement(element);
        _uiCanvas.QueueRedraw();
    }

    private void ApplyUiBackground()
    {
        if (_uiPage == null) return;
        PickImage(path => { _uiPage.Background = path; _uiCanvas.QueueRedraw(); });
    }

    // ---------- 保存 / 载入 ----------

    private void SaveAll()
    {
        CommitBlock();
        CommitTurret();
        CommitMonster();
        CommitUiElement();
        var errors = new List<string>();
        if (!AssetDatabase.Save(out var assetErrors)) errors.AddRange(assetErrors);
        try { UiDatabase.Save(out var uiErrors); errors.AddRange(uiErrors); }
        catch (Exception e) { errors.Add(e.Message); }

        if (errors.Count == 0)
        {
            _status.Text = $"已保存 · {AssetDatabase.Blocks.Count} 方块 / {AssetDatabase.Turrets.Count} 炮塔 / {AssetDatabase.Monsters.Count} 怪物 / {UiDatabase.Pages.Count} 页面";
            _status.AddThemeColorOverride("font_color", new Color(.55f, .85f, .55f));
            RefreshBlocks(); RefreshTurrets(); RefreshMonsters(); RefreshMonsterPalette(); RefreshUiList();
            SyncBlock(_blockIndex); SyncTurret(_turretIndex); SyncMonster(_monsterIndex);
        }
        else
        {
            _status.Text = "保存失败：\n" + string.Join("\n", errors.Take(5));
            _status.AddThemeColorOverride("font_color", new Color(.95f, .6f, .55f));
        }
    }

    private void ReloadAll()
    {
        AssetDatabase.Load();
        UiDatabase.Load();
        RefreshBlocks(); RefreshTurrets(); RefreshMonsters(); RefreshMonsterPalette();
        RefreshUiPages();
        SyncBlock(0); SyncTurret(0); SyncMonster(0);
        _status.Text = "已从 Assets/Data/*.json 重新载入。";
        _status.AddThemeColorOverride("font_color", new Color(.72f, .78f, .7f));
    }

    // ---------- 工具 ----------

    private static Button ActionButton(string text, Action action)
    {
        var button = new Button { Text = text };
        button.Pressed += action;
        return button;
    }

    private static void StyleList(ItemList list)
    {
        var style = new StyleBoxFlat { BgColor = new Color(.07f, .09f, .07f), BorderColor = new Color(.23f, .28f, .21f) };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(3);
        style.ContentMarginLeft = 6; style.ContentMarginRight = 6; style.ContentMarginTop = 4; style.ContentMarginBottom = 4;
        list.AddThemeStyleboxOverride("panel", style);
    }

    private static string UniqueId(string baseId, IEnumerable<string> existing)
    {
        var taken = existing.ToHashSet(StringComparer.Ordinal);
        if (!taken.Contains(baseId)) return baseId;
        for (int i = 2; ; i++)
        {
            var candidate = $"{baseId}-{i}";
            if (!taken.Contains(candidate)) return candidate;
        }
    }

    private static IEnumerable<(string Label, BlockType Type)> BlockTypeNames()
    {
        yield return ("核心 core", BlockType.Core);
        yield return ("引擎 engine", BlockType.Engine);
        yield return ("能量 energy", BlockType.Energy);
        yield return ("装甲 armor", BlockType.Armor);
        yield return ("重甲 plate", BlockType.Plate);
    }

    private void BuildImageDialog()
    {
        _imageDialog = new EditorFileDialog
        {
            FileMode = EditorFileDialog.FileModeEnum.OpenFile,
            Access = EditorFileDialog.AccessEnum.Resources,
            Title = "选择图片"
        };
        _imageDialog.AddFilter("*.png, *.jpg, *.jpeg, *.svg, *.webp");
        _imageDialog.FileSelected += path => _imageTarget?.Invoke(path);
        AddChild(_imageDialog);
    }

    private void PickImage(Action<string> apply)
    {
        _imageTarget = apply;
        _imageDialog.PopupCenteredRatio(.75f);
    }

    private static Texture2D? LoadTexture(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (ResourceLoader.Exists(path))
        {
            try { return GD.Load<Texture2D>(path); }
            catch { /* 未导入的图片走下面的文件加载 */ }
        }
        var absolute = ProjectSettings.GlobalizePath(path);
        if (System.IO.File.Exists(absolute))
        {
            var image = Image.LoadFromFile(absolute);
            return image == null ? null : ImageTexture.CreateFromImage(image);
        }
        return null;
    }

    private sealed class ImageField
    {
        public readonly HBoxContainer Root = new();
        public readonly LineEdit Path = new() { Editable = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, PlaceholderText = "res://Assets/Art/..." };
        public readonly TextureRect Preview = new()
        {
            CustomMinimumSize = new Vector2(64, 64),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };

        public ImageField(Action pick, Action clear)
        {
            Root.AddChild(Preview);
            Root.AddChild(Path);
            var choose = new Button { Text = "选择…" };
            choose.Pressed += pick;
            Root.AddChild(choose);
            var reset = new Button { Text = "清除" };
            reset.Pressed += clear;
            Root.AddChild(reset);
        }
    }
}
#endif
