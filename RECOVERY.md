# 排除清单与本机恢复位置

可直接阅读、比较和续接源码。**仓库没有完整运行资源。** 在原机以外仅凭 Git 无法恢复所有图像、音效和历史审阅图。QA 已暂停，勿运行或覆盖任何原件。先读[交接说明](HANDOFF.md)。

## 三套工程的路径

本机共同根目录为 `D:\Game\PvZ_GPT\`。下表原件目录相对该根。按“原件目录 / 清单中的 file”定位。完整清单包含缺件，每行给出相对路径、字节数、SHA-256。

| 入库位置 | 原件目录 | 完整清单 | 原件 → 入库，文件数 | 入库字节 |
|---|---|---|---:|---:|
| baseline/08 | `Coast-Release-Staging-08-INT-01a2b761-20261227/` | [08](inventory/08.csv) | 363 → 245 | 595,584 |
| candidates/R4 | `Takeover-20261227-GameplayHUD-R4-01a2b75e/Candidate/` | [R4](inventory/R4.csv) | 369 → 251 | 699,710 |
| candidates/R5 | `Takeover-20261228-GameplayTools-R5-01a2b75e/Candidate/` | [R5](inventory/R5.csv) | 369 → 251 | 704,844 |

三套工程均保留 38 个 C#、场景、Shader、两份模型桥接源码、四份 JSON、Unity 文本设置和全部 meta。保留缺件的 meta 用于配对，不要提前导入。原样保存混合换行，[ModelLink](baseline/08/Assets/Agents/ModelLink.cs#L15-L17) 按字节校验桥接文件。未提供模型配置或密钥，也未验证接口。

## 每套共同缺少 118 项，7,310,011 字节

[逐项相对路径、大小和 SHA-256](inventory/excluded-project.csv) 对三套通用。三套合计 354 个路径实例，去重后 118 项。

| 类型 | 每套数量 | 每套字节 | 原件内相对位置及处理依据 |
|---|---:|---:|---|
| PNG | 100 | 5,772,400 | `Assets/StreamingAssets/` 下旧图，逐项来源与公开使用条件待核 |
| JPG | 5 | 269,379 | 同上，图鉴和场景背景 |
| WAV | 12 | 1,268,112 | `Assets/Resources/Sfx/`，既有音效说明只支持本机评估，未核实 08 的公开许可 |
| policy | 1 | 120 | `ProjectSettings/PackageManager.policy`，内容不透明，未确认用途和公开必要性，不能认定为密钥 |

105 张图分布在 Art 33、Classic 31、Shore 16、Table 20、Terrain 5。包括来源待核的项目风格背景，不能仅凭文件名推定作者。[图像加载](candidates/R4/Assets/Views/Brush.cs#L125-L145) 和 [声音加载](baseline/08/Assets/Courtyard.cs#L69-L76) 依赖实际文件。将来如获准恢复，只在新的本机独立副本内逐项核对同版原件与散列，按原相对路径配对。策略文件先确认适用性，不擅自替换本机策略。不得用真实档案填补缺件。没有原件或散列不符就保留缺口。

## 三张新增工具图已保留

R4、R5 的 `Assets/StreamingAssets/Classic/` 均含 `hud_mitt.png`（33,682 字节）、`hud_mallet.png`（28,900）、`hud_barrow.png`（34,479）和各自 meta。08 没有这三张图。上游 `Takeover-20261227-GameplayHUD-R3-Delivery-01a2b75e/` 的 [Review/Scope.md 原文](evidence/R3/Scope.md#L13-L15) 记载观察 4.2 后自行绘制，未截取 P04 像素。其 Proof/Static-review.md 说明沿用获选试排。[新增文件表](evidence/R3/changes.csv) 给出散列。两套现件均与记录一致。此为制作记录和文件一致性证据，公开前仍需复核归属和使用范围。

## 其余未重复收录的本机材料

- R5 根的 `R4/` 留底与 R4 Candidate 目录比对无差异，未再复制 369 项、8,009,721 字节。[逐项路径](inventory/R4.csv) 相对 `Takeover-20261228-GameplayTools-R5-01a2b75e/R4/`。包含 179 meta、103 PNG、38 C#、22 asset、12 WAV、5 JPG、4 JSON、2 mjs、policy / shader / txt / unity 各 1。
- [其余 52 项逐文件路径与大小](inventory/excluded-support.csv) 直接相对本机共同根，共 41,681,544 字节。08 的 Proof 和 Rollback 共 36 项，R4 另有 12 项，R5 另有 4 项。合计 12 CSV、7 JSON、7 Markdown、6 补丁、6 脚本文本、5 ZIP、3 份重复 C#、2 numstat、2 SVG、1 log、1 raw。仅列文件名，未收录历史脚本、整包、日志、重复内容或含外部路径的原说明。
- R4 根的 `Review/02-Sun-150.svg` 是用户认可轻灰方向的图，`Review/01-Four-States.svg` 为多状态对照。两者内嵌既有底图，保留在本机。散列见 [R4 原回执](evidence/R4/Delivery.csv)。原件在候选目录的上一级，不能把静态图当作实机截图。

按 08、R4、R5 三个交付根计共 1,535 个文件，未复制 775 项（71,621,298 字节），其中包含重复留底。另从 R3-Delivery 取 08 输入表、变更表与制作记录三份证据。真实存档、旧档、个人资料、凭据、构建缓存、其他工程和无关候选在清点范围外，未对这些位置取数。

08 清单来自 R3-Delivery 的 Proof/08-input.csv。[R3 表](inventory/R3.csv) 来自 R4 的 Proof/R3-input.csv，R4 表来自其 Proof/R4-expected.csv，R5 表用 R4 表与 [5 项变更](evidence/R5/changes.csv) 整理。此次重新读取三套工程共 1,101 项的路径与 SHA-256，分别与版本清单、入库副本加缺件清单对齐。未重新验证 R3 整个原目录，未执行恢复、补丁或运行验证。
