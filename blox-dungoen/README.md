# 方块堡垒 · Windows 客户端

本目录是项目主目录：**Godot 4.7.2 .NET + C#，Windows x86_64**。场景、输入、绘制、界面全部是原生 Godot。

## 直接游玩

双击 `builds/windows/BloxDungoen.exe`。完整分发单位是整个 `builds/windows` 文件夹，包括 `.pck` 和 .NET 运行时数据目录，不能只复制 exe。导出包包含 .NET 运行时，玩家不需要安装 Godot 或 .NET SDK。

操作：WASD 按屏幕方向移动；载具平滑追随鼠标；左键射击；F 与设施及出口交互；Esc 暂停；F11 切换窗口与全屏。Q/E 无旋转绑定。窗口失去焦点时，战斗自动暂停。启动先到开始页，点“开始远征”进入机库；**F5** 重新载入 ui.json，**F9** 叠元素边框。

机库提供免费的初始组装、载具科技树、最多两个被动的装配，以及出击入口。局内有五个战斗房、两个功能房和一个首领房；清房后在出口选择奖励倾向，不能回溯。研究与蓝图拾取即永久保存，死亡免费回城，废料和本局构筑重置。

在组装界面选择右侧模块，点击网格放置；点击已有模块可拆下。模块必须边相邻连接核心。点击“应用配置”后保存布局；关闭则取消未应用改动。局内只能安装库存中的实体模块。拆卸不会恢复血量。功能房每站一次免费整修，之后消耗废料；布局改动需要先应用，再维修或升级。

## 在编辑器中开发

1. 使用 **Godot 4.7.2 .NET** 打开 `project.godot`。
2. 本项目使用 **.NET 10 SDK**；编译一次后按 F5 运行 `Scenes/Main.tscn`。
3. 编辑 C# 可使用 Visual Studio、Rider 或 VS Code。项目提供 `BloxDungoen.sln` 与 `.csproj`。

```powershell
dotnet build BloxDungoen.csproj
```

使用 Compatibility 渲染器，适合当前 2D 玩法。场景入口是 Godot Control，界面、绘图、输入、音效和窗口均为原生 Godot，没有任何网页层。核心规则与窗口界面分离，后续可以逐步替换程序绘图美术、添加独立场景和更多内容。

## 资产管线

数据在 `Assets/Data/`，**JSON 是唯一来源**：文件缺失或为空就是空资产，运行时不退回任何内置默认内容。全部删光就是空白工程（游戏能进开始页，但没方块、没炮塔、没房间，出击会被校验拦下）。

- `blocks.json`：方块。字段 `id / name / image / type / hp / weight / defense / size / color / glyph / supply / speedBonus / efficiency / demand`。`type` 为 `core`（核心，可升级能量供给）、`engine`（引擎，加移速但抬高能量需求）、`energy`（能量块，提高供给）、`armor` / `plate`（结构装甲）。
- `turrets.json`：炮塔。字段 `id / name / image / headImage / hp / weight / interval / damage / mode / magazine / reload / spread / energyCost / projectileSpeed / projectileLife / projectileRadius / pellets / size / color / glyph`。`image` 是底座（随车体旋转），`headImage` 是上层（只随瞄准旋转）；`mode` 为 `auto`（按住连射）、`semi`（每次点击一发）、`burst`（每次点击 3 发短点射）；`spread` 单位弧度。
- `monsters.json`：怪物。字段 `id / name / image / hpScale / speed / weight / parts / behavior`。`parts` 是网格拼装：`{ "asset": "block:core", "x": 0, "y": 0 }`，坐标范围 −4～4，核心必须放在 (0,0)，所有部件必须边相邻连接核心，2×2 部件占四格。运行时按 id 读取：血量 = 部件生命之和 × `hpScale` × 房间系数，布局尺寸决定碰撞半径，第一个炮塔部件决定伤害/弹速/弹丸数，`behavior` 决定 AI 形态（`rush` / `shooter` / `heavy` / `boss`）。**没有对应怪物资产就不生成敌人。**
- `techs.json` / `passives.json`：永久科技与被动协议，字段 `id / name / description / max`。
- `rooms.json`：房间序列，字段 `name / kind / description`，`kind` 为 `battle / workshop / research / boss`。
- `rules.json`：`dropPool`（掉落池模块 id）、`startingLayout`（初始布局，核心由代码自动添加；没有核心资产时不生成核心）和 `view`（战斗跟随镜头的 `zoom` 与 `lookAhead`）。
- `ui.json`：全部界面页面（开始页 / 机库 / 房间 / 战斗 + 六个弹窗页），运行时直接按页渲染，见下面的“界面”。

### 资产工坊（Godot 编辑器插件）

用 Godot 4.7.2 .NET 打开项目后，右侧停靠栏会出现 **资产工坊**，四个页签分别编辑方块、炮塔、怪物、界面：左侧列表，右侧字段表单加图片预览。怪物页是可交互的 9×9 拼装网格：选中左侧方块或炮塔素材，点格子放下，点已有部件移除，核心固定在中心，拼装规则和玩家组装一致（边相邻、2×2 占四格、不能重叠）。炮塔页有两个图片槽：底座与上层。改完点 **保存全部** 写回 JSON；**重新载入** 会丢弃未保存改动。保存前会校验 id 唯一性、数值范围、怪物引用、重叠与连通性；空列表是合法状态，可以把某类资产删光。

图片放在 `Assets/Art/`，在面板里点 **选择…** 从 `res://` 挑选。游戏内优先绘制图片，没有图片时退回颜色 + 字形。

也可以把当前内置默认值导出成 JSON：

```powershell
& 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' --headless --path blox-dungoen -- --export-assets
```

### 界面（ui.json：开始页 / 机库 / 房间 / 战斗 / 弹窗）

**界面完全由 `Assets/Data/ui.json` 驱动，代码里没有写死的布局。** 游戏启动先到 `menu`（开始页），点“开始远征”进入 `hangar`（机库）；战斗是 `combat`，清房/功能房是 `clear`；打开组装 / 科技 / 被动 / 暂停 / 路线时切到同名页面，结算切到 `result`。页面按 `state` 匹配当前状态，匹配不到就只画空画布。

- 坐标基于 **1440×900** 设计稿，窗口按比例缩放，拖到哪就是哪。
- 元素类型：`panel` 面板、`label` 文字、`button` 按钮、`image` 图片、`bar` 进度条、`roomlist` 房间列表、`arena` 战场、`minimap` 结构缩略、`card_*` 状态面板、`shade` 弹窗遮罩、`modal_*` 弹窗容器。
- 文字 / 按钮 / 进度条画在顶层（会盖住战场与卡片），面板 / 遮罩 / 图片 / 列表画在底层；所以 SECTOR、WAVE、肃清横幅、首领血条都能用页面元素摆在战场上方。
- 元素字段：`id / kind / text / image / x / y / width / height / fontSize / color / align`，以及交互字段：
  - `action` 按钮行为：`begin` 进入机库、`start` 开始远征、`build` 组装、`tech` 科技、`passives` 被动、`pause` 暂停、`leave` 下一间、`repair` 整修、`result_hub` 返回机库、`quit` 退出。
  - `binding` 动态数值：`points / scrap / energy / room_name / room_sector / room_desc / scene / clock / modules / inventory / passives / hp_text / core_text / context_title / context_text / wave / wave_hint / clear_banner / clear_hint / boss_name / message / save`；进度条用 `hp / core / energy / boss`。
  - `visibleWhen` 显示条件：`hangar / in_run / clear / functional / research / battle / boss`。
  - `primary`：主操作按钮高亮。
- 弹窗页由 `shade` + `modal_*` 组成：`modal_*` 的矩形就是弹窗位置与尺寸，内容是既有弹窗界面（组装网格、科技卡、路线选择…），按钮和列表仍在代码里；位置、尺寸、遮罩都由 ui.json 决定。
- 编辑方式：资产工坊 **界面** 页签。顶部选页面、改页面状态、**新建页面 / 删除页面**；画布上拖动移动、右下角改尺寸；右侧属性栏精确输入并选择行为 / 绑定 / 条件；**添加元素 / 上移 / 下移 / 删除** 管理层级；**页面背景…** 选整页图片。
- 保存和资产共用 **保存全部**，写入 `ui.json`；**重新载入** 重读。游戏运行时按 **F5** 重读 ui.json（不必重启），按 **F9** 叠加元素边框与 id 方便和画布对照。
- 把 `pages` 清空就是空白游戏：只剩深色画布和一行“界面为空”提示；删掉某一页，该状态就是空白（删掉弹窗页，对应弹窗就不显示）。

### 字体

字体不写死在代码里，走 `ui.json` 顶部的 `fonts` 槽位：

```json
"fonts": {
  "body":    { "path": "GlowSansSC-Regular.otf", "fallback": ["Microsoft YaHei UI", "Segoe UI"] },
  "display": { "path": "SmileySans-Oblique.ttf", "fallback": ["Microsoft YaHei UI", "Segoe UI"] }
}
```

- 文件放在 `Assets/Fonts/`，`path` 可写文件名（自动补 `res://Assets/Fonts/`）或完整 `res://` 路径。支持 ttf / otf / woff / woff2。
- `body` 是默认正文字体，也是主题默认字体；`display` 是标题字体。可以自己加槽位名。
- 元素用 `font` 字段选槽位，留空即正文；槽位不存在或文件缺失时一律退回正文，启动不会失败，只在输出里警告一次。
- 每个字体都会挂 `fallback` 里的系统字体作为缺字回退（比如只放了拉丁子集时，中文继续由系统字体补）。
- 换字体：把文件丢进 `Assets/Fonts/`，改 `ui.json` 对应 `path`，跑一次导入（`--import`）。运行时按 **F5** 重载界面会连字体一起重建。
- 当前内置：正文 Future Glow Sans SC Regular（8.7 MB）、标题 得意黑 Smiley Sans Oblique（2.5 MB），合计 11.2 MB，协议文本在 `Assets/Fonts/LICENSES/`。字体体积会直接进导出包，需要瘦身可以用 fonttools 子集化后替换同名字体。

### 战斗视野与 HUD

战斗中战场使用跟随镜头：`rules.json` 的 `view.zoom` 控制放大倍率（1 = 整图铺满战场区域，默认 2.2），`view.lookAhead` 控制镜头朝准星方向偏移的比例（0 = 只跟车体）。镜头夹在地图边界内，机库与功能房保持整图视野。

战斗 HUD 参考战雷的地面载具界面：不画边框和底板，直接浮在战场上，鼠标悬停展开明细。HUD 不接收鼠标，悬停靠轮询指针位置，所以不会挡住射击。

| 元素 | 位置 | 常驻显示 |
| --- | --- | --- |
| 模块损伤图（`minimap`） | 左下角 | 9×9 布局里每个模块的健康色块，脱落模块标红 |
| 载具状态（`card_vehicle`） | 左下角，损伤图右侧 | 结构总生命与细条、核心、能量、速度、供给率、模块数 |
| 弹药列表（`card_reload`） | 右侧竖排 | 每门炮一格：字形图标加余弹，装填时图标自下而上填充并显示读秒 |

- 三块都是 ui.json 元素，位置和尺寸在工坊里调；没有单独的面板框。
- 派生数值集中在 `Scripts/CombatReadout.cs`，面板只负责显示；装填进度直接读每个模块的 `ReloadTimer` 与 `Rounds`。
- 悬停命中检测用 `GetLocalMousePosition()`，不依赖子控件接收事件，面板可忽略鼠标过滤。

### 数值规则

- 防御：实际伤害 = max(0, 伤害 − 防御)。
- 能量需求 = 10（基础）+ 每点重量 × 0.05 + 引擎负荷；供给 = 核心供给（每级 +35%）+ 能量块增效。
- 速度 = (205 + 引擎移速加成) × 科技加成 × 供给/需求，比例限制在 0.2～1.5。
- 能量池上限 = 供给 × 3，射击按炮塔的 `energyCost` 扣除；池耗尽后载具停下，恢复到需求值才能继续移动或射击。
- 弹夹打空后进入 `reload` 装填；装填完成自动补满。

公式与常量集中在 `Scripts/Rules.cs` 的 `Energy` 类，改数值只需要改 JSON。

### 游戏状态机

流程和界面不再靠自由字符串切换，`GameModel` 里是两个正交状态机：

- `GameFlow`：`Menu`（开始页）、`Hangar`（机库）、`Combat`（战斗中）、`RoomClear`（房间已清或功能房）、`Result`（结算）。
- `GameOverlay`：`None`、`Build`、`Tech`、`Passives`、`Pause`。

`Panel` 现在是从状态派生的只读值，不再是可随意赋值的字段。非法迁移会被忽略：战斗中不能打开组装、结算后不能暂停、未清房不能去下一间。规则在 `GameModel.Open/Start/Next/Finish` 里，新增状态时先改枚举和迁移条件，再改界面。

## 生成 Windows 构建

在 Godot 中安装 **4.7.2 .NET 导出模板**，从“项目 → 导出 → Windows Desktop”导出；预设已保存。也可运行：

```powershell
.\Tools\Build-Windows.ps1 -GodotPath 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' -Test
```

脚本会编译、导入、运行规则测试，然后生成 `builds/windows`。本机所需的 Windows x86_64 导出模板已准备好。其他机器的 Godot 路径可能不同，需替换参数或设置 `GODOT_PATH`。

## 存档

原生客户端使用 Godot 的 `user://progress-v1.json`，Windows 默认位置是 `%APPDATA%\Godot\app_userdata\BloxDungoen\progress-v1.json`。

写入采用临时文件替换，保留最近一次有效 `.bak` 备份。出现损坏时尝试备份恢复；写入失败在界面提示。退出游戏会保存永久进度，当前远征不支持退出续玩。

## 验证

```powershell
# 在 Godot 实际运行时内测试规则，测试使用隔离存档，不改变玩家进度。
& 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' --headless --path . -- --self-test

# 打开真实窗口，依次捕获机库、组装、战斗、工坊、科技、被动、首领和结算画面，然后退出。
& 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' --path . -- --smoke-test
```

规则测试覆盖：占格与容量、连接检测、跨角度转向、屏幕方向移动、旋转碰撞、挡弹、脱落回收、维修唯一性、两类成长、被动槽、存档备份、死亡重开和完整八房间流程；界面部分覆盖页面状态匹配、空白工程、动作 / 绑定 / 条件校验；资产部分覆盖“清空全部资产后游戏仍能启动、出击被校验拦下”。图形验收输出位于 `.godot/acceptance-screenshots`：`00-menu` 开始页、`01-hangar` 机库、`03-combat` 战斗页与 `03a`～`03b` 两块状态面板（含真实悬停）、`03f-outline` F9 元素边框、`04a-room` 清房页、`08-result` 结算弹窗。测试通过加速场景验证关卡推进，不代表数值平衡已完成。

## 代码分工

- `Definitions.cs`：模块、房间、科技与默认数值。
- `Rules.cs`：占格、连接、旋转碰撞、损毁恢复和强化。
- `CombatReadout.cs`：HUD 与组装预览共用的只读数值（总生命、武器、能耗、速度）。
- `GameModel.cs`：战斗模拟、敌人、掉落、远征、成长。
- `SaveStore.cs`：本地永久进度及备份。
- `Main.cs`：原生窗口、固定步长输入与应用生命周期。
- `ClientUi.cs`：弹窗内容（组装 / 科技 / 被动 / 暂停 / 路线 / 结算）与跨弹窗提示；弹窗位置由 ui.json 的 `modal_*` 决定。
- `ArenaView.cs` / `StructureView.cs`：战场绘制与跟随镜头（战场内不再画 SECTOR / WAVE / 肃清 / 首领条）。
- `NativeAudio.cs`：程序合成音效；`SelfTests.cs`：Godot 内规则验收。
- `Scripts/Assets/AssetDefinitions.cs`：方块 / 炮塔 / 怪物 / 科技 / 房间 / 规则的数据模型与 JSON 选项。
- `Scripts/Assets/AssetDatabase.cs`：读写、校验与运行时模块合成；没有内置默认资产，空 JSON 即空资产。
- `Scripts/Ui/UiDatabase.cs`：页面 / 元素数据、动作与绑定注册表、校验；没有内置布局，空文件即空白界面。
- `Scripts/Ui/UiRuntime.cs`：按页渲染与交互（底层/顶层绘制、命中、绑定、显示条件、页面缩放、弹窗容器）。
- `Scripts/Ui/UiLayer.cs`：顶层绘制层，让文字 / 按钮 / 进度条盖住战场与卡片。
- `Scripts/Ui/HudCard.cs`：`card_vehicle` 载具状态与 `card_reload` 火炮装填面板的绘制与悬停明细。
- `Scripts/Ui/FontLibrary.cs`：按 ui.json 的字体槽位加载 `Assets/Fonts`，缺字与缺文件都回退系统字体。
- `addons/AssetForge/`：编辑器插件（停靠面板、字段表单、怪物网格、界面操作台、页面增删、动作 / 绑定编辑、图片选择、保存）。

这是完整可玩循环的首个原生客户端版本。长期养成节奏、10～15 分钟目标时长和难度尚需真实试玩校准；暂不包含云存档、联机、手柄适配或中途续玩。
