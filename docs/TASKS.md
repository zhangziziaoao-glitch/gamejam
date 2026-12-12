# 任务板

文档：`docs/design/GDD.md`（策划案，唯一数值来源）· `docs/design/ARCHITECTURE.md`（技术方案）· `docs/art/ART_BIBLE.md`（美术规范）· `docs/art/PROMPTS.md`（出图提示词）

> - 任务里只写**引用的章节号**，数值以 GDD 为准；GDD 改了，按新数值改配置即可。
> - 优先级：**P0** = 可玩闭环（能从第 1 天玩到春归 / 长冬）；**P1** = 完整核心；**P2** = 加分项。
> - GDD 第 0 节的「四条硬规则」（算术藏进画面、不误触、不跑腿、关系有回报）是所有 UI 任务的验收底线。

| 编号 | 优先级 | 任务 | 负责人 | 状态 | 依赖 |
|---|---|---|---|---|---|
| T00 | P0 | Unity 工程初始化 | 沃克巴蒂 | 已合并 | — |
| T01 | P0 | Core 骨架：状态、配置、随机数、dotnet 测试工程 | Codex → 沃克巴蒂 | 已合并 | — |
| T05a | **P0 最先做** | **可玩场景**：房间改成一整张图分层（用户 2026-12-12 定），**第一步先在 Unity 里跑通“屋外 / 屋里 / 立着的东西”三层和遮挡**；再把“夜里、炉火旺、猫在炉边”这一个画面做到和参考视频接近〔2026-12-12 Claude 改〕 | Claude 写代码 / 沃克巴蒂 在 Unity 里跑和截图 | 第一步代码已推送，等运行截图〔2026-12-12 Claude 改〕 | — |
| T02 | P0 | Core 白天行动 + 结果预览（含摇树保底）〔2026-12-12 Claude 改〕 | Codex | 需修改（`docs/reviews/T02.md`）〔2026-12-12 Claude 改〕 | T01 |
| T03 | P0 | Core 夜间结算、换天、结局判定 | Codex | 已通过，等 T02、T04 改完一起合并（`docs/reviews/T03.md`）〔2026-12-12 Claude 改〕 | T02 |
| T04 | P0 | Core 窗口：来客、开窗预览、交易、取暖费 | Codex | 需修改（`docs/reviews/T04.md`）〔2026-12-12 Claude 改〕 | T01 |
| T05 | P0 | 界面：HUD + 窗口 / 壁炉第一视角 + 树 / 床面板，接 Core（房间、走动、灯光在 T05a）〔2026-12-12 Claude 改〕 | Codex（在 Unity 里直接做）〔2026-12-12 Claude 改〕 | 待开始（Core 合并后开始） | T02–T04 |
| T06 | P0 | 存档、标题、开场信、日记、结局（含春归开门） | Codex | 待开始 | T05 |
| T07 | P1 | 特殊动物温度门槛、窗口升级额外客人 | Codex | 待开始 | T04 |
| T08 | P1 | 四设施升级 | Codex | 待开始 | T02 |
| T09 | P1 | 好感、普通客人小心愿、2 心礼物、特殊物资、评级 | Codex | 待开始 | T04 |
| T10 | P1 | 寒潮排程与预报 | Codex | 待开始 | T03 |
| T11 | P2 | 特殊道具、第二棵树 | Codex | 待开始 | T08 |
| T12 | P2 | 请客人帮忙 | Codex | 待开始 | T09 |
| T13 | P2 | 特殊事件 | Codex | 待开始 | T09 |
| T14 | P2 | 无尽模式 | Codex | 待开始 | T03 |
| T15 | P0 | 美术资源（详见 `docs/tasks/T15-art.md`）：房间改成**一整张图**（用户 2026-12-12 定，先用 `Assets/Art/Room/room_main.jpg`），立着的东西从同一张图里抠；同构图重绘试过一次不如原图，房间继续用这张〔2026-12-12 Claude 改〕 | 用户 / Codex | 需修改 | —〔2026-12-12 Claude 改〕 |
| T16 | P1 | 平衡模拟器：跑三条路线的 10 天曲线（GDD 17.5） | Codex | 待开始 | T03、T09 |

状态：`待开始` → `进行中` → `待审查` → `需修改` → `已通过` → `已合并`

---

## T00 Unity 工程初始化
- Unity **6000.0.64f1**，**2D (URP)**，工程直接建在仓库根目录。所有设置都通过编辑器（或 MCP）完成，提交编辑器生成的文件，不要手写 Unity 的 YAML / asset 文件。
- 提交 `Packages/manifest.json`、`Packages/packages-lock.json`、`ProjectSettings/*.asset` 和所有 `.meta`；包依赖不能用本机绝对路径。
- Asset Serialization = Force Text；Version Control = Visible Meta Files。
- 按 `ARCHITECTURE.md` 建目录和三个 asmdef（Core 勾选 No Engine References）+ 测试 asmdef。
- `Assets/Scenes/Main.unity` 加入 Build Settings；Game 视图 1920×1080。
- 按 `ART_BIBLE.md` 第 10 节设置 Transparency Sort Axis 和 Sorting Layers。
- **验收**：`Library/` 等目录未提交；资源都有 `.meta`；`ProjectSettings/ProjectVersion.txt` 已提交；Core 里没有任何 `UnityEngine` 引用。

## T01 Core 骨架
- **可以和 T00 并行，不需要 Unity**：从最新的 `main` 拉分支 `codex/T01-core-skeleton`（删掉旧的同名分支重建），只新增 `.cs` 文件和 `tools/CoreTests`，用 `dotnet test` 验证。Core 的 asmdef 由 T00 提供，不要在 T01 里重复创建。`.cs` 文件的 `.meta` 等 T00 合并后在本机 Unity 打开工程时生成，再补交。
- `ItemId`（8 种物品）、`Inventory`。
- `GameConfig`：GDD 第 13 章数值手册的**全部**数值，以及第 9.1 节 15 位客人表（`GuestDef`：需求、普通/特殊、买卖价格、喜好）。
- `GameState`：天数、剩余行动、体温（十分之一度）、室温、火、冰晶、库存、设施等级、好感、随机数状态、当天访客、是否已开窗。
- `GameRandom`：可序列化的随机数（GDD 10.3）。
- `GameSession`：`NewGame(seed)`、`Check(cmd)`、`Execute(cmd)` 骨架。
- `tools/CoreTests`：dotnet 测试工程，编译 Core 源码；README 写清楚 `dotnet test` 怎么跑。
- **验收**：初始状态与 GDD 13.1 一致；同一种子生成同样的随机序列；`dotnet test` 通过。

## T02 Core 白天行动 + 结果预览
- 添木头 / 木炭、摇树、烹饪、煮茶、生吃。规则：GDD 4.2、第 5–8 章。
- **摇树保底**（GDD 7.1，用户 2026-12-12 加）：主树上一次空手，下一次一定不空手，按 40 : 30 : 20 抽；“上一次是否空手”放进 `GameState`，跟存档一起存（GDD 10.3）。测试要覆盖：空手后下一次必不空、跨天仍生效、同一种子结果可复现。〔2026-12-12 Claude 改〕
- 每次花行动的动作结束后，按 GDD 6.3 的顺序结算（火消耗 → 室温向火势目标靠拢 ±3）。
- `Check` 返回：能否执行、禁用原因（GDD 第 18 节）、**是否花行动**、**执行后的火 / 室温 / 体温预览**（GDD 15.8）。
- 行动用完 → 自动开窗判定 → 自动入夜（接口留给 T03 / T04）。
- **验收**：
  - 测试覆盖火 1/2、室温 39/40、火 12、体温归零禁用（GDD 5.2）等边界。
  - 每个命令都有测试断言「`Check` 的预览 == `Execute` 之后的真实状态」。
  - GDD 4.4 教程第 1–4 步的数值逐步一致。

## T03 Core 夜间结算、换天、结局
- 严格按 GDD 10.1 的顺序；公式见 10.2；床铺加成先读配置（升级在 T08）。
- 第 10 夜后 → 春归；体温 ≤0 → 长冬。每一步写日志，供小屋日记显示。
- `Check(Sleep)` 给出今夜结算的预览（GDD 15.8「睡下按钮」）。
- **验收**：GDD 13.5 十天曲线做参数化测试；GDD 4.4 教程 6 步端到端测试。

## T04 Core 窗口（P0 版）
- 来客：GDD 9.2（P0 只做 2 位随机普通客人；特殊动物在 T07）。
- **开窗预览**：`Check(OpenWindow)` 返回「现在开窗会来谁」「再升 X° 还会来谁」，以及是否需要二次确认（GDD 9.2「开窗预览与确认」）。P0 阶段没有特殊客人，接口先做好，T07 补全逻辑。
- 第一天教程第 4 步之前不能开窗（GDD 4.4）。
- 交易：GDD 9.4；取暖费：GDD 9.5，在夜间结算第 1 步发放。
- **验收**：限购、价格、取暖费边界（室温 = 需求、高出 29/30）、教程开窗锁都有测试。

## T05a 可玩场景（P0，Claude 写代码；和 Codex 的 Core / T05 同时进行）〔2026-12-12 Claude 改〕
**目的**：在引擎里把**一个画面**做到和参考视频接近——**夜里、炉火旺、猫站在炉边**。灯光、下雪、声音、调色、屋外露出、界面框架全部在这个画面里做齐，并排对比接近了再做别的。最终标准见 `docs/art/ART_BIBLE.md` 第 0 节。

**第一步：房间图在 Unity 里跑通（做完先停下给用户看）**〔2026-12-12 Claude 改：整段重写，原来的“方块白盒 + 三个滑块定比例”作废〕
- 用户定了房间用一整张画好的图（`Assets/Art/Room/room_main.jpg`），比例就按这张图：猫高 = 门高 ÷ 1.6，约画面高 16%。不再拖滑块，方块白盒不用了。
- 分层、遮挡、轮廓加粗的规则见 `ART_BIBLE.md` 5.1；布局数据在 `Assets/Art/Room/room_main.json`，抠图脚本是 `tools/art/cut_room.py`。这些文件都在 `claude/T05a-room` 分支，合并前 main 上没有。
- 菜单 `GameJam/T05a Build Room` 一键搭场景：屋外整张图（只吃屋外光）→ 屋里层（吃屋里的光和炉火）→ 19 件立着的东西和猫按脚底线排前后；可走地板、挡路区、壁炉都是多边形碰撞；炉口发光、火光、马灯、烟、落雪、排线、调色按 JSON 里的位置放。
- 镜头固定一屏，不跟随（GDD 第 2 章、`ART_BIBLE.md` 5.0–5.1）。猫走过整块地板 0.6 秒（要求 ≤ 0.8 秒）。
- **代码（用户 2026-12-12 要求 Claude 直接写）**：在 `claude/T05a-room` 分支。沃克巴蒂**不改 T05a 的代码**，只负责：拉分支 → 在 Unity 里运行 → 截图 → 把 Console 报错原文发回来；编辑器生成的 `.meta`（新图、新脚本）和搭好的 `Main.unity` 由沃克巴蒂提交到这个分支。
- 交给用户看：夜里火 12、猫在炉边的截图，再加一张猫走到桌子后面（只露出头）的截图，然后**停下**。用户看过后再做下面的事。

- 场景 `Main.unity`，机位 A（`ART_BIBLE.md` 5.0–5.1）；灯光和时间参数照 `ART_BIBLE.md` 9.1。
- **能做的事**：点地板猫走过去（≤ 0.8 秒走过整间屋）；桌子、床挡住猫（Y 轴排序）；点壁炉添柴（调用 Core）；调试面板能拖火势、切白天 / 傍晚 / 夜里，并能一键隐藏。
- **画面和氛围**：按审查文件 `docs/reviews/T05a.md` 的第 1–12 条做（删色块、炉口方块、过曝、墙不被照亮、屋外露出、暗角、下雪 / 火光闪烁 / 烟 / 呼吸、声音、调色、新灯光模型、风格化）。
- **临时美术**：没有正式图的东西先不放；有正式图就换上（来自 T15）。
- **交付**：代码在 `claude/T05a-room`；4 张截图（白天火 0、白天火 6、夜里火 0、夜里火 12）、一段带声音的 20 秒录屏、和参考视频的并排对比，以及三遍自检记录（`AGENTS.md`）。

## T05 主视角与 UI
- **分工**〔2026-12-12 Claude 改〕：用户要求 Core 审过、合并后，Codex 直接在 Unity 编辑器里做界面。为了不和 T05a 改同一份东西：
  - **Codex 做（分支 `codex/T05-ui`）**：`GameController`（`Assets/Scripts/Game/GameController.cs`，挂在场景里，持有 `GameSession`；所有按钮都经它 `Check` / `Execute`，转发 `StateChanged`，见 `ARCHITECTURE.md`）；HUD（体温条、温度计和「下一次行动后」箭头、剩余行动、冰晶）；窗口第一视角（今日来客、开窗预览和二次确认、交易、取暖费预览）；壁炉第一视角（添柴、烤食、煮茶）；树和床的小面板（摇树；只存档 / 睡下和今夜预览）；快捷键 1–5；禁用原因；「⏳1 / 免费」标记。界面代码放 `Assets/Scripts/UI/`（`GameJam.UI` 程序集）；界面先做在单独的场景 `Assets/Scenes/UI_Dev.unity`（或 prefab）里。
  - **Codex 不碰**：`Assets/Scenes/Main.unity`、`Assets/Editor/GreyboxSceneBuilder.cs`、`Assets/Scripts/Game/` 里已有的 `Greybox*.cs` 和 `SpriteAnimator.cs`、`Assets/Art/Room/`——这些在 `claude/T05a-room`，由 Claude 做。
  - **两边怎么接**：Codex 在 `GameController` 里提供入口 `Interact(Hotspot)`（`Hotspot` = `Window / Fireplace / Bed / Tree`），UI 订阅它打开对应面板。入口放在 `GameController` 是因为 `GameJam.UI` 引用 `GameJam.Game`，反过来不行。Claude 在 T05a 里让猫走到这些地方时调用它，灯光读 `GameController` 里的火势。两边都合并后，由 Claude 在 `Main.unity` 里接起来。
  - 场景、prefab 和 `.meta` 都由 Unity 编辑器生成，不手写。
- 操作与移动：GDD 第 3 章；画面与镜头：GDD 第 2 章 + `ART_BIBLE.md` 第 5 节；UI：GDD 第 15 章。
- 美术没到位时用色块占位，尺寸、锚点、文件名和 `ART_BIBLE.md` 一致，之后直接替换。
- **验收（人工，写进交接说明）**：
  - [ ] 能从第 1 天玩到春归或长冬
  - [ ] 从房间一头走到另一头 ≤ 0.8 秒；点物件后自动走过去并交互（走动在 T05a，Codex 只管走到后打开对的面板）〔2026-12-12 Claude 改〕
  - [ ] 快捷键 1–5 在鸟瞰和第一视角里都能用；窗口和壁炉两个第一视角可以直接互切
  - [ ] 每个花行动的按钮有「⏳1」，不花的有「免费」；悬停显示火 / 室温 / 体温的落点
  - [ ] 温度计上有「下一次行动后」的室温箭头
  - [ ] 开窗按钮一直显示「现在开窗会来……」；需要时弹二次确认
  - [ ] 每个禁用按钮都显示原因
  - [ ] 室内光随火势变化（`ART_BIBLE.md` 第 9 节；T05a 由 Claude 做，Codex 不用管）〔2026-12-12 Claude 改〕

## T06 存档与流程
- 标题界面（新游戏 / 继续）、外婆的开场信、夜间小屋日记、春归 / 长冬结局画面。
- 春归结局的「门被铲开」演出：GDD 12.1。门外按达到 3 心的客人摆站位。
- 床铺「只存档」与「睡下自动存档」；单档位；随机数状态一起存（GDD 10.3）。

## T09 好感与小心愿（P1，先写要点）
- 好感、2 心礼物、初见台词：GDD 9.3。
- **普通客人小心愿**：GDD 9.3「普通客人的小心愿」，显示在访客卡上。
- 特殊物资：GDD 9.7；评级：GDD 12.5。

## T16 平衡模拟器（P1）
- 在 `tools/` 下写一个命令行模拟器，直接调用 Core，用几种固定策略（烧火 / 关系 / 省行动）各跑 1000 局。
- 输出每条路线的通关率、第 10 天体温分布、评级分布。
- 目标见 GDD 17.4、17.5（三条路线通关率差距 ≤ 10 个百分点）。

（T07、T08、T10–T14 在 P0 合并后再细化。）
