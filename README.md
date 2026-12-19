# 方块堡垒 · BLOCK BASTION

Godot 4.7.2 .NET + C# 的 Windows 原生客户端。2D 移动堡垒射击肉鸽：自己组装移动堡垒、在房间里打怪、拾取模块与科技、不断推进远征。

- 项目入口：[`blox-dungoen/project.godot`](blox-dungoen/project.godot)，用 Godot .NET 编辑器导入后按 F6/F5 运行主场景。
- Windows 构建：`blox-dungoen/builds/windows/BloxDungoen.exe`。分发时需一起复制整个 `windows` 文件夹。
- 编译、运行、存档与验证细节见 [`blox-dungoen/README.md`](blox-dungoen/README.md)。

## 运行与构建

需要 Godot 4.7.2 .NET 与 .NET 10 SDK。

```powershell
# 编译 C# 并生成 Windows 构建（含规则测试）
.\blox-dungoen\Tools\Build-Windows.ps1 -GodotPath 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' -Test
```

生成后双击 `blox-dungoen\builds\windows\BloxDungoen.exe` 即可游玩，玩家机器不需要额外运行时或本地服务。

## 资产工坊

用 Godot 打开 `blox-dungoen/project.godot` 后，右侧停靠栏有 **资产工坊**：方块、炮塔、怪物、界面四个页签，改完保存到 `blox-dungoen/Assets/Data/*.json`，运行时直接读取同一份数据。**界面页签就是游戏 UI 的编辑器**：开始页、机库、房间、战斗、以及六个弹窗页都是可增删的页面，元素可拖动、改尺寸，并绑定按钮行为 / 动态数值 / 显示条件。资产 JSON 没有内置默认值——删光就是空白工程。字段、校验和能量/防御规则见 [`blox-dungoen/README.md`](blox-dungoen/README.md#资产管线)。字体放在 `blox-dungoen/Assets/Fonts/`，由 `ui.json` 的 `fonts` 槽位指定标题与正文字体。

## 操作与循环

WASD 按屏幕方向移动；载具平滑追随鼠标；左键射击；F 与设施及出口交互；Esc 暂停；F11 切换窗口与全屏。

启动先到开始页，点“开始远征”进入机库。界面全部来自 `Assets/Data/ui.json`：开始页、机库、房间、战斗和六个弹窗都是工坊里可编辑的页面，SECTOR / WAVE / 肃清横幅 / 首领血条也是页面元素；删空页面就只剩空画布（游戏内 F5 重载界面、F9 看元素边框）。资产 JSON 同样没有内置默认值，删光就是空白工程。

战斗中战场使用跟随镜头，放大倍率来自 `rules.json` 的 `view.zoom`（1 表示整张地图铺满战场区域）。战斗 HUD 参考战雷：不画面板框，左下角是模块损伤图加载具状态（结构、核心、能量、速度、供给率），右侧竖排是每门炮的弹药与装填。鼠标悬停任意一块会展开明细；组装界面顶部用同一套数字预览草稿布局。

机库提供免费的初始组装、载具科技树、最多两个被动的装配，以及出击入口。远征包含五个战斗房、两个功能房和一个首领房；清房后在出口选择奖励倾向，不能回溯。战斗中不能建造；功能房可安装库存实体模块、升级、整修。修改布局后先应用配置，才能维修或升级。

模块各有血量，外层装甲挡住普通敌弹；结构断连会使外侧模块脱落，靠近回收后可在功能房重新安装。维修恢复已毁模块；脱落模块必须实际回收，不能通过维修复制。

核心归零即死亡，免费返回机库。研究点与蓝图拾取即永久保存；废料、模块与本局强化重置。

## 存档

原生客户端使用 Godot 的 `user://progress-v1.json`，Windows 默认位置是 `%APPDATA%\Godot\app_userdata\BloxDungoen\progress-v1.json`。写入采用临时文件替换并保留 `.bak` 备份，损坏时尝试恢复。当前远征不支持退出续玩。

## 代码分工

- `Definitions.cs`：模块、房间、科技与默认数值。
- `Rules.cs`：占格、连接、旋转碰撞、损毁恢复和强化。
- `CombatReadout.cs`：HUD 与组装预览共用的只读数值（总生命、武器、能耗、速度）。
- `GameModel.cs`：战斗模拟、敌人、掉落、远征、成长。
- `SaveStore.cs`：本地永久进度及备份。
- `Main.cs`：原生窗口、固定步长输入与应用生命周期。
- `ClientUi.cs`：弹窗与提示层（组装 / 科技 / 被动 / 暂停 / 路线 / 结算）。
- `Scripts/Ui/UiRuntime.cs`：按 ui.json 渲染页面、按钮行为与动态数值；页面为空即空画布。
- `Scripts/Ui/UiLayer.cs`：顶层绘制层（文字/按钮/进度条盖在战场之上）。
- `Scripts/Ui/HudCard.cs`：左下角载具状态与右下角火炮装填两块面板的绘制与悬停明细。
- `Scripts/Ui/FontLibrary.cs`：字体槽位加载，标题与正文可以分别换字体。
- `ArenaView.cs` / `StructureView.cs`：战场绘制（含跟随镜头）与结构图。
- `NativeAudio.cs`：程序合成音效；`SelfTests.cs`：Godot 内规则验收。

## 验证

```powershell
# 规则测试，使用隔离存档，不影响玩家进度
& 'D:\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' --headless --path blox-dungoen -- --self-test
```

图形冒烟验收用 `--smoke-test`，截图输出到 `.godot/acceptance-screenshots`。

长期养成节奏、10～15 分钟目标时长和难度仍需真实试玩校准；暂不包含云存档、联机、手柄适配或中途续玩。
