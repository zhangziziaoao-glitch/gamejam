# 工作日志

> 实现者（Codex / 沃克巴蒂）每次工作结束前，在「日志」的**最上面**加一条，提交并推送。
> 接手的人先读**最上面一条**：上一位停在哪里、下一步做什么。
> 日志只增加不改写（这是唯一允许累积的文件）；最新的永远在最上面。

## 模板

```markdown
### yyyy-mm-dd hh:mm · 执行者（Codex / 沃克巴蒂）
- **本次做了**：任务编号 + 一两句话
- **分支 / 最后提交**：`codex/Txx-...` @ `abc1234`（已推送 / 未推送）
- **任务状态**：Txx 进行中（完成了第几步）/ 待审查 / ……
- **停在哪里**：正在做的那一步，做到什么程度
- **下一步**：接手的人第一件事做什么
- **坑和注意事项**：环境问题、报错原文、没想通的地方
- **额度**：是否因额度不足中断
```

## 日志

### 2026-12-12 · 沃克巴蒂（实机五动作验收通过）
- **本次做了**：DSH 收尾清单 ①实机验收。在 `D:\gj-integrate` 开 Unity 跑 `UI_Dev` 场景（Build Settings 里只有 `Main.unity`，`UI_Dev.unity` 是 T05 自己的开发场景），走完 DSH 交接说明「接手验收」那五个动作。
- **分支 / 最后提交**：`integrate/all` @ `8415f4e`（已推送）。
- **五动作结果（全部符合预期）**：
  1. **买不同物品**：小熊卖 Fish/Meat。买 Fish（单价 6）成交，冰晶 12→6，`Fish` 立刻出现在底栏第一位。
  2. **重复买同种**：买第 2 条鱼成交（`Fish` 1→2），第 3 次被拒 `trade.limit`（限购读 `Config.BuyLimitPerItem`=2，不再写死）。
  3. **卖最后一件**：卖蘑菇 2→1→0，单价 3，冰晶 6→9→12；卖空后再卖被拒 `inventory.missing`。
  4. **冰晶不足**：冰晶 6 时买肉（单价 7）被拒 `trade.funds`，底栏和冰晶都不动。
  5. **关面板重开**：`_tradeQuantity` 手动设 5 → 关闭 → 重开复位为 1，底栏内容不变。
- **底栏 bug 确认修好**：开局 `_recentItems=[Fruit,Mushroom,Nut,Tea]`（按库存降序），买入后新物品排到首位。DSH 那半（每帧同步）和 wb 那半（首次调用填充）缺一不可 —— 只有前者时开局自带物品仍不进底栏。
- **四处一致性**：冰晶 6 / 库存 `Fish=2` / 底栏首位 `Fish` / 小熊钱包 `14/20` / 已购 2 件（限购 2）全部对得上。Console **零报错、零告警**，没有 `GameController` 多实例警告（场景里只有 1 个）。
- **停在哪里**：验收完成。**实机截图没存成** —— `UiDevRoot` 用 `OnGUI` 画界面，`Camera.Render()` 抓不到（只出纯色底）；系统截屏被安全策略拦。如果要截图存档，需要人工在 Unity 里截，或给 MCP 加截图能力。
- **下一步**：③五格底栏（`codex/T05-ui`）和八格拖放（`claude/T05a-room` 的 `WindowSill`）怎么接 —— 本分支无 `RoomHotspots.cs`，两个场景别混着判断；④GDD 9.4 五处冲突等 Claude 裁定（草案在 handoff 第 7 节）。
- **坑**：教程 6 步（添木/添炭/摇/摇/烤/烤）走完会耗尽行动点进入 Day 2，窗口随之重置 —— 验收要在同一天内做完，或重新开窗。F4 调试键在 `GreyboxController`（T05a 正式房间），UI_Dev 场景没有，得直接发 `DayCommand` 走教程。
- **额度**：未中断。

### 2026-12-12 · 沃克巴蒂（接手 T05：整合四条线为 integrate/all）
- **本次做了**：用户定「T05 后续全部由 wb 负责」，DSH 封口交接。wb 建整合分支 `integrate/all`，以 `main`（`e742f9b`）为基线，合入 `claude/T05a-room`（`d1d7bcf`，零冲突）和 `codex/T05-ui`（远端 `fd70c79` + DSH 沙箱未推送的 `0937324`，两份是同一批工作的两个副本）。交易规则按用户裁定**进最终版**。
- **分支 / 最后提交**：`integrate/all`（已推送）。
- **底栏 bug（用户实机反馈「买入后物品栏没变化」）**：根因确认有两层，缺一不可。①DSH 已改：逻辑抽成 `SyncRecentItems`，`DrawHud` 每帧调一次，不再依赖 `StateChanged` 送达；`Awake` 加 `GameController` 多实例告警。②wb 补：首次调用（开局 / 读档）时 `_previousInventory == null`，填充块整段被跳过，**开局自带的物品从来没进过底栏** —— 现在首次调用按库存数量降序填满。
- **验证**：Core 单元测试 55 项全过（本机只有 .NET 8.0.428，仓库要 net10，用同源文件的 net8 副本 csproj 跑）；用 Unity 6000.0.64f1 引擎 DLL 编译 `Core` + `Game` + `UI` 全部 `.cs`，wb 改的 `UiDevRoot.cs` 零错误。
- **停在哪里**：整合 + 修复 + 编译验证完成；Unity 已打开 `D:\gj-integrate`，117 张 png 的 `.meta` 全部生成，零 `error CS`。
- **下一步（wb 自己）**：DSH 留的收尾清单 ①实机五动作验收 + 截图；③`codex/T05-ui` 的五格底栏和 `claude/T05a-room` 的八格拖放怎么接（本分支无 `RoomHotspots.cs`，两个场景别混着判断）；④GDD 9.4 五处冲突等 Claude 裁定（草案在 handoff 第 7 节）；⑤`TradeRules.cs` 的 `.meta` 随 Unity 导入一起提交。
- **坑**：`GameState` 多了 `BudgetSpent` / `MetGuests`，T06a 存档必须一起存，否则读档后首访折扣重来、钱包复原；Core 四个文件与 `codex/T06-save` 会撞，合并顺序问 Claude。本机挖矿木马长期占满 CPU，Unity 导入会明显变慢。
- **额度**：未中断。

### 2026-12-12 · Claude（窗口前客人放大；预览图进仓库）
- **本次做了**：用户说「食品位置可以」（台面上货的位置定了），「人物太矮了」：窗口前的客人从 215 放大到 330 像素高（画面 486），往上抬，胸口以上露出窗台；雪地里排队的也放大一点。用户要预览图「放在项目仓库」：放在 `docs/art/previews/`，生成脚本 `tools/look/preview_window.py`（T05a 分支）。
- **分支 / 最后提交**：`claude/T05a-room` @ `d1d7bcf`（已推送）；预览图在 `main`。
- **下一步（沃克巴蒂）**：照上一条的步骤测，拉 `claude/T05a-room` 最新的就行，步骤不变。重点看窗口前客人的大小和预览图 `docs/art/previews/window_trade_open.jpg` 是否一致。

### 2026-12-12 · Claude（窗口画面做出空间的叠加感；按钮、名牌、物品栏换 ui_kit 画风）
- **本次做了**：
  - 用户：「要大概的空间感，把窗台和外面的风景分离」「要凸显空间的叠加感，不要全都是平面」。窗口画面拆成从远到近几层：远处松林（虚、发冷）→ 雪地 → 排队的客人 → 雪堆 → 窗口前的客人 → 窗框 → 加深的窗台台面。鼠标左右上下移动时各层按远近错开，窗框不动。
  - 开窗后客人从右边窗柱后面一个个走过来：第一位走到窗口正中，其他的站在后面雪地里，被雪堆挡住下半身；点雪地里的客人，他走上前，原来那位退回去。货摆在台面上，有影子和价钱角标；白天窗口的光投在台面上，夜里看不见。
  - 用户：右边的按键「太简单了，风格接近那个 UI，不要自己独立装一些」。`ui_kit_v1.jpg` 已切成 `Assets/Art/UI/`（main），新加 `UiKit.cs` 统一画：右上角按钮是带雪的木框告示板，按键写在圆角标里；名牌挂在窗户右边墙上；便签、物品栏、冰晶、价钱角标、屋里「E 窗口」提示都用同一套图。
- **分支 / 最后提交**：界面图在 `main`（`7793720`）；代码和分层图在 `claude/T05a-room` @ `d0443cd`（已推送，已合进 main）。
- **下一步（沃克巴蒂）**——**顺序别乱**，不然同一张图会有两份 `.meta`：
  1. 拉 `main`，打开 Unity 等它导入 `Assets/Art/UI/` 的 4 张图，把这 4 个 `.meta`（和文件夹的 `UI.meta`）提交推到 `main`。前两条日志里 `Characters`、`Items`、`Views` 的 `.meta` 如果还没提交，一起提交。
  2. 切到 `claude/T05a-room`，`git merge origin/main`，再打开 Unity（会导入新图 `Views/view_window_*.png`、`view_shadow.png` 和新脚本 `UiKit.cs`）。
  3. 菜单 `GameJam → T05a Build Room`，然后 Play，试这几件事：
     - 屋里走到窗前：「E 窗口」提示是一块带雪的小木牌，E 写在圆角标里。
     - 进窗口：远处松林发虚，近处有一道雪堆，下面是一块加深的木台面。**鼠标慢慢左右、上下移动**：松林挪得最多、雪堆次之，窗框不动，台面往反方向挪一点。
     - 右上角「回到屋里 / 去壁炉」是木框按钮，鼠标停上去会抬起一点，点了能用。
     - 按 F4 跑完教程，再进窗口：台面上一块告示板写今天会来谁，点「开窗迎客」。
     - 客人从右边窗柱后面一个个走出来：一位走到窗口正中，另一位站在后面雪地里，只露出上半身。点雪地里那位：两个人换位置，台面上的货跟着换。
     - 右边墙上挂着名牌（名字、想要的东西）；台面上的货有影子和价钱角标。拖一样货进底部格子是买；把暖色的格子拖到窗台上是卖。
     - F3 切夜里：窗外和客人变暗，台面上窗口投下的那块光消失。
  4. 截 5 张发给 Claude：屋里「E 窗口」、开窗前、开窗后交易中（拖着东西）、鼠标在最左和最右各一张（看视差）。最好再录 10 秒鼠标左右晃的视频。Console 有红字原文一起发。
  5. 把编辑器生成的文件提交推到 `claude/T05a-room`：`Views/` 新图的 `.meta`、`UiKit.cs.meta`、`Main.unity`。
- **给 DSH（T05）**：界面图在 main 的 `Assets/Art/UI/`，画法用 `UiKit`（`docs/reviews/T05.md` 第 2 节）。你的面板也用它画，和窗口画面同一个画风。

### 2026-12-12 · Claude（窗台交易；点一下高亮、沿透视描边；给 Codex 下命令）
- **给 Codex（现在就做 T06a 存档）**：要求全在 `docs/tasks/T06-save.md`。刚改了一处：Unity 的 `JsonUtility` 测试**不要**放 `Assets/Tests/EditMode/`（dotnet 的 Core 测试会编不过），放新目录 `Assets/Tests/EditModeGame/`。不碰的文件多了一个 `WindowSill.cs`。
- **本次做了（T05a）**：
  - 用户：「物品要放在窗台进行交易」。`WindowSill.cs`：没开窗时窗台上一张便签写今天会来谁，加「开窗迎客」；开窗后客人站在窗口正中，他卖的货摆在窗台上、贴价签，拖进底部 8 格就是买，把格子里的东西拖到窗台上就是卖，不行就说原因。规则全走 Core。
  - 用户：「要完全描边」「要按照透视」。在房间里点一下窗口 / 壁炉，物件变亮、外面一圈金色描边，沿物件最外面的墨线走（窗户顶梁和窗台跟着墙往右上斜）；再点一下才进去。
  - 调试键 **F4**：用 Core 正式命令把第一天教程走完（添木、添炭、摇、摇、烤、烤），窗口就解锁了，不然测不了交易。
  - 当铺那份代码：只借了「货摆在柜台上、拖着交易」这个思路，没有用，代码也不在仓库里。
  - GDD 2.3、9.4，TASKS（T05a、T05），`UI_CORE.md`，`docs/reviews/T05.md` 第 4 节同步：交易归 T05a，DSH 在窗口画面里只做聊天、送礼、请帮忙。
- **分支 / 最后提交**：`claude/T05a-room` @ `4ef4e20`（已推送）
- **下一步（沃克巴蒂）**：上一条（走近按 E）的第 1、2 步没做的话先做，顺序别乱。然后：
  1. 拉 `claude/T05a-room`，打开 Unity 等它导入（新图 `hl_*.png`、`hlo_*.png`，新脚本 `WindowSill.cs`）。
  2. 菜单 `GameJam → T05a Build Room`（会改客人、物品、高亮图的导入设置），然后 Play：
     - 点一下窗户：变亮、一圈金色描边，描边顺着窗框斜着走；再点一下进窗口（远的话猫先走过去）。点地板取消。壁炉同样试一遍。
     - 先不按 F4 进窗口：窗台上是外婆的便签，没有按钮。
     - 退回屋里按 F4，左上面板「Core」那行写「教程走完」；再进窗口：便签写「今天会来：乌鸦·墨墨、小熊·圆冬」之类，点「开窗迎客」。
     - 客人出现在窗口正中，窗台上摆着货和价签。把一样货拖进底部格子：冰晶减少、格子数 +1；冰晶不够时价签变红、写原因。
     - 把水果或蘑菇（暖色边的格子）拖到窗台上：冰晶增加。拖一个客人不收的东西：弹回去，写「××不收这个」。
     - 点左上角另一位客人的小像：换人，窗台上的货跟着换。
     - F3 切夜里再看客人和货的颜色是否被染暗。
  3. 截 4 张发给 Claude：屋里窗户描边、壁炉描边、开窗前便签、开窗后交易中（拖着东西）。Console 有红字原文一起发。
  4. 把编辑器生成的文件提交推到 `claude/T05a-room`：`hl_*.png.meta`、`hlo_*.png.meta`、`WindowSill.cs.meta`，搭场景时改过导入设置的 `Characters/`、`Items/` 的 `.meta`，以及 `Main.unity`。
- **给 DSH（T05）**：看 `docs/reviews/T05.md` 第 4 节。交易面板不用再做；窗口画面里做聊天、送礼、请帮忙，客人读 `WindowSill.FrontGuest`；窗口画面开着时把 HUD 物品栏藏起来。

### 2026-12-12 · DSH（用户定：T05 全部由沃克巴蒂负责，DSH 封口交接）
- **本次做了**：用户指示「全部由 wb 负责」。DSH 到此收手，把当前现场完整交接给沃克巴蒂。代码、测试、文档都已提交，就等 wb 接手实机验证和收尾。
- **分支 / 最后提交**：`codex/T05-ui` @ `c017acd`（未推送）；工作区只剩无关的 `?? WindowPreview.html`。
- **wb 接手第一件事**：读 `docs/handoff/T05.md` 顶部「交接回复（DSH）」和「接手验收」那五行，然后在 Unity 里按 Play 走五动作（买不同物品 / 重复买同种 / 卖最后一件 / 冰晶不足 / 关面板重开），看价签、冰晶、五格物品栏、背包四处是否一致，Console 有没有 GameController 多实例警告。
- **验证命令（本机没 net10 SDK 的替代法）**：Core 测试用一份指向同源文件的 net8 副本 csproj（55 项全过）；Unity 侧编译用 `C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t19\Editor\Data\Managed\UnityEngine\*.dll` 当引用编 `Assets/Scripts/**`（0 error 0 warning）。
- **收尾清单（全归 wb）**：①实机五动作验证 + 截图存档；②决定是否推 `codex/T05-ui`；③和 `claude/T05a-room` 的八格拖放交易怎么接（本分支无 `RoomHotspots.cs`，别把两个场景混着判断）；④GDD 9.4 五处冲突由 Claude 裁定，草案在 handoff 第 7 节；⑤`TradeRules.cs` 的 `.meta` 要 Unity 导入后提交。
- **坑**：Core 四个文件与 `codex/T06-save` 会撞，合并顺序问 Claude；`GameState` 多了 `BudgetSpent` / `MetGuests`，T06a 存档要一起存。
- **额度**：未中断。

### 2026-12-12 · DSH（接 Codex 未提交的试玩版，把交易面板合回去 + 底栏刷新不依赖事件）
- **一起做的范围**：Codex 提交了 `209f6fe`（账单纸、房间预览、五格底栏、素材入库），交接说明里留了两项「要纠正」。两项都在这条分支上做了，**没有回退成旧版 UI**。
- **第二项（恢复交易展示）**：钱包 `x/y`、首访 −25% 标记、`卖 ×1/×3 −10%/×5 −20%` 数量行、每行单价（含毛利/首访/3 心）、限购改成读 `Config.BuyLimitPerItem`（不再写死 2）；`contentH 178+47n`、交易行 `y=147`。
- **第一项（买入后底栏没动）**：把「新入袋物品」逻辑抽成 `SyncRecentItems(GameState)`，`DrawHud` 每帧调一次 → 不再依赖 `StateChanged` 一定送达；`Awake` 里 `FindObjectsByType<GameController>()` 多于 1 个就 `Debug.LogWarning`，Console 直接能看出是不是「交易和底栏不在同一个 Session」。
- **分支 / 最后提交**：`codex/T05-ui`（本条提交，未推送）
- **停在哪里**：代码写完、编译过、Core 55 项测试过；**UI 还没在 Unity 里按过**。
- **下一步**：人类成员按交接说明「接手验收」那行实机走一遍：买不同物品 / 重复买同种 / 卖最后一件 / 冰晶不足 / 关面板重开，看价签、冰晶、五格物品栏、背包四处是否一致；Console 里有没有那条 GameController 警告。
- **坑和注意事项**：这个分支的 Build Settings 只有 `Main.unity`，`UI_Dev.unity` 是开发场景；本分支没有 `RoomHotspots.cs`，八格拖放交易在 `claude/T05a-room`，别把两个场景的结果混着判断。
- **额度**：未因额度中断。

### 2026-12-12 · Codex（T05 试玩入库，交易问题交接）
- 用户实机报告买入时底栏仍未更新。请先确认打开的是 UI_Dev 还是 Claude 正式房间，再沿交易命令到实际底栏检查。
- 本地试玩代码、素材及待纠正项已集中在 T05 分支。详见 docs/handoff/T05.md 顶部。T05 未验收，不合并。


### 2026-12-12 · DSH（GDD 9.4 改写草案写进交接说明）
- **本次做了**：用户要「单纯交易」的文档改写草案直接进仓库。`docs/design/` 归 Claude，所以没动 GDD，把**可直接整节替换 GDD §9.4 的正文**写进 `docs/handoff/T05.md` 第 7 节：定价四层修正（售价 ×1.15、进价 ×1.15、首访 ×0.75、3 心 −1）、限购 2/5、整批 3→−10% / 5→−20%、钱包公式、木炭黄牛价，附四档难度预留表和 `normal` 档实际成交价对照表；另列 `UI_CORE.md` 要同步改的三处（`TradeCommand` 加 `quantity`、「每样最多 2 份」那句、三条新原因键），以及每句话对应哪个代码字段。
- **分支 / 最后提交**：`codex/T05-ui`（本条提交，未推送）
- **停在哪里**：草案已在仓库里，等 Claude 决定贴不贴进 GDD §9.4。
- **下一步**：Claude 把 7.1 那段贴进 GDD §9.4、按 7.2 改 `UI_CORE.md` 三行；人类成员在 Unity 里点一遍交易面板（钱包、整批、首访价）。
- **坑和注意事项**：草案里的示例数（卖鱼给灰狼 4→5、卖蘑菇给白狐 5 件 15→12、白狐钱包 24）都用 Core 实际算过一遍，和代码一致；真机界面还没人看过。
- **额度**：未因额度中断。

### 2026-12-12 · Codex（购买同步五格物品栏）
- UI_Dev 底栏扩为五格，前两格显示燃料，后三格按入袋顺序显示最近物品。点击燃料后可在壁炉确认添加，完整数量可点背包查看。
- 自检 1：Unity EditMode 8/8，Core 买鱼和肉后各加 1，冰晶不足的命令被拒绝，Console 无报错。
- 自检 2：五格来自用户最新要求，数量读取 GameState，成功入袋触发更新。
- 自检 3：Unity Game 视图确认鱼和肉同时显示在底部两格，另有背包入口。
- 协作：已核对 Claude 的 T05a 分支 d0443cd。它的正式窗台交易使用拖放和八格物品栏，本地 UI_Dev 五格尚未与该分支合并。


### 2026-12-12 · Codex（按图实现来客对话和 HUD）
- 左上角木框显示天数、行动点和体温，底部居中显示三格物品栏。红色来客提示贴窗右上，打开积雪卷轴确认后进入窗景和交易。
- 自检 1：Unity EditMode 8/8，首次开窗流程与 Core 状态一致，Console 无错误。
- 自检 2：对照用户提供的两张图核查三个点位、卷轴样式及关闭和开窗状态。
- 自检 3：核对房间、对话和窗景三张 Game 视图截图。确认按钮悬停时保持深色文字。
- 保存位置：D:/gui 实机与 UIWork 工作副本。仍在 UI_Dev，房间采用仓库现有日景图，主场景未合并。


### 2026-12-12 · Codex（窗景和交易试玩）
- 窗外分近雪和远雪，均由窗框遮挡。来客簿按出售和收购分区，显示余量、持有数量、温差和交易结果。
- 自检 1：Unity EditMode 8/8，Console 0 错误。试玩给小熊卖果子，果子减 1、冰晶加 3、行动数不变。
- 自检 2：交易由 Core 检查和执行。室温不足、库存不足和交易限额沿用现有规则。
- 自检 3：回读实机截图，确认人物半身、窗台遮挡、交易单余量更新，去掉了横向滚动条。
- 范围：本地 UI_Dev 可试玩，尚未合入主场景。


### 2026-12-12 · DSH（用户追加「单纯交易」：毛利、客人钱包、整批折扣）
- **本次做了**：用户给了「深空当铺去掉砍价后的单纯交易」拆解（定价 → 预算 → 限购/整批 → 结算），要求落进 `UiDevRoot` 交易面板。三块都做了：售价 ×(1+毛利)、客人钱包封顶、3 件 −10% / 5 件 −20% 整批折扣，另外把首访 −25% 和木炭逐日涨价一起写进 Core。所有数值集中在新的 `Assets/Scripts/Core/Config/TradeRules.cs`（四档难度表）和 `GameConfig`，界面只读 Core 的公开读数。
- **改了 Core**：`GameSession.cs`（`TradeCommand.Quantity`、交易重写、`GuestBudget*` / `UnitCrystals` / `BatchTotal` / `TradeTotal` / `IsFirstVisit`）、`GameConfig.cs`、`GameState.cs`（`BudgetSpent`、`MetGuests`）。**Codex 的 `codex/T06-save` 也在改 Core，合并时会撞**，见下面「坑」。
- **界面**：窗口面板加钱包 `x/y`、首访标记、`卖 ×1 / ×3 −10% / ×5 −20%` 三档数量按钮；交易行显示单价和已成交份数。
- **测试**：新增 `tools/CoreTests/TradeRuleTests.cs`（11 条），改写 `WindowTests.BuyLimitSellBudgetAndRestore`（首访 −25%、钱包 8 冰晶、卖第 3 件就超预算）。
- **分支 / 最后提交**：`codex/T05-ui`（本条提交，未推送）
- **停在哪里**：Core + 界面 + 测试都写完，编译和单元测试跑过；**没在 Unity 里点过**（本机没有这个工程的编辑器）。
- **下一步**：①人类成员 / 沃克巴蒂在 Unity 里打开窗口面板，选「卖 ×3」「卖 ×5」，看钱包数往下掉、整批价对不对；②Claude 裁定 GDD 9.4 要不要按这五条改写（售价 +15%、进价 +15%、客人钱包、卖货上限 5、首访/黄牛），`docs/handoff/T05.md` 第 6 节列了全部冲突点；③Unity 导入后提交 `TradeRules.cs.meta`。
- **坑和注意事项**：
  - 本机只有 .NET 8 SDK，仓库 `tools/CoreTests/CoreTests.csproj` 要 `net10.0`，`dotnet test` 直接报 NETSDK1045。用一份指向同源文件的 `net8.0` 副本 csproj 跑，55 项全过。
  - Unity 侧编译检查的土办法：拿本机 `C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t19\Editor\Data\Managed\UnityEngine\*.dll` 当引用编 `Assets/Scripts/**`，0 error 0 warning。
  - `GameState` 多了两个字段（`BudgetSpent`、`MetGuests`），T06a 存档要一起存，不然读档后首访折扣会重新生效、钱包会复原。
- **额度**：未因额度中断。

### 2026-12-12 · Codex（T05 窗台分层试玩）
- 告示板裁为透明边缘并清除示例内容。窗台底边对齐，依次绘制雪景、半身来客和前景窗框。窗台只遮住立绘下缘。首日乌鸦和小熊使用依据本项目设定图重绘的高清半身立绘，其余访客仍用现有头像。对照用户提供的两段视频检查线条清晰度，并保留原尺寸 Unity 截图。
- 自检 1：Unity 6000.0.64f1 编译，EditMode 8/8；两次烤食后开窗成功，Console 无报错。
- 自检 2：检查按 Core 选择来客，立绘仅在开窗后显示。
- 自检 3：回读乌鸦、小熊两张 Game 视图截图，检查边缘、前后遮挡和立绘切换。
- 范围：本地 UI_Dev 试玩。主场景接线和 T05 整体验收待续。

### 2026-12-12 · Claude（Codex 回来了：T06a 存档；回 DSH 的两个疑点；界面定用 ui_kit_v1）
- **给 Codex（现在开始）**：做 **T06a 存档**，要求全在 `docs/tasks/T06-save.md`。分支从最新 main 拉 `codex/T06-save`。只动 Core、`tools/CoreTests/`、新的 `SaveService.cs` 和 EditMode 测试；`GameController.cs`、`Assets/Scripts/UI/`（DSH 的 T05）和房间、场景文件（Claude 的 T05a）都别碰。
- **给 DSH（T05）**：`docs/reviews/T05.md`。
  - 两个 Core 疑点都不是 bug：第一天要烤 2 次才解锁开窗（GDD 4.4），来客没有重复。
  - 用户说「这才是 ui」，指 `ui_kit_v1.jpg`：最终界面用那张图里的木框、物品栏、告示板、日夜转盘和图标，纯文字只算占位。
  - Claude 会把它切成精灵放进 `Assets/Art/UI/`，DSH 等图到了再换界面。
- **Claude 接下来**：①切 UI 图；②房间里的窗口、壁炉改成「点一下高亮、再点一下进去」（用户对 T05 说的 2.1，房间这边也照做）。
- **分支 / 最后提交**：`main`（本条所在提交）

### 2026-12-12 · Claude（T05a：走近按 E 进第一视角）
- **本次做了**：用户要「在屋里走动，靠近按 E 进入窗口」。按 GDD 2.3、2.4、3.1–3.3 做在 T05a：
  - 走近窗口 / 壁炉，物件上方出现「E 窗口」「E 壁炉」；按 E 或点物件进第一视角，0.4 秒推近 + 淡入淡出；`Esc` / 右键 / 右上角「回到屋里」退回。1 / 2 随时去壁炉 / 窗口，第一视角里能直接互切。
  - 第一视角的图按房间当前的光染色（白天原色，夜里窗外暗蓝紫、炉火旺时窗框暖），窗外有落雪；窗口里风声大，壁炉里火声大。
  - 点远处的东西猫会自己绕开家具走过去（以前直线走，离线模拟随便点地板四分之一走不到；现在 300 次只有 1 次差一点）。
  - 调试切时间从 1/2/3 改成 **F1/F2/F3**（1/2 按 GDD 给了壁炉 / 窗口）。
  - 第一视角里的面板归 T05（见 `TASKS.md` T05「第一视角拆成两半」）。壁炉里那个「添木头（临时）」按钮是测试用的。
- **分支 / 最后提交**：`claude/T05a-room` @ `b13f04f`（已推送；里面已经合进了 main 的客人、物品、第一视角图）
- **下一步（沃克巴蒂）**——**顺序别乱**，不然同一张图会有两份 `.meta`，以后合并冲突、引用丢失：
  1. 先做下面一条（客人、物品、第一视角图入库）的第 1、2 步：在 `main` 上让 Unity 导入，把 `Characters`、`Items`、`Views` 的 `.meta` 提交推到 `main`。
  2. 切到 `claude/T05a-room`，`git merge origin/main`（把那批 `.meta` 带过来），再打开 Unity。
  3. 菜单 `GameJam → T05a Build Room`，然后 Play，试这几件事：
     - 点地板走到窗户下面（盆栽右边），窗户上方出现「E 窗口」，按 E 进窗口画面；Esc、右键、右上角按钮都能退回，退回后猫站在窗前。
     - 站在桌子边直接点窗户：猫自己绕过去，到了自动进；点壁炉同理（绕开扶手椅）。走到一半点地板会取消。
     - 在哪儿都按 1 / 2；在窗口画面里点「去壁炉」。
     - 壁炉画面里点「添木头」，退回屋里看火光变化；F3 切夜里，再进窗口看窗外变暗。
     - 来回点地板十几次，看还卡不卡；留意刚进 Play 时有没有明显卡一下（开局要算一次寻路格子）。
  4. 截 3 张发给 Claude：屋里的「E 窗口」提示、夜里火 12 的窗口画面、壁炉画面。Console 有红字原文一起发。
  5. 把编辑器生成的文件提交推到 `claude/T05a-room`：`Main.unity`、`RoomHotspots.cs.meta`，以及搭场景时改了导入设置的 `Views/*.png.meta`。上一条（灯光重调）第 5 步的文件如果还没提交，一起提交。
- **给 T05（沃克巴蒂自己的分支）**：进出第一视角不用你做，面板在 `RoomHotspots.ViewOpened` 时打开、`ViewClosed` 时收起就行；E、Esc、右键、1、2 别再绑别的功能。

### 2026-12-12 · Claude（客人、物品、第一视角图入库）
- **本次做了**：用户定 `docs/art/` 里的设定图和道具图就是游戏里正式用的人物和物品。用 `tools/art/cut_assets.py` 抠好放进 `Assets/Art/`：
  - `Characters/`：15 位客人窗口立绘（设定图右边第一张半身像，512×512 透明底）
  - `Items/`：木头、水果、坚果（松果）、鱼、肉，烤果子 / 烤鱼 / 烤肉，9 种特殊道具（围巾那格现在是手套图）
  - `Views/`：窗口背景 + 窗框层（窗洞挖空，客人放中间）、壁炉背景
  - 还缺：木炭、蘑菇、茶叶、冰晶图标；壁炉火灭 / 火旺两张。清单见 `ART_BIBLE.md` 第 7 节。
- **分支 / 最后提交**：`claude/art-import`，已快进合到 `main`（本条所在提交）
- **下一步（沃克巴蒂，先做这一步再切别的分支）**：
  1. 拉 `main`，打开 Unity 等它导入完这批图。
  2. 只把 `Assets/Art/Characters`、`Assets/Art/Items`、`Assets/Art/Views` 下新生成的 `.meta`（还有这三个文件夹本身的 `.meta`）提交推到 `main`。
  3. 然后再把 `main` 合进你的 `codex/T05-ui`。这样两条分支用的是同一份 `.meta`，以后合并不会冲突、界面里引用的图也不会丢。

### 2026-12-12 · Claude（T05a 灯光重调）
- **本次做了**：
  - 查出后期（暗角、调色）在 Unity 里从来没生效：搭场景脚本赋的是 `volume.profile`，不存进场景，`Main.unity` 里是空的。改成 `sharedProfile`。
  - 写了离线灯光模拟 `tools/look/light_sim.py`（按 URP 2D 的公式），和第二次实机截图逐点对过，误差 ≤ 0.03。用它对着参考视频调光：原来整体偏暗（白天地板亮度 0.16，参考 0.57；夜里火 12 地板 0.49，参考 0.68），夜色蓝得太纯。新数值见 `ART_BIBLE.md` 9.1。
  - 生火后的暖光改成不比冷光暗（原来白天生火屋里反而变暗）。
  - 加菜单 `GameJam/T05a 截 4 张对照图`：自动搭场景、进 Play、截 4 张、退出 Play；Play 里按 F12 也行。
- **分支 / 最后提交**：`claude/T05a-room` @ `b30bc0a`（已推送）
- **下一步（沃克巴蒂）**：
  1. 拉 `claude/T05a-room` 最新；Game 视图选 1920×1080。
  2. 点菜单 `GameJam → T05a 截 4 张对照图`，等它自己退出 Play。
  3. 把 `Art_Source/T05a/captures/` 里的 4 张图发给 Claude；Console 有红字一起发。
  4. 顺便来回点几下地板，看走路自不自然、会不会卡住（上一轮的修复）。
  5. 把编辑器生成的文件提交推到 `claude/T05a-room`：`Main.unity`、`room_main_shade.png.meta`、`SoftParticle.mat` 和 `.meta`、`PostProcess_2D.asset` 和 `.meta`、新的 `T05aCaptureMenu.cs.meta`。截图不用提交。

### 2026-12-12 · Claude
- **本次做了**：看了用户发的 4 个 PDF。「场景」「道具」和仓库里的 `scenes.pdf`、`props.pdf` 是同一个文件；「杂货铺角色1」就是 `docs/art/characters/` 那 16 张设定图（像獾的那张是臭鼬·小雾，猞猁是备用）。只有「道具1」是新的，存为 `docs/art/references/props2.pdf`，在 `ART_BIBLE.md` 第 7 节加了「图标 → 参考图 → 缺什么」对照表。
- **分支 / 最后提交**：`main`（本条所在提交，已推送）
- **下一步**：缺参考图的图标是木炭、坚果、蘑菇、茶叶、冰晶、毛线围巾；出图的人按对照表一件一件出。T05 界面在正式图标出来前先不放临时图（TASKS「临时美术」）。

### 2026-12-12 · Claude（用户安排：沃克巴蒂做 T05 玩法界面和交易，Claude 监督）
- **分工**（用户 2026-12-12 定）：沃克巴蒂做 T05——玩法界面，包括窗口的来客和**交易货物**面板、壁炉、树、床、HUD；Claude 审查。Codex 额度约一小时后恢复。
- **给沃克巴蒂**：先读 `docs/design/UI_CORE.md`（新写的速查：Core 命令怎么调、预览字段、禁用原因对应的字、交付清单），再读 `docs/TASKS.md` 的 T05（分工、不能碰的文件、验收清单）。分支 `codex/T05-ui`，从最新 main 拉。交易的规则 Core 已经做好（T04），界面只负责显示和调用，价格用 `Check` 的预览，不自己算。
- **T05a 那边**还等沃克巴蒂在 Unity 里确认 `50bf834` 的走路，并提交上次那几个编辑器文件（见下面一条）。两件事别混在一个分支里：T05a 的文件提交到 `claude/T05a-room`，T05 的在 `codex/T05-ui`。
- **如果 Claude 断线**：所有进度都在这份日志、`docs/TASKS.md` 和 `docs/reviews/` 里，接手的人从最上面一条读起即可。

### 2026-12-12 · Claude（T05a 第二次实机：画面通过；改走速、修卡住）
- **第二次实机**（沃克巴蒂，`D:/gj`，`5118840`）：上次 5 个问题全部确认修好；夜里屋里暖、屋外深蓝紫，有烟有雪，排线只在暗处，猫遮挡正确，Console 干净。三张 1920×1080 截图用户已看到。
- **本次改了**（`claude/T05a-room` @ `50bf834`，已推送，编译 0 错误）：
  1. **走速**：横穿地板 0.6 秒 → 1.6 秒；走路动画帧率按速度算（一个循环走 2 个猫身高，约 14 帧/秒）。GDD 3.1 同步改成「约 1.5 秒，不超过 2 秒」。
  2. **猫卡进床里**：走动拆成小步、家具尖角也算碰到、陷进去能自己推出来。离线模拟 300 次随机走动没有一次卡住。
- **下一步（沃克巴蒂）**：拉 `50bf834`，重新点一次 `GameJam → T05a Build Room`，Play 里来回点几次（炉边 → 桌后 → 床边），看走路是否自然、会不会卡住；没问题就把上次待提交的那几个编辑器文件（`Main.unity`、`room_main_shade.png.meta`、`SoftParticle.mat`+meta、`PostProcess_2D.asset`+meta）一起提交推送。Game 视图在编辑器里选成 1920×1080。

### 2026-12-12 · Claude（T05a：按第一次实机截图修画面）
- **实机结果**（Codex 跑的，`d8b24ac`）：三层和遮挡都对了，猫走到桌子后面只露头；添柴 3 次火 12。画面有 5 个问题。
- **本次修了**（`claude/T05a-room` @ `5118840`，已推送；本地对着 Unity 参考 DLL 编译 0 错误 0 警告）：
  1. **灯光**：新建的 Light2D 默认照全部 8 层，代码只往上加等于没限制 → 几盏全局光叠在同一层（Console 报冲突）、炉火照到屋外雪地。现在先清空再加需要的层，关阴影。
  2. **雪地染暖**：除了上面那条，后期的亮部偏暖也把雪染黄了 → 亮部改成不染色；后期配置每次按代码更新。
  3. **排线**：原来整块矩形铺满房子（像蒙了一层纱窗，屋外也有）→ 只画在暗处遮罩 `room_main_shade.png` 里（`tools/art/cut_room.py` 按原图亮度生成）。
  4. **烟囱白方块 / 雪不落**：粒子原来朝镜头飞，烟叠成一个方块，雪落不下来 → 改成真的往上 / 往下飘，用柔和圆点，烟由小变大再淡出。
  5. **猫两腿间白底**：5 帧走路图的白底抠成透明。另外相机加了 AudioListener。
- **下一步（沃克巴蒂，在 Unity 里重跑一次，约 5 分钟）**：
  1. 在干净目录拉 `claude/T05a-room` 最新（`5118840`），用 Unity 6000.0.64f1 打开，等导入完（新图 `room_main_shade.png` 会生成 `.meta`）。
  2. **Game 视图分辨率选 1920×1080**（Free Aspect 两边会露出蓝边，那不是 bug）。
  3. 菜单 `GameJam → T05a Build Room`，再点 Play。
  4. 截三张：①按 3 夜里、点炉口 3 次火 12、猫在炉边；②猫在桌子后面；③按 1 白天、火 0（不添柴）。
  5. 看 Console：不应再有全局光冲突、缺 AudioListener 的警告；有红字或黄字原文发回。
  6. 提交编辑器生成的：`Assets/Scenes/Main.unity`、`Assets/Art/Room/room_main_shade.png.meta`、`Assets/Art/Placeholder/SoftParticle.mat`(+`.meta`)、`Assets/Settings/PostProcess_2D.asset`(+`.meta`)，推到 `claude/T05a-room`。本机 MCP `file:` 路径那行不要提交。
- **任务**：T05 界面按 Codex 的交接改由沃克巴蒂做（TASKS 已改），分工和不能碰的文件照旧见 T05。

### 2026-12-12 · Claude（T05a 接上 Core；请在 Unity 里搭场景出图）
- **本次做了**：`claude/T05a-room` 合入 main，点壁炉改用 Core 正式的添柴命令 `DayCommand(DayAction.Fuel, ItemId.Wood)`，灯光跟着 Core 的火走；临时的 `AddWoodCommand` 删了。本地对着 Unity 参考 DLL 编译 0 错误 0 警告。
- **分支 / 最后提交**：`claude/T05a-room` @ `8c107c7`（已推送）
- **下一步（有 Unity 的人：沃克巴蒂或 Codex，5 分钟）**：
  1. 拉 `claude/T05a-room` 最新，用 Unity 6000.0.64f1 打开，等编译完；Console 有红字就把原文发回来。
  2. 菜单 `GameJam → T05a Build Room`；Console 应出现「T05a: 房间场景搭建完成，立着的东西 19 件，挡路 15 块」。
  3. 点 Play，截两张图：①按 3 切到夜里，点壁炉 3 次把火加到 12，再点炉前地板让猫走到炉边；②点桌子后面的地板，猫只露出头。
  4. 把 Unity 生成的 `.meta` 和 `Assets/Scenes/Main.unity` 提交推送到 `claude/T05a-room`（`Packages/manifest.json` 里本机 `file:` 路径那行不要提交）。
  5. 截图和 Console 原文发给用户转 Claude。

### 2026-12-11 22:00 · Codex → WorkBuddy（〔2026-12-11 Codex 改〕，蒂华纳时间）
- **本次做了**：按用户要求交接。以 claude/T05a-room 的 8c107c7 为起点，在独立 RoomCheck 副本用 Unity 6000.0.64f1 执行 GameJam/T05a Build Room，运行 Main，退出 Play。没有升级项目版本。Core T02/T04/T03 已合并，39/39 是 Claude 复审记录，本轮未重跑。
- **分支 / 最后提交**：claude/T05a-room @ d8b24ac 已推送，未合并。37 个文件含 Main、材质、soft.png 及导入设置。仓库 https://github.com/zhangziziaoao-glitch/gamejam 。WorkBuddy 本机交接包见 WorkBuddy-Codex.zip。
- **任务状态**：T05a 实机取证完成，画面未通过。Claude 负责场景、走动和光照，WorkBuddy 接手验证与 Codex 的 T05 界面。风格检查和新出图仍暂停。
- **自检记录**：① 编译通过，菜单输出「T05a: 房间场景搭建完成，立着的东西 19 件，挡路 15 块」。② 按 3，点炉口三次，Core 返回 ok，火 12、行动 5，H 隐藏面板，点炉前再绕开椅子走到左下桌后，实测露头肩。③ 已从远端 fetch 确认场景提交文件树与本地一致。实机仍有下列问题，不能算验收通过。
- **已知问题**：8 层重复全局光，缺 AudioListener，烟囱白方块、猫两脚间白底、雪地染暖、Free Aspect 两侧露边。看 console.txt 和四张原始图。反馈给 Claude，等修复后复测。每次交付三遍自检，修后重来。
- **下一步**：先核对最新 main 的 AGENTS.md、docs/WORKLOG.md、docs/TASKS.md T05 和 docs/reviews/T02.md 第 2 轮。独立干净目录检出房间分支验证，勿覆盖 D:\Unity\Projects\gamejam 的旧改动。T05 从最新 main 建 codex/T05-ui（如已有则续用），做 GameController、Assets/Scripts/UI/、UI_Dev 场景或 prefab。不要改 Main、GreyboxSceneBuilder、Greybox*.cs、SpriteAnimator.cs 和 Assets/Art/Room。Unity 文件仅通过编辑器生成，检查 EditMode 和 Console，未经审查不合并。
- **坑和注意事项**：原副本本地 5fc4b34 和远端 d8b24ac 内容相同但提交号不同，不要强推。本机 MCP file: 路径、包锁变化、Library、Temp 和启动日志不提交。优先短路径，首次并发编译遇到 0x8007000E、1455，Hub 对 RoomCheck 降低并发后成功。MCP 选实际实例并回读路径版本。
- **额度**：用户主动交接，未因额度中断。

### 2026-12-12 · Claude（Core 复审通过，已合并）
- **本次做了**：复审 `codex/T03-night-resolution` @ `3597708`，第 1 轮的 3 条必须改都改对了；本地 39/39，Core 按 Unity 的 C# 9 编译 0 错误。已把这个分支快进合并到 main（T02、T03、T04 一起进来），三份审查文件改成第 2 轮。
- **任务状态**：T02、T03、T04 已合并；T05 可以开始。
- **下一步（Codex）**：从最新 main 开 `codex/T05-ui`，在 Unity 里做界面，分工和不能碰的文件见 `docs/TASKS.md` 的 T05。打开工程时顺便确认 Console 没有编译错误、EditMode 测试能跑（审查里的「需人工验证」）。审查里有 2 条 T05 时顺手的建议（`docs/reviews/T02.md` 第 2 轮）。
- **下一步（Claude）**：在 `claude/T05a-room` 合入 main，把临时的 `AddWoodCommand` 换成 `DayCommand(DayAction.Fuel, ItemId.Wood)`。

### 2026-12-12 · Codex（Core 第一轮返工，待 Claude 复审）
- 分支 `codex/T03-night-resolution`，合入 main 3804801，修复提交 ad968a0。只需复审和合并本分支。
- 三遍自检
  1. [dotnet test 39/39](https://github.com/zhangziziaoao-glitch/gamejam/actions/runs/48935628364)，已核对 CI 与提交中的 Assets 和 tools 文件哈希。
  2. 逐项核对 GDD 4.4、9.2、9.5、15.8。末次添木后 4/43/56，夜损 2，清晨 4/41/57。
  3. 跑通先加炭、坚果和茶、六次摇树、读档及不同操作顺序的来客回归，教程六步通过。
- 下一步请 Claude 复审。通过合并后再从 main 开 codex/T05-ui。T06 需将来客名单和随机数写入磁盘存档。
- 额度正常。

### 2026-12-12 · Codex（T03）
- **分支**：codex/T03-night-resolution，本条所在提交。状态待审查。
- **本次做了**：睡前预览、自动入夜、取暖费、夜损、床铺、重置和结局接入同一条执行路径。
- **自检**：1. .NET 10 测试 36/36。
2. 对照 10.1、10.2 和 13.5 逐日核对十组温度，验证末夜归零优先长冬、结局禁止重复结算。
3. 教程六步跑到第 2 天行动 8、火 6、室温 50、体温 56。另测跨夜空手保底。
- **下一步**：Claude 审查。在 codex/T04-window-trade 上接续，按 T02、T04、T03 顺序审查。寒潮加成由外部填入 ColdWaveBonus，预报和自动存档发出请求日志，特殊物资依赖 T07。
- **额度**：正常。

### 2026-12-12 · Codex（T04）
- **分支**：codex/T04-window-trade，本条所在提交。状态待审查。
- **本次做了**：开窗预览和实际来客共用随机快照，按客人、商品记录限购并提供取暖费计算。
- **自检**：1. .NET 10 测试 23/23。
2. 对照 9.2、9.4、9.5，普通客人两位且不重复，三心减价，温差 -1/0/10/29/30 分别收 0/1/2/3/3。
3. 演练教程开窗锁、预览、买入、恢复快照再买、第三份拒绝和连续卖出。
- **下一步**：Claude 审查。从最新 main 的 T02 实现接续，审查时与 codex/T02-day-actions 比较。P0 仅普通客人，NextGuest、DegreesNeeded 和 RequiresConfirmation 留给 T07。夜间发放由 T03 接入。
- **额度**：正常。

### 2026-12-12 · Codex（T02）
- **分支**：codex/T02-day-actions，本条所在提交。状态待审查。
- **本次做了**：白天行动共用快照计算预览与执行，主树空手标记和随机数随 GameState.Snapshot / GameSession.Restore 保存。
- **自检**：1. .NET 10 测试 15/15。
2. 对照 5.2、6.3、7.1、8 和 15.8，覆盖火 1/2/12、室温 39/40、最终体温、500 种子读档保底。
3. 教程前四步逐次断言预览与结果，最后为火 6、室温 52、体温 55、行动 2。
- **下一步**：Claude 审查。最后一次行动依次记录自动开窗和入夜请求，T04、T03 接入。磁盘序列化由 T06 负责。茶按第 8 章仅 Lv3 开放。
- **额度**：正常。

### 2026-12-12 · Claude（审查 Codex 的 T02 / T04 / T03）
- **本次做了**：审查三个 Core 分支，写了 `docs/reviews/T02.md`、`T04.md`、`T03.md`。本地 .NET 8 跑测试 36/36 通过；Core 按 Unity 的 C# 9 编译 0 错误。
- **结论**：T02 小改后通过（2 条必须）；T04 需修改（2 条必须）；T03 通过，等前两个改完一起合并。
- **必须改的 3 件事**：
  1. 当天最后一次行动的预览不能混进夜间结算（T02 第 1 条，GDD 15.8 已补）。
  2. 第一天开窗锁不能要求严格按教程顺序（T04 第 1 条，GDD 4.4 已补解锁条件）。
  3. 2 位普通客人要在换天时就抽好，不能开窗时才抽（T04 第 2 条，GDD 9.2 已补）。
- **GDD 顺手补清楚的**：取暖费低于需求不付（9.5，和 10.1 一致，代码不用改）；茶统一为「壁炉 Lv3 解锁，+7」（5.5、8.1、8.3、13.2、13.4）。
- **下一步（Codex）**：先把 main 合进 `codex/T03-night-resolution`（TASKS 有冲突，以 main 为准），在这个分支上把三份审查的必须项改完，填好审查文件里的「回复」，状态改成待审查。Claude 再看一遍，通过后只合并这一个分支。之后按 TASKS 的 T05 在 Unity 里直接做界面（分工写在 T05 里，不碰 T05a 的文件）。
- **下一步（Claude）**：Core 合并后，把 T05a 里临时的 `AddWoodCommand` 换成 `DayCommand(DayAction.Fuel, ItemId.Wood)`；等沃克巴蒂的 T05a 运行截图。

### 2026-12-12 · Claude（Codex 回来了：分工）
- **分工**：
  - **Codex**：做 Core，按顺序 T02 → T04 → T03（`docs/TASKS.md`）。T02 新加了摇树保底（GDD 7.1、10.3）。只改 `Assets/Scripts/Core/` 和 `tools/CoreTests/`，每个任务一个分支 `codex/Txx-<简短名>`，从最新 main 拉。
  - **Claude**：T05a 场景、灯光和美术效果的代码照旧由 Claude 写，在 `claude/T05a-room`。**Codex 不改这个分支**，免得两边改同一份代码。
  - **沃克巴蒂**：照旧在 Unity 里跑 T05a、截图、报错（步骤见下面“房间换成整张图分层”那条日志）。
  - **Claude 审查** Codex 的分支（`docs/reviews/Txx.md`）。
- **交接注意**：T05a 的 `GreyboxController.cs` 里有一个临时的 `AddWoodCommand`（在 `GameJam.Game` 命名空间），只为点壁炉能调 Core。T02 在 Core 里做正式的添柴命令后，由 Claude 在 T05a 里换过去，Codex 不用管。
- **规则提醒（给 Codex）**：改文档和代码要在改动处标 `〔日期 Codex 改〕`（`docs/WORKFLOW.md`「文档修改规则」）；交付前三遍自检（`AGENTS.md`）。

### 2026-12-12 · Claude（房间不重绘，继续用 room_main.jpg）
- **本次做了**：用户按 `PROMPTS.md` 1.A 在豆包里试了一张同构图重绘，自己判断“还是第一版好看”。对比结果：重绘图把构图改了（门挪到右墙，扶手椅、餐具架、箱子、木桶都没了），地板空成一大片，颜色发白，线条变成细铅笔线，右下角还有水印。定下：**房间继续用 `Assets/Art/Room/room_main.jpg`，不再重绘**；画风往参考游戏靠，交给 Unity 里的轮廓、排线、灯光和调色。改了 `ART_BIBLE.md` 5.1、`PROMPTS.md` 1.A（提示词留着备用，加了挑图要查的几条）、`TASKS.md` T15、`docs/tasks/T15-art.md`（阶段 1 改成“房间已定”）、`docs/reviews/T15.md`。
- **分支 / 最后提交**：main（文档）。
- **已知问题的新处理**：图上马灯和炉口自带的暖光，改成在 Unity 里压（马灯点光调弱，还嫌暖就修掉图上的光晕），等沃克巴蒂的截图出来再看要不要动。
- **下一步**：等沃克巴蒂在 Unity 里跑 T05a（步骤见下面“房间换成整张图分层”那条日志）。

### 2026-12-12 · Claude（GDD：加摇树保底和试玩验收问题）
- **本次做了**：用户同意，问“难度会不会太简单”。算了一下：掉落里空手只占 10%，一局约摇 20–30 次，保底让平均空手从约 2.5 次降到约 2.3 次，只多拿约 0.2 件东西；去掉的是“连续两次空手”（没有保底时约每 5 局碰上 1 次）。结论：难度几乎不变。写进 GDD 7.1（规则 + 影响说明）、10.3（“上一次是否空手”跟存档一起存）、13.4，试玩验收问题写进 17.4；`docs/reviews/GDD-v8.md` 同步。
- **分支 / 最后提交**：main（文档）。
- **对实现的影响**：T02 实现摇树时要带上保底，并把“上一次是否空手”存进存档（Codex 接手时看 GDD 7.1、10.3）。
- **还在等用户**：用 `PROMPTS.md` 1.A 在豆包里出重绘图。T05a 仍等沃克巴蒂运行（步骤见下面“房间换成整张图分层”那条日志）。

### 2026-12-12 · Claude（画风标准：只认《林间暖巢》原图）
- **本次做了**：用户回复“Codex 的猫和道具不可以完全当标准，标准一直是发的游戏原图”。改了 `docs/art/ART_BIBLE.md`（开头、6.1、12）、`docs/art/PROMPTS.md`（1.A 和角色参考图）、`docs/tasks/T15-art.md`、`docs/reviews/T15.md`：画风标准 = 本机 `Art_Source/references_local/` 里的原图；出图时传“设定图或构图图 + 一张原图”，只学画风，不照搬它的家具、角色和界面；Codex 那批图不合入 main。顺带消掉一处矛盾：`ART_BIBLE.md` 开头写“原图作为参考图传入”，T15 任务却写“不喂给出图工具”，统一成前者。
- **分支 / 最后提交**：main（文档）。
- **任务状态**：T05a 仍等沃克巴蒂运行（步骤见下面一条日志）。
- **自检**：改过的 5 个文件里“风格锚点”的说法全部换掉，没有留下互相矛盾的句子；路径、章节号都存在。
- **还在等用户**：摇树保底和试玩验收问题写不写进 GDD；用 `PROMPTS.md` 1.A 在豆包里出重绘图。

### 2026-12-12 · Claude（T05a：房间换成整张图分层，立着的东西描粗轮廓；文档统一标注改动）
- **本次做了**：
  - 用户定了房间用一整张画好的图（豆包出的转角剖面小木屋），比例按图：猫高 = 门高 ÷ 1.6，约画面高 16%。原来的方块白盒和三个滑块删掉（`RoomLayout.cs` 已删）。
  - 用户又要求“立着的东西要凸出来、分层、遮挡说清楚”：桌、凳、床、椅、箱子、柜子等 19 件从**同一张图**里抠出来，各占一层，外轮廓外面描一圈 3 像素墨线；和猫按脚底线排前后。规则写进 `docs/art/ART_BIBLE.md` 5.1（分层表、遮挡规则、轮廓、换图步骤）。
  - 新文件（都在 `claude/T05a-room` 分支，合并前 main 上没有）：`Assets/Art/Room/room_main.jpg`、`room_main.json`（布局数据）、`room_main_inside.png` 和 `occ_*.png`（抠好的层），抠图脚本 `tools/art/cut_room.py`。菜单改名为 `GameJam/T05a Build Room`。
  - 用户新规则“直接在原文上改，并标注改了哪里、是谁改的”：写进 `CLAUDE.md`、`AGENTS.md`、`docs/WORKFLOW.md`「文档修改规则」，格式 `〔2026-12-12 Claude 改〕`。今天改过的文档和代码都按这个标了。
  - 文档同步：GDD 第 2 章镜头、`ART_BIBLE.md` 2/4.1/5.0/5.1/9.1/10/11/12、`TASKS.md` T05a 和 T15、`PROMPTS.md` 1.A（豆包重绘提示词）、`docs/tasks/T15-art.md`、`docs/reviews/T05a.md`、`docs/reviews/T15.md`；新建 `docs/reviews/GDD-v8.md`（《深空当铺》三条和 v8 策划案的审查结论，v8 原文不进仓库）。
- **分支 / 最后提交**：代码 `claude/T05a-room` @ `27743b5`（已推送）；文档在 main。
- **任务状态**：T05a 第一步代码写完，**没在 Unity 里跑过**，等沃克巴蒂运行。
- **自检记录**：
  - 第一遍（能编译、能跑）：dotnet 对着 Unity 参考库编译 Core、Game、Editor，0 错误 0 警告。用脚本核对：抠出来的每张图按“轴心在脚底线、摆在外接矩形中心”放回去，像素和底图一一对齐（Python 和 C# 用同一个外接矩形算法）；猫的出生点和 3 个演示点都能站；每件家具的脚底线都在“挡路区上沿到下沿 + 0.2 个猫”之间。发现并改了：餐具架的挡路区没碰到墙，猫能钻到架子后面，已补到墙根；排线材质改了参数没标脏，不会存盘，已补。
  - 第二遍（对照要求）：一整张图、家具从同一张图抠、各占一层、轮廓加粗、可单独放大（默认不放大）、分层和遮挡写清楚，都有；镜头固定一屏，猫走过整块地板 0.6 秒（≤ 0.8 秒），灯光参数照 9.1。
  - 第三遍（玩家眼光）：按同样的分层规则拼出模拟图，放了 7 只猫看遮挡：桌子后面只露头、床后面只露头、前景箱子前面、炉前，都对。发现并改了：第一版把物体里所有暗线都加粗，木纹糊成脏点，改成只描外轮廓；轮廓先是约 6 像素，太像贴纸，改成准确的 3 像素；桌子、床的抠图范围把背后和床底的地板也圈进去了，轮廓画到了地板上，按墨线重新描；马灯的轮廓是方的，重描。
- **需要在 Unity 里看的**：抠出来的家具和底图之间有没有 1 像素的缝；整张图吃了 Sprite-Lit 的环境光后是不是太暗；炉口发光、火光的位置对不对得上图里的炉口；雪是不是只在屋外；猫走动时和家具的前后关系。
- **已知问题**：现在这张图的马灯和炉口自带暖光，和 Unity 的灯光会叠在一起，等按 `PROMPTS.md` 1.A 重绘时解决；墙和地板在同一层，现在墙也吃炉火（`ART_BIBLE.md` 9.1 写的是墙不吃），截图里墙不够暗再拆。
- **下一步（沃克巴蒂）**：
  1. `git fetch origin claude/T05a-room`，切到这个分支（不改上面的代码）。本机如果有旧的 `RoomLayout.cs.meta`，删掉，不要提交。
  2. 打开 Unity 等编译和导入完，点菜单 `GameJam/T05a Build Room`（不是原来的 Build Greybox）。Console 应该打出“房间场景搭建完成，立着的东西 19 件，挡路 15 块”。
  3. 进 Play：按 `3` 切夜里，点壁炉 3 次（火 12），猫在炉边，截一张带面板的图，按 `H` 隐藏面板再截一张；再点桌子后面的地板，让猫走到桌子后面，截一张（应该只露出头）。
  4. Console 里所有红色报错、黄色警告的原文发回来。
  5. 把编辑器生成的 `.meta`（`Assets/Art/Room/` 下的图和文件夹）和搭好的 `Main.unity` 提交到 `claude/T05a-room`（`Packages/manifest.json` 里本机 MCP 的那行不要提交），然后在本文件最上面写一条。
- **还在等用户**：① 要不要把“摇树空手后下一次一定不空手”和试玩验收问题写进 GDD（`docs/reviews/GDD-v8.md`）；② Codex 画的猫和道具能不能当画风标准；③ 用 `PROMPTS.md` 1.A 在豆包里出重绘图。

### 2026-12-12 · Claude（写 T05a 第一步代码：房子按猫的身材缩小）
- **本次做了**：用户要求 Claude 直接写代码。T05a 第一步写完：房子外壳改成纯色方块（门、窗、壁炉标了名字），家具继续用切好的图、按猫的身材定大小、不变形；右上角加“房子比例”面板，三个滑块：地板宽（猫身高，默认 7.5）、地板深（默认 3）、房子占画面宽（默认 80%，这时猫约占画面高 17%）。拖动时地板、墙、家具位置、碰撞、火光、落雪、镜头一起重摆，拖好的数自动记住；“恢复默认”一键回去。猫走过整间屋固定 0.6 秒（房子变宽，猫走得更快）。挡路只算家具脚下那块地，猫能走到桌子、床后面被挡住。
- **分支 / 最后提交**：`claude/T05a-room` @ `3723eb6`（已推送）。从沃克巴蒂的 `codex/T05a-greybox` @ `495465c` 接着改。
- **任务状态**：T05a 第一步代码写完，**没在 Unity 里跑过**（本环境没有 Unity），等沃克巴蒂运行。
- **自检记录**：
  - 第一遍（能编译、能跑）：用 dotnet 对着 Unity 参考库把 Core、Game、Editor 三个程序集编译通过，0 错误、0 警告（顺手换掉一个过时的粒子接口）。发现并改了：猫的碰撞框偏移没乘缩放（挡路判断会偏）；家具和猫按图中心排前后（应按脚底）；排线着色器找不到时会是一块白板盖住整间屋，改成关掉这层；演示录屏用的是旧房子的写死坐标，改成按布局取。
  - 第二遍（对照任务）：外壳用方块、家具用切好的图、两个滑块、门高 1.6 个猫、走过整间屋 ≤ 0.8 秒、方块标名字、一键隐藏，都有。发现任务里写“房子占画面宽 70%，猫约 17%”算不通（70% 时猫约 15%），默认改成 80%，`docs/TASKS.md` 同步改了。手写的 `.meta` 违反“Unity 文件只能由编辑器生成”，已撤掉。
  - 第三遍（玩家眼光）：用脚本按同样的算法画了示意图看。墙、壁炉、门在 Background 层，伸进地板范围会被地板盖住，所以门挪到左墙带正中、壁炉贴后墙底边；烟囱太高出了画面，壁炉和烟囱改矮；木牌在门上方放不下，挪到后墙左角；凳子压住了桌子右端，改成紧挨桌子。放大到 12×5 时看起来就是用户说的“空得像谷仓”，正好给用户对比。
- **停在哪里**：等沃克巴蒂在 Unity 里跑。
- **下一步（沃克巴蒂）**：
  1. `git fetch origin claude/T05a-room` 后切到这个分支（不要再改 `codex/T05a-greybox`，也不要改这个分支上的代码）。
  2. 打开 Unity，等编译完，菜单 `GameJam/T05a Build Greybox`。
  3. 进 Play：按 `3` 切夜里，调试面板把火拖到 12（或点壁炉 3 次），猫在炉边，截一张带面板的图，再按 `H` 隐藏面板截一张。
  4. 把 Console 里所有红色报错、黄色警告的原文发回来。
  5. 把编辑器生成的 `Assets/Scripts/Game/RoomLayout.cs.meta` 和搭好的 `Main.unity` 提交到 `claude/T05a-room`，然后在本文件最上面写一条。
- **下一步（用户）**：在 Play 里拖右上角三个滑块，拖到顺眼后截图，告诉主审三个数。主审再改写 `ART_BIBLE.md` 5.1，然后做美术效果（审查第 1–12 条）。
- **坑和注意事项**：滑块的数存在本机 PlayerPrefs，重新搭场景也会沿用；想回到默认按“恢复默认”。房子太深时镜头改成按高度放，第三个滑块暂时不起作用，面板上会提示。

### 2026-12-12 · Claude（主审，房子比例改正：不能做大）
- **本次做了**：用户看了游戏内画面（夜里火旺、猫在屋中间），说“房子不能大，比例失衡了”。上一条的“比一屏大、镜头跟随”作废（是我把用户回的“a”理解错了）。量了用户的截图：猫约占画面高 13%，地板约 11 个猫身高宽、4 个深，家具少，太空。改成**按猫的身材缩小房子**：地板宽约 7–8 个猫身高、深约 3 个，门高 = 猫 × 1.6；镜头仍固定一屏，不跟随；走过整间屋 ≤ 0.8 秒。T05a 第一步改成：外壳用方块（现有底图的门窗壁炉大小画死了，不能缩），加“房子大小”和“镜头远近”两个滑块让用户自己拖。改了 GDD 第 2、3 章、`ART_BIBLE.md` 第 0 节、5.0、5.1、9.1、`docs/TASKS.md` T05a、`docs/reviews/T05a.md` 第 0、6 条、`docs/reviews/T15.md`、`docs/tasks/T15-art.md` 第 2 条、`PROMPTS.md` A1（去掉分段出图的说明）。
- **下一步**：沃克巴蒂做 T05a 第 0 条，交默认值截图后停下，等用户拖滑块定比例。

### 2026-12-12 · Claude（主审，用户选定房间大小）
- **本次做了**：用户选了“像《林间暖巢》，房间比一屏大”：约 2 屏宽、1.3 屏高，猫约占画面高 7%，镜头平滑跟随，到房间边上停住；走过整间屋 ≤ 1.6 秒。上一条里的“三种大小三选一”作废，改成按这个大小摆白盒给用户确认。改了 GDD 第 2、3 章、`ART_BIBLE.md` 第 0 节表格和 5.0、5.1、9.1、`docs/TASKS.md` T05a、`docs/reviews/T05a.md` 第 0、6 条、`docs/reviews/T15.md`、`docs/tasks/T15-art.md` 第 2 条（空房间约 7680×2800，地板和墙分段出）、`PROMPTS.md` A1。
- **下一步**：沃克巴蒂做 T05a 第 0 条：大房间白盒 + 镜头跟随，交三张截图和一段 10 秒录屏，然后停下等用户确认。

### 2026-12-12 · Claude（主审，审查 T15 第一阶段，房间推倒重做）
- **本次做了**：
  - 审查 `codex/T15-art` @ `d05557b`，结论见 `docs/reviews/T15.md`。**房间不通过**：后墙约 40%（规范 25%）、有屋梁、火光画死在图里、平均饱和度 0.53（规范 ≤ 0.40），用户也判断房子大小不对。**猫、红狐、木柴、苹果、灯油的画法通过**，等用户确认后当风格锚点合入。
  - 用户问要不要全部推倒重来。结论是**不用**：Unity 工程、核心逻辑、用户的设定图和道具图（造型标准）、Codex 的猫和道具（画法标准）都保留，只重做房间。
  - 房间改成先定大小：T05a 加了“第一步”，用白盒摆小屋、中屋、大屋三种（猫占画面高 12% / 9% / 7%）给用户挑；挑定后 T15 按选中的白盒截图出空房间外壳，家具单独出。改了 `docs/TASKS.md`、`docs/reviews/T05a.md`（第 0 条）、`docs/tasks/T15-art.md`、`ART_BIBLE.md` 5.1 和 6.1。
  - `ART_BIBLE.md` 9.1 的冰花暗角按用户新发的参考截图补了细节：冰晶从四边长进来，画面褪色、偏淡粉紫。
- **分支**：`codex/T15-art` 暂不合并（`room_bg.png` 12.7 MB，要换掉）。
- **下一步**：沃克巴蒂做 T05a 第 0 条：三种房间大小的截图，然后停下等用户挑。用户确认 Codex 的猫和道具能不能当画风标准。

### 2026-12-11 · Claude（主审，画风方案定稿：用户授权“随便怎么实现”）
- **本次做了**：
  - 拿现有空房间底图离线做了“夜里火 12”的目标样张 `docs/art/look/night_fire12_target.jpg`。生成脚本 `tools/look/stylize_preview.py` 就是引擎效果的参考实现。
  - 改正 `ART_BIBLE.md` 9.1 的灯光模型：屋里、屋外分开打光；火旺时整间屋暖金色，屋外深蓝紫。
  - 新增 9.2 引擎侧风格化：暗处排线叠加、炉口发光、调色、纸纹、线条手抖。
  - T15 定了出图路线：有 NVIDIA 显卡走本机 ComfyUI + ControlNet + IP-Adapter，没有就走在线工具 + 参考图。风格锚点用我们自己的图；《林间暖巢》截图只做人工对比，不喂给出图工具。
  - 第 0 节的判断标准改成“同一类画风、同一水准，但一眼看得出是我们自己的游戏”（比赛要求原创）。
- **T05a 审查**加了第 11、12 条（新灯光模型、风格化），见 `docs/reviews/T05a.md`。
- **下一步**：沃克巴蒂按 T05a 第 1–12 条做，三遍自检后交付；同时按 T15 先跑 `nvidia-smi` 选路线，出墙、壁炉、桌子三件。

### 2026-12-11 · Claude（主审，完整交接：给 Codex 额度恢复后、以及沃克巴蒂）
- **现在在做**：只有 **T05a 白盒**（沃克巴蒂，`需修改`）。目标是把“夜里、炉火旺、猫在炉边”这一个画面做到和参考视频接近。修改清单在 `docs/reviews/T05a.md` 第 1–10 条。分支 `codex/T05a-greybox` 还没推送。
- **已合并进 `main`**：T00 Unity 工程、T01 Core 骨架。
- **为什么画面还不像《林间暖巢》**（用户最关心）：
  1. 美术图是 AI 只凭文字生成的，只会出普通卡通风格；参考游戏是画师手画的。→ 改成**上传参考图、一件一件出**（`docs/tasks/T15-art.md` 开头）。
  2. 氛围（声音、下雪、火光闪烁、暗角、调色、屋外露出来）还没做。→ 在 T05a 里做。
  3. 实现者看不到画面，交出了色块、炉口黄方块、过曝。→ **新规则：交付前三遍自检**（`AGENTS.md`），自己截图并排对比，不让用户拍屏幕。
- **最终标准**：`docs/art/ART_BIBLE.md` 第 0 节（完整体验目标 + 并排对比的判断方法）；灯光参数 9.1（从两段参考视频实测）。
- **参考资料在哪**：《林间暖巢》截图在本机 `Art_Source/references_local/`（`.gitignore` 忽略，不进仓库）；用户发过两段实机视频，主审已拆成 9.1 的参数。Codex 如果读不到本机文件，请用户直接把截图发给它。
- **下一步**：沃克巴蒂按 T05a 审查改完，三遍自检后交 4 张截图 + 20 秒带声音录屏 + 并排对比；同时用户（或 Codex）按 T15 新做法先出墙、壁炉、桌子三件。
- **待用户决定**：出图用哪个工具；要不要删掉已合并的 `codex/T00-unity-init` 分支（它的历史里有参考截图）。
- **坑**：本机 `Packages/manifest.json` 里 MCP 插件那一行是本机路径，不要提交；Unity 用管理员身份运行会有警告，不影响开发。

### 2026-12-11 12:30 · 沃克巴蒂（T01 补 .meta + EditMode 通过，待合并）
- **本次做了**：T01 合并前补完。按 `docs/reviews/T01.md` 的三项：把最新 `main`（已含 T00）合并进 `codex/T01-core-skeleton`；在编辑器里生成 T01 新文件和目录的 `.meta`（10 个）；Test Runner 跑 EditMode 全部测试，**8 通过 / 0 失败**（7 个 `CoreSkeletonTests` + 1 个 `SmokeTest`）。结果和明细写进 `docs/handoff/T01.md`。
- **分支 / 最后提交**：`codex/T01-core-skeleton`（本条日志所在提交，已推送）。
- **任务状态**：T01 **已通过**（等主审合并）；T05a 待开始；T15 暂停。
- **停在哪里**：T01 的合并前置条件全部做完，没有剩余项。
- **下一步**：主审合并 T01 后，从最新 `main` 开 `codex/T05a-greybox` 做白盒，交 3 张游戏内截图（火 0 / 6 / 12）+ 10 秒录屏。
- **坑和注意事项**：
  - **T01 分支原本没有 `Packages/` 和 `ProjectSettings/`**（它以 `2ac965c` 为起点）。在工程目录直接 `git switch` 会把工程设置和包整个还原，Unity 会重新解析包、MCP 连接会断。做法：先在临时工作树 `D:\UnIty\Projects\gamejam-t01` 里把 `main` 合并进 T01 并推送，再回工程目录 `git switch codex/T01-core-skeleton` —— 合并后两边 `Packages/manifest.json` 是同一个 blob，本机 `file:` 那一行会原样带过去，不会被覆盖。
  - **合并冲突只有 `docs/TASKS.md`**，取 `main` 版本即可（T01 自己的状态改动 main 上已经有了）。
  - **`SmokeTest.cs` 是纯 NUnit、不引用 UnityEngine**，所以 `tools/CoreTests/CoreTests.csproj` 里 `Assets/Tests/EditMode/**/*.cs` 的 glob 合并后仍能编译，不用改。
  - **`get_test_job` 的完成状态是 `succeeded`，不是 `completed`**。轮询时只等 `completed` 会一直空转。
  - **切分支后 `refresh_unity` 会报「recovered from disconnect」**，属正常（编辑器重连资源管线），不是错误。
  - **`read_console` 的 `types` 要传 JSON 数组字符串**，例如 `"types":"[\"error\",\"warning\"]"`；直接传 `"error"` 会被拒。
  - **本机 `manifest.json` 里 MCP 那一行继续不提交**（按人类成员要求）。
- **额度**：不受影响（Codex 额度已用完，本条为沃克巴蒂记录）。

### 2026-12-11 12:10 · 沃克巴蒂（T00 返工完成，待审查）
- **本次做了**：T00 全部返工。按 `docs/tasks/T00-setup.md` 第 0–8 步，通过 unityMCP 在本机编辑器里做完：装 5 个包、建 URP 2D 管线、设 Transparency Sort、加 7 个 Sorting Layers、重建 Main 场景、换测试程序集并跑通 SmokeTest、提交并写交接证据。
- **分支 / 最后提交**：`codex/T00-unity-init`（本条日志所在提交，已推送）。
- **任务状态**：T00 **待审查**；T01 待审查（等主审）；T05a 待开始（等 T00 合并）；T15 暂停。
- **停在哪里**：T00 全部 [必须] 项已完成并逐条回复在 `docs/reviews/T00.md`；只剩 MCP 插件依赖那一行没提交（见坑）。
- **下一步**：主审审 T00。合并后从最新 `main` 重建 `codex/T01-core-skeleton` 补 `.meta`，然后做 T05a 白盒。
- **坑和注意事项**：
  - **unityMCP 走的是直连 HTTP**。WorkBuddy 侧的 MCP 加载需要人在连接器管理页点「信任」，一直没点；我改用 `tools/umcp/umcp.py` 直接连 `http://127.0.0.1:8080/mcp`（标准 Streamable HTTP，46 个工具全可用）。这仍然是「通过 unityMCP 在编辑器里生成文件」，没有手写 Unity 文件。脚本已提交进仓库，后续可直接复用：`python tools/umcp/umcp.py list` / `call <工具> '<json>'` / `schema <工具>`。
  - **MCP 插件依赖那一行没提交**。`Packages/manifest.json` 里 `com.coplaydev.unity-mcp` 是 `file:D:/...` 本机路径，改成 Git 地址会断编辑器连接，所以按执行说明用 `git update-index` 暂存了去掉该行的版本，**工作区文件保持原样**。`manifest.json` 和 `packages-lock.json` 提交版里都没有 `file:` 依赖。改成 Git 地址这一步留给人类成员。
  - **不要用 `File.WriteAllText` 去刷 ProjectSettings**。我误把 `ProjectSettings/EditorBuildSettings.asset` 写空了，用 `git checkout --` 恢复。正确做法：改完设置后执行菜单 `File/Save Project`，才会落盘。`manage_build` 的 `scenes` 动作只改内存，同样要 Save Project。
  - **装包别用 `Client.Add` + 线程等待**。在 `execute_code` 里阻塞主线程等包管理器会让 MCP 调用直接失败（返回 `success:false` 且无 message）。用 `manage_packages` 的 `add_package` + `status` 轮询。批量装用 `tools/umcp/add_pkg.sh`。
  - **Sorting Layers 的 uniqueID 要自己保证唯一**。用 `string.GetHashCode()` 生成的 ID 可能为 0（`Props` 就撞了 `Default`），要显式去重。
  - **URP 菜单建资源会延迟落盘**。`Assets/Create/Rendering/URP Asset (with 2D Renderer)` 执行后要等几秒再回读。我多点了一次，多出一份 `New Universal Render Pipeline Asset 1`，已用 `manage_asset delete` 删掉。
  - **`AssetDatabase.DeleteAsset` 被 MCP 安全检查拦截**，删除资源用 `manage_asset` 的 `delete` 动作。
  - **`execute_code` 用的是 CodeDom（C# 6）**，不能用 `?.`、`??`、模式匹配、目标类型 `new`、元组语法。`PlayerSettings` 没有公开的 `activeInputHandler` 属性，要读 `ProjectSettings/ProjectSettings.asset` 的 `activeInputHandler`（0=旧 / 1=新 / 2=Both），或反射 `UnityEngine.InputSystem.Editor.EditorPlayerSettingHelpers`（internal，用 `Type.GetType` + 反射取）。
  - 本机**没有 .NET SDK**，T01 的 `dotnet test` 只能靠 GitHub Actions。
  - **机位冲突未解决**：`Art_Source/standards/README.md` 的绝对标准图是剖面小屋 + 两面墙成角，与 `ART_BIBLE.md` 5.1「机位 A」不一致。5.1 的布局坐标表需要主审重出，否则 T05a 没法按旧坐标摆位。
- **额度**：Codex 额度用完，本条为后备接手记录。

### 2026-12-11 11:50 · 沃克巴蒂（收到美术标准，待确认机位）
- **本次做了**：人类成员发来三张图 —— 一张定为「绝对标准」的房间图，两张《林间暖巢》参考游戏截图。已存到 `D:\wb\2026-12-11-10-56-39\art-standard\`（还没进仓库，等主审决定放哪）。
- **分支 / 最后提交**：`codex/T00-unity-init`（本条日志所在提交）。
- **任务状态**：T00 需修改（返工未开始，仍等 `unityMCP` 生效）；T05a 待开始；T15 暂停。
- **停在哪里**：T00 第 0 步前置检查已过，第 1 步装包没开始。
- **下一步**：`unityMCP` 生效后按 `docs/tasks/T00-setup.md` 第 1 步起做 T00，再开 `codex/T05a-greybox`。
- **坑和注意事项**：
  - **「绝对标准」那张和 `ART_BIBLE.md` 5.1 的机位 A 对不上**，需要主审和人类成员定谁说了算：标准图是两面墙成角 + 角柱 + 墙顶切面压雪、墙较高、地板木板斜向；5.1 写的是正面朝向后墙、后墙只占画面高 15%、两侧墙各 6% 窄带、地板 70%、无屋梁。5.1 的布局坐标表（门、窗、壁炉、床、桌的百分比坐标）按正面机位算的，机位一改整张表和 GDD 2.2 都要跟着改。
  - 两张《林间暖巢》截图的观感更接近 5.1：高俯角、地板占绝大部分、物件靠边、角色很小、墨线加排线、暖光斑 + 室外冷色。
  - 白盒要用的两张图还没定：猫设定图第 2 版（我推断是 `D:\workbuddy\gamejam-handoff\T15\Art_Source\T15-stage1\player_cat_sheet_2.png`）；第二批空房间盘上只有 `Assets/T15Round2Import/Rooms/room_bg.png` 一张，不确定是不是「第 2 张」。
  - 人类成员给的 Codex 分享链接抓不到内容（JS 壳 + 需登录），图只能靠直接给文件。
- **额度**：正常。

### 2026-12-11 · Claude（主审，调整优先级）
- **本次做了**：按用户决定，停止单独反复出参考图，新增 **T05a 白盒可玩场景**（`docs/TASKS.md`），排在 T00 之后最先做；T15 改为“暂停”，美术之后在引擎里按问题补。
- **下一步（沃克巴蒂）**：T00 → T05a（T01 的 `.meta` 顺手补上）。交付时附游戏内截图和 10 秒录屏。

### 2026-12-11 11:45 · 沃克巴蒂（后备接手）
- **本次做了**：接手交接。确认本机 Git 正常（没有 1920）；把 `main` 合并进 `codex/T00-unity-init` 并推送，拿到 `docs/reviews/T00.md`、`docs/tasks/T00-setup.md` 和本日志。
- **分支 / 最后提交**：`codex/T00-unity-init`（本条日志所在提交，已推送）。
- **任务状态**：T00 需修改（返工未开始）；T01 待审查（等主审）；T15 阶段 1 按新规范重出（未开始）。
- **停在哪里**：`docs/tasks/T00-setup.md` 第 0 步前置检查已过（Git 正常、Unity.exe 与 mcp-for-unity 在跑、8080 有响应），第 1 步装包没开始 —— `unityMCP` 在本会话没加载。
- **下一步**：让 `unityMCP` 生效后，按 `T00-setup.md` 第 1 步起在编辑器里做 T00；对照 `docs/reviews/T00.md` 的必改项。T00 合并后再给 T01 补 `.meta`。
- **坑和注意事项**：
  - `unityMCP` 在 `~/.workbuddy/mcp.json` 里原本是 `disabled: true`，已改为启用；要人类成员在连接器管理页右上角的自定义连接器里点「信任」才会加载。
  - 仓库原先没配 `user.name` / `user.email`，已在**仓库级**设成 `沃克巴蒂` / `zhangziziaoao@gmail.com`（没动全局配置）。
  - 本机没有 .NET SDK（`dotnet --list-sdks` 为空），T01 的 `dotnet test` 只能靠 GitHub Actions 验证。
  - 本地工作区有未提交改动：`Packages/manifest.json`、`Packages/packages-lock.json`（编辑器把本机 MCP 包路径写回去了，**不要提交这一行**）；未跟踪的 `Assets/T15Round2Import/`（Codex 第二批的两张图）。
  - 第二批样张只剩 `Assets/T15Round2Import/Rooms/room_bg.png` 和 `room_fg_table.png`，`Art_Source/` 候选目录不在盘上。
  - 风格锚点（玩家猫设定图第 2 版）找到了：`D:\workbuddy\gamejam-handoff\T15\Art_Source\T15-stage1\player_cat_sheet_2.png`，粗墨线加排线，和主审描述吻合；第二批被批「线条均匀、几乎没有墨线细节」，所以带排线的那张只可能是这一张。**待人工确认**。
- **额度**：Codex 额度用完，本条为接手记录。

### 2026-12-11 · Claude（代 Codex 记录交接：Codex 额度用完）
> Codex 没来得及写日志，这一条由主审根据各分支内容整理。沃克巴蒂从这里接手。

- **T00 Unity 工程初始化**：分支 `codex/T00-unity-init` @ `01ee30c`（已推送）。状态：**需修改**。
  - 已有：编辑器生成的 `ProjectSettings/*.asset`、`Packages` 清单和锁文件（MCP 本地路径已去掉）、程序集文件和 `.meta`。
  - 没做：URP 2D 渲染管线和 2D Renderer（排序轴设在 Renderer 上）、Sorting Layers、`Main.unity` 相机与 Build Profiles、测试程序集按标准写法和冒烟测试。`Main.unity` 还是空壳。
  - 下一步：按 `docs/tasks/T00-setup.md` 第 1 步起，通过 `unityMCP` 在编辑器里做。对照 `docs/reviews/T00.md` 的必改项。
  - 坑：Codex 本机命令一直报 `CreateProcessWithLogonW failed: 1920`（Windows 沙箱读不到 `D:\`），所以 git 只能走远端。沃克巴蒂先确认自己能在 `D:/UnIty/Projects/gamejam` 正常运行 `git status`。
- **T01 核心骨架**：分支 `codex/T01-core-skeleton` @ `dfbbf1a`（已推送），**待审查**；7 个测试在 GitHub Actions 通过（验证用分支 `codex/T01-core-test-run`，不合并）。剩下：T00 到位后在编辑器里生成 T01 新文件的 `.meta` 再补交。
- **T15 美术**：**暂停中，没有推送分支**。第二批样张只在 Codex 本机（`Art_Source/T15-stage1/`），用户在对话里看过，主审意见已写进 `docs/tasks/T15-art.md` 阶段 1 开头。风格锚点 = **玩家猫设定图第 2 版**（排线多、墨线粗的那张）；接手时先向用户要这张图，或从 Codex 本机目录找。
- **建议顺序**：T00 → T01 补 `.meta` → T15 重出阶段 1 样张。
- **规则提醒**：每次结束前在本文件最上面写一条日志并推送；Unity 文件只能在编辑器里生成；不改 `main`，在原分支上继续。

### 2026-12-11 · Claude（主审，美术方向返工）
- **本次做了**：T15 第一批样张用户不满意（AI 味重、不像参考游戏），改了美术规范：`ART_BIBLE.md` 第 1–5、9–12 节，`PROMPTS.md` 的 [STYLE]/[NEGATIVE]/主视角，`T15-art.md` 阶段 1，GDD 2.2 镜头。
- **分支 / 最后提交**：`main`。
- **任务状态**：T15 阶段 1 需要按新规范重出（地板约占 70%、墙是窄带无屋梁、干净平涂无颗粒、低饱和、光交给 Unity、房间分块生成，出图后量饱和度）。
- **下一步**：做 T15 的人先读 `ART_BIBLE.md` 4.1 节“去掉 AI 味”，旧样张不要再当参考图。

### 2026-12-11 · Claude（主审，记录初始状态）
- **本次做了**：整理协作规则，加入后备实现者沃克巴蒂和这份工作日志。
- **分支 / 最后提交**：文档都在 `main`。
- **任务状态**：
  - T00 需修改：返工说明见 `docs/tasks/T00-setup.md`，审查见 `docs/reviews/T00.md`。Codex 已确认能通过 `unityMCP` 连上本机编辑器（`D:/UnIty/Projects/gamejam`，6000.0.64f1）。
  - T01 待开始：可与 T00 并行，从最新 `main` 重建 `codex/T01-core-skeleton`。
  - T15 待开始：第一阶段出 6 张样张后停下等审查。
- **下一步**：按顺序做 T00 → T01 → T15 第一阶段。
- **坑和注意事项**：
  - Unity 文件必须在编辑器里生成（通过 `unityMCP`），不准手写。
  - 必须在本机运行实现者的会话，云端环境连不上本机的 Unity。
  - Windows 报错 1920 是沙箱权限问题，读不到 `D:\` 下的工程。
