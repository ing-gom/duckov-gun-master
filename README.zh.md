# Gun Master

[English](README.md) · [한국어](README.ko.md) · **简体中文**

**逃离鸭科夫（Escape from Duckov）** 的武器熟练度系统模组。通过使用武器获得经验值并升级，让武器变得更强。

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-Gun%20Master-1b2838)](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

> ⚠️ **此模组需要 Harmony 模组。**

![thumbnail](docs/thumb.png)

---

## 主要功能

**枪械熟练度** —— 手枪、冲锋枪、突击步枪、战斗步枪、狙击步枪、霰弹枪、马格南、能量枪、弓和火箭均可通过爆头命中、击杀敌人和爆头击杀奖励获得经验值。每次升级时，15 种属性中的一种会随机提升，支持 100 级及以上。

**近战武器熟练度** —— 通过普通攻击和击杀敌人获得经验值，升级时近战专用的 7 种属性中的一种会提升。

**属性点模式** —— 将升级获得的点数直接投入想要的属性。每级获得 1 点，每 10 级额外获得 2 点；对同一属性重复投资时成本会逐次增加 1 点。可消耗游戏内金钱重置。通过库存右键菜单 →「熟练度」或快捷键（默认 `K`）打开。

**里程碑记录** —— 查看目标达成情况与里程碑统计的界面，提供标签筛选、搜索、武器网格和统计侧边栏。每达成一个目标可获得 1 点自由点数（最多 20 点，近战武器 19 点）。在基地按 `H` 键，或与 Jeff（NPC）互动打开。

**熟练度传承** —— 从 30 级以上的武器中提取熟练度并传承给其他武器。提取过程中会损失部分熟练度，也有较低概率完整传承。被提取武器的等级、熟练度和属性都会重置。在基地与 Jeff（NPC）互动打开。

**设置选项** —— 自动/手动分配切换、强化倍率（0.1 倍~10 倍）、经验值获得倍率（0.1 倍~10 倍）、经验值图标显示、快捷键设置、手动备份（最多 10 个）、武器等级上限、1 点投资模式以及快捷键开关。

## 工作原理

熟练度由游戏自身的伤害事件驱动，UI 则通过 Harmony 嫁接到已有面板上：

| 区域 | 挂钩位置 |
|---|---|
| 命中·爆头·击杀经验值 | `Health.OnHurt` / `Health.OnDead` 事件 |
| 物品图标上的等级徽章 | `ItemDisplay.Setup` / `ItemDisplay.Refresh` |
| 右键菜单中的「熟练度」项 | `ItemOperationMenu.Initialize` / `Setup` |
| ESC 面板中的设置标签页 | `OptionsPanel.Setup` / `OptionsPanel.OnOpen` |
| Jeff（NPC）交互选项 | `InteractableBase.Awake` / `Start` / `OnEnable` / `OnInteractStart` |
| 物品提示框中的熟练度信息 | `ItemHoveringUI.onSetupItem` / `onSetupMeta` |
| 地图切换时的保存与读取 | `SceneLoader.onStartedLoadingScene` / `onAfterSceneInitialize` |

熟练度数据保存在每件物品自身的变量中，因此会随武器一同保留并在存读档后依然有效；目标与里程碑按存档槽保存。

基地与战斗地图的判别只使用 `LevelConfig.isBaseLevel`，绝不依赖场景名匹配，并且模组从不更改 Unity 的活动场景。
这两条规则都源于曾经违反它们导致某张地图敌人无法刷新 —— 参见
[`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md)。

## 安装

**Steam 创意工坊（推荐）** —— 在[创意工坊页面](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448)订阅。请确保同时安装并启用 Harmony 模组。

**手动安装** —— 将构建好的模组文件夹复制到：

```
<Escape from Duckov>/Duckov_Data/Mods/GunMaster/
```

## 从源码构建

环境要求：

- [.NET SDK](https://dotnet.microsoft.com/download) —— 使用 10.0.x 构建并验证
- 已安装 Escape from Duckov（Ducky SDK 需要引用游戏程序集）

```bash
git clone https://github.com/ing-gom/duckov-gun-master.git
cd GunMaster
dotnet build -c Release
```

构建产物会直接部署到 `<Escape from Duckov>/Duckov_Data/Mods/GunMaster/`，构建完成后即可启动游戏。

如果游戏不在 Steam 默认路径，请将 `Local.props.example` 复制为 `Local.props` 并填写你的路径：

```xml
<Project>
  <PropertyGroup>
    <DuckovFolder>D:\Games\Escape from Duckov\</DuckovFolder>
  </PropertyGroup>
</Project>
```

`Local.props` 已被 git 忽略，因此本地路径不会被提交。

## 项目结构

| 路径 | 内容 |
|---|---|
| `ModBehaviour.cs` | 模组入口、生命周期、场景事件、快捷键 |
| `Systems/` | 熟练度逻辑、经验值、属性强化、数据存储 |
| `Systems/PlayerProficiency/` | 玩家绑定熟练度、目标与里程碑 |
| `UI/` | 里程碑记录、熟练度传承、属性窗口、熟练度条 |
| `Patches/` | Harmony 补丁（物品显示、选项面板、可交互对象） |
| `Helpers/` | 通用辅助类（场景判别、类型缓存、本地化、存档槽） |
| `Settings/` | ESC 选项面板中的设置标签页 |
| `assets/` | `info.ini`、本地化文件、创意工坊说明、图标 |
| `docs/` | 设计文档与技术笔记 |

修改代码前建议先阅读这两份文档：

- [`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md)（韩文）—— 如何区分基地与战斗地图，以及为什么在本游戏中绝对不能更改 Unity 的活动场景。曾因此导致某张地图的敌人无法刷新。
- [`docs/Troubleshooting_ErrorLog.md`](docs/Troubleshooting_ErrorLog.md)（韩文）—— 已知问题与日志收集方法。

## 问题反馈

请在 [Issues](https://github.com/ing-gom/duckov-gun-master/issues) 中附上：

- `Player.log`（或最后 200~300 行）
- 同时启用的其他模组列表
- 复现时的地图名称与大致游玩时长
- 复现步骤

日志文件位置：

```
Windows   %USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Player.log
macOS     ~/Library/Logs/TeamSoda/Duckov/Player.log
```

同一文件夹下的 `Player-prev.log` 是上一次会话的日志。如果已经关闭游戏，请在重新启动前先复制出来。

## 注意事项

- **停用模组** —— 停用模组后再重新启用，武器上的熟练度数值可能会被重置。
- **异常退出** —— 发生崩溃或强制关闭时，熟练度数值可能被重置或回滚。
- **恢复备份** —— 模组数据以最新版本为基准保存，恢复旧备份可能会重置当前的升级进度。

## 鸣谢

- 部分图标来自 [Icons8](https://icons8.com)，并遵循 Icons8 许可协议。
- 代码与图像在 AI 协助下完成。

## 许可证

本仓库的源代码采用 [MIT](LICENSE) 许可证。第三方资源保留各自的许可证，详见 [NOTICE.md](NOTICE.md)。

## 免责声明

本项目为非官方粉丝模组。*Escape from Duckov* 及其相关资源归 **TeamSoda** 所有。本项目与 TeamSoda 无隶属、认可或赞助关系，且不包含任何游戏资源或反编译的游戏代码。

## 作者

inggom —— Escape from Duckov 模组，与 Slay the Spire 2 的 [sts2-*](https://github.com/ing-gom?tab=repositories) 系列模组出自同一作者。
