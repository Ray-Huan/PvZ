# PvZ 换账号交接 · 2026-12-28

**先看 R4 的 HUD，再单独看 R5 的工具输入。用户暂停了 QA。** 现阶段只读源码、对照文件、记录问题。不要运行脚本、Unity、项目、测试、构建、模型调用或游戏，不重试被拦操作或变体，不绕过防护，不动真实档案、旧档、原工程、其他候选、权限或安全与网络设置。不推送、不合并。

## 拉取后先做什么

1. **交接分支已推送到 GitHub，源码提交已核对。** 请从 [Ray-Huan/PvZ 的 `handoff/20261228-08-r4-r5` 分支](https://github.com/Ray-Huan/PvZ/tree/handoff/20261228-08-r4-r5) 读取最新交接文档。源码快照为 `553339dcc10be6a92eb732598cb255db62be4aca`。默认分支 `main` 仅保留一行标题，提交为 `f14d2341f693aa1db6a1b1e131dfe31fe3728115`。
2. 先读[恢复说明](RECOVERY.md)，用各版清单核对相对路径、字节数和 SHA-256。三个源码目录互相独立，可直接逐文件比较。没有原机器时也能看代码、设置、场景、工具图、差异和待决事项。不要把目录叠加、在快照里套补丁或直接导入 Unity。
3. 先比 [08](baseline/08/) 与 [R4](candidates/R4/)，再比 R4 与 [R5](candidates/R5/)。确认上一轮改动的适用范围，另记差异。若上游已变化，保留现场，在另获授权的新副本逐项处理，禁止整目录覆盖。未确认的设计交回用户决定。

## 实际基线和继承关系

这是本地文件快照，未发现可继承的工程 Git 历史。**工程基线为 08-INT** 的 `Assets`、`Packages`、`ProjectSettings`，未取工作区根目录的网页工程、旧 Unity 工程或场景 A/B 等平行分支。08 留档显示从 06 输入经过 Gameplay、Probes、Atlas、BattleHUD 整理，历史记录有换行修复和 HUD 首次失败后的重试。未重放这些操作。08 的目录名、构建配置仍用的 Dot06 名称与参考游戏的 4.2 是不同标识。

| 阶段 | 相对上一步的工程差异 | 如何定位 |
|---|---|---|
| 08 | 363 项原件，Unity 6000.7.1f1，场景 `Assets/Courtyard.unity` | [08 清单](inventory/08.csv) · [版本](baseline/08/ProjectSettings/ProjectVersion.txt) |
| R3-Delivery | 以 08 为比较起点，改 5 个 C#，新增 3 张工具图及 3 个 meta。保留所选试排，R3b 未采用 | [差异](evidence/R3/changes.csv) · [R3 清单](inventory/R3.csv) · [制作记录](evidence/R3/Scope.md#L13-L15) |
| R4 | 唯一直接输入是 R3-Delivery 的 Candidate。改 Courtyard、Harbour、Toolbar 共 3 个 C#，+8/−7 行 | [三文件表](evidence/R4/changes.csv) · [修改前原文](evidence/R4/before/Assets/) · [完整原件清单](inventory/R4.csv) |
| R5 | 从 R4 Candidate 另复制。只改 Courtyard、Equipment、Toolbar、ToolPointer、SlotProbe 共 5 个 C#，+92/−9 行。原交付的 R4 子目录是留底 | [五文件表](evidence/R5/changes.csv) · [完整原件清单](inventory/R5.csv) |

08 → R4 累计变更 7 个 C#，包括 `Checks/LayoutProbe.cs`、`Checks/SlotProbe.cs`、`Courtyard.cs`、`Views/Brush.cs`、`Views/Equipment.cs`、`Views/Harbour.cs`、`Views/Toolbar.cs`，另增上述 6 项。R4 的三文件增量不能直接用于 08。R3 只存前置证据，R4 其余文件与 R3 清单对应。两套候选均包含自身的完整源码范围，未合入 08 或主分支。

[R4 证据](evidence/R4/) 的 03 正向、04 反向只对应 R3 ↔ R4。[R5 证据](evidence/R5/) 的 01 正向、02 反向只对应 R4 ↔ R5。原始补丁首层是版本目录，以下从 Assets 开始。正反向互为替代，不能叠加。Delivery.csv 的路径相对各自原交付根，含未入库文件。未应用补丁或试回滚。需要退回对照时直接读上一步快照。

## 用户决定与源码现状

- 先做基础植物、僵尸和已有模式，界面参考 4.2，暂不做融合或花园。保留用户档案、存档、卡组、历史和回放。当前 [卡库](baseline/08/Assets/Rules/Game.cs#L78-L89) 各六种，[冒险](baseline/08/Assets/Courtyard.cs#L26-L32) 四关。[挑战等入口](baseline/08/Assets/Views/Harbour.cs#L72-L97) 未开放。速度上限 3 倍，[暂停菜单](baseline/08/Assets/Views/PauseMenu.cs#L10) 有 1、2、3 档，不能据此推断所有模式都允许加速。
- AI 对 AI、人对 AI 的 PK 不设难度。人与 AI 各自对战游戏时使用难度。区分 [冒险关卡难度](baseline/08/Assets/Views/Harbour.cs#L221)、[智能体配置](baseline/08/Assets/Views/Lobby.cs#L202-L209) 和 [PK 固定策略及旧记录](baseline/08/Assets/Courtyard.cs#L223-L232)。入口、自动选卡和实际策略需交叉复核。API 赛前选卡仍有[未联调提示](baseline/08/Assets/Courtyard.cs#L168)。
- 限时 PK 确认两种结果。僵尸到房屋则僵尸胜，时间结束且僵尸全部消灭则植物胜。其余情形不得推定平局、加时或任一方胜。[当前防线](baseline/08/Assets/Rules/Combat.cs#L121-L136) 有车时首次过线先拦截，须复核“到房屋”与代码中突破点的对应关系。[新规则到时仍有僵尸](baseline/08/Assets/Rules/Game.cs#L115-L118) 进入待裁定，见[结算](baseline/08/Assets/Rules/Combat.cs#L186-L190)、[待裁定留存](baseline/08/Assets/Session/Scrapbook.cs#L122-L130)。旧规则保留兼容分支，不能用它替用户补定新规则。

## HUD 的验收边界

优先保留场上敌人数，移除用户所指的常驻“击退”数。R4 [底栏](candidates/R4/Assets/Views/Toolbar.cs#L339-L356) 保留敌人数，悬停时间线和战报仍有击退统计。不要扩大到删除统计逻辑。卡价要保留小阳光。灰黑半透明冷却随进度变亮，不显示冷却秒数。资源不足时整卡要有明显区别。

R4 [卡面](candidates/R4/Assets/Views/Toolbar.cs#L195-L229) 给图像和卡纸叠 24% 的 `#3A4042`，重绘浅底价签、红数字和资源标志。冷却取真实剩余比例，不足时给价签留空。[悬停](candidates/R4/Assets/Views/Toolbar.cs#L262-L272)、[点击或数字键拒绝](candidates/R4/Assets/Courtyard.cs#L296) 和 [PK 选卡焦点](candidates/R4/Assets/Views/Harbour.cs#L423) 去掉冷却秒数。图鉴、攻击间隔等时间信息保留。

用户认可的是 150 阳光静态图中的轻灰方向。按[冒险费用](candidates/R4/Assets/Rules/Defense.cs#L7-L18)，175 和 200 分别差 25、50，150 樱桃炸弹只满足费用条件。图稿是静态合成，不能证明实际亮度、过渡、可种植或热区。R4 的锤、车只画图。后续重点核对刚好够、差一点、冷却最后一刻、冷却叠加不足、选中、悬停及 PK 双栏，兼顾文字裁切、缩放、右上菜单和指针遮挡。

## R5 的试探范围

仅在从选卡页新开的本地玩家冒险临时允许试拿，资格绑定本局对象，不写永久解锁。[进入逻辑](candidates/R5/Assets/Courtyard.cs#L238-L260) 与 [输入限制](candidates/R5/Assets/Views/Equipment.cs#L8-L47) 排除旧局、续玩、菜单重开、回放、PK、挑战、AI 控制、观战、计费局。暂停、面板、编辑和失焦不应接收新工具操作，仍待实测。

- J 或第 3 格试拿锤，K 或第 4 格试拿空车。重复选择、右键或 Esc 放回空工具，也可切换。参考键 4/5 与 08 的数字选卡冲突，继续选第 4/5 张卡。J/K 尚未定为正式键位。保留 X/G、H、空格及其余数字输入。
- [草坪分流](candidates/R5/Assets/Views/Equipment.cs#L83-L91) 拒绝敲击和装载，空车最多提示植物名。**没有锤击、植物暂存、放回、相关伤害、扣费、冷却或回放动作。** 选择值 −5/−6 只用于界面。[工具槽](candidates/R5/Assets/Views/Toolbar.cs#L303-L322)、[指针](candidates/R5/Assets/Views/ToolPointer.cs#L59-L71)、[条件检查源码](candidates/R5/Assets/Checks/SlotProbe.cs#L65-L81) 均未运行。
- 4.2 参考记录提及锤的小范围伤害和 60 秒冷却、植物成功放回后车冷却 30 秒。不能套给空工具。锤的形状、边界、特殊目标、费用、起算点与解锁待定。车的保留字段、暂存期间计时、取消、非法落点、退出与重载待定。手套移位及行防线车是不同机制。后续还要复核同帧键鼠竞争、连按、失焦恢复、阳光拾取与拖卡、记录和旧档兼容，不能虚标可用。

## 为什么继续暂停 QA

[启动入口](baseline/08/Assets/Courtyard.cs#L46-L77) 默认使用 `Application.persistentDataPath`，另有 Probe06、PlayerData06 分支。[构建设置](baseline/08/Assets/Editor/BuildDeck.cs#L13-L20) 仍有 Dot06 身份。复制工程和换账号均不能证明写入目标隔离。

[Archive](baseline/08/Assets/Session/Scrapbook.cs#L210-L249) 会创建目录和 writer.lock，读取 garden-sun-preview.json 或备份，缺少时还可能读旧 garden.json。启动可先结算或清理旧局并写档，然后才载入美术和声音。[Battle](baseline/08/Assets/Session/Battle.cs#L125-L174) 也有开局、自动、待裁定、结束与离场写入。缺图不能保护存档。不要查看、复制或试用真实档案，不把旧存档纳入恢复。

用户恢复 QA 且独立核实读写、回退、旧档探测和模型配置均与真实数据隔离后，才考虑在新副本用合成资料验证。当前未执行任何测试、构建、运行、回放、联机、补丁应用或回滚。源码、SHA-256 和文件差异仅支持静态结论。过往其他版本的验收不能沿用。
