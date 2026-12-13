# T06c 剩下的界面改动，全部交给沃克巴蒂〔2026-12-13 Claude 新建〕

用户 2026-12-13 定：**「全先让 WB 全去做」**——`docs/design/UI_CHANGES.md` 里还没做的条目，先全部由沃克巴蒂做；Claude 下指令、审查。
每一条的「为什么」和用户原话都在 UI_CHANGES 对应编号里，这里只写怎么做、改哪、做完怎么验。

〔2026-12-13 Claude 改〕用户定分工：**Claude 写代码，写完把做好的全部交给沃克巴蒂**——沃克巴蒂在 Unity 里跑、截图、验收，再搬进 WinterUI；Claude 照用户的话改代码，不在一边干等。顺序：
1. **#28 + #60** 烤完进背包、熟的能卖、背包上排熟食 6 格 / 下排生的 8 格——**main 已做**（见第 4 部分 #28 开头的验收清单）。
2. **#55 整套数值**——Claude 接着写，第 6 部分 1→7，写完一条在这里标「main 已做」。〔2026-12-13 Claude 改〕第 1~11 条 Core **main 已做**（见第 6 部分各条），界面里 WinterUI 那一半由沃克巴蒂接。
3. **#61 壁炉描边歪了**——Claude 改 `tools/art/cut_room.py` 的点、重出图。〔2026-12-13 Claude 改〕**main 已做**：点在 `Assets/Art/Room/room_main.json` 的 Fireplace `area`（左上段改成沿烟囱左边、壁炉架后角走），已重跑 `cut_room.py`，只变了 `hl_fireplace.png`、`hlo_fireplace.png`。沃克巴蒂：Build Room 后鼠标放壁炉上截一张，描边上半截应贴着烟囱左边。
4. **#59 没做完便签就开窗的提示**——Claude 先做 main 房间这一半。〔2026-12-13 Claude 改〕**main 已做**：第一天便签没做完走到窗口，屏幕正中一块木牌「先完成外婆的便签 / 还差：…（便签在屋里右上角）」，3 秒后淡到半透明；回屋后便签沿外框一闪一闪，开了窗才停（`DayHud.NoteHint`、`DayHud.FirstUnfinishedTutorialTask`）。沃克巴蒂：截一张窗口里的木牌、一张回屋后发亮的便签；WinterUI 里点窗 / 门的地方照这个接。
5. **#65 窗口雪堆上的黑竖线**〔2026-12-13 Claude 新建〕**main 已做**：重出 `Assets/Art/Views/view_window_drift.png`（只这一张变了）。沃克巴蒂：拉 main，Unity 里图会自动刷新（不用 Build Room），进窗口截一张客人前面的雪堆，应没有黑竖线、黑桩；WinterUI 用的是同一张图，不用搬。
6. **#66 餐铃和货不在一层**〔2026-12-13 Claude 新建〕**main 已做**：`WindowSill.DrawBell` 底边落在货那条线、跟台面视差、染台面光。沃克巴蒂：进窗口左右晃鼠标，铃和货一起动；傍晚 / 夜里一起变暗；截一张。WinterUI 搬过来时别覆盖这段。
需要 WinterUI 的那一半（主界面、床、交易大窗口、储存页……）等第 0 部分 Codex 交出来，沃克巴蒂照 main 的做法搬过去。

## 规矩（先读）

- **一次只做一条**：做完一条 → 在 Unity 里跑一遍 → 截图 → 提交推送 → 在 `docs/WORKLOG.md` 最上面写一条 → 再做下一条。别攒一大包。
- **分支**：从最新 `main` 拉 `wb/T06c-ui`，每条一个提交，提交说明写 UI_CHANGES 编号（例「UI #31 烤东西默认 1 个」）。Claude 审过再合 `main`。
- **改哪写哪**：改到的地方加标注 `〔2026-12-13 沃克巴蒂 改〕`（新建的写「新建」），删掉被替换的旧代码，不留旧版本副本。
- **不提交**：截图、录屏、参考视频；`Packages/manifest.json`、`packages-lock.json` 里本机 MCP 的 `file:` 那一行。
- **场景、`.meta` 只能由 Unity 生成**，不要手写。新图第一次进工程，让 Unity 生成 `.meta` 后一起提交。
- **WinterUI 是 Codex 的代码**：第 3 部分开工前，先确认 Codex 已经把 WinterUI 提交推送、并且**不再改**它（在 WORKLOG 写一句「WinterUI 交给沃克巴蒂」）。两个人同时改同一份代码会打架，Codex 没交出来就只做第 1、2 部分。
- 卡住超过半小时（编译报错看不懂、合并冲突、不知道放哪）：停下来，把报错原文写进 WORKLOG，等 Claude。

## 第 0 部分：先把 WinterUI 交进 git（〔2026-12-13 Claude 新建〕最急）

用户这次玩的是 main，发现**以物易物、床的第一视角、壁炉里的背包、开游戏的主界面全都没了**——这些只在 Codex 本地的 WinterUI（UIWork 工作区）里，从来没提交过。东西没丢，但只要那个文件夹一删就真没了。
1. **Codex**：马上把 UIWork 里全部改动提交，推到 `codex/winterui`（不合 main、不改 main），推完在 WORKLOG 写一句「WinterUI 交给沃克巴蒂」，之后不再改。**提交前不要清理、不要 reset、不要删文件夹。**
2. **沃克巴蒂**：拉 `codex/winterui`，新建 `wb/T06c-ui`，合进最新 `main`（冲突时 `DayHud.cs`、`WindowSill.cs`、`FireplaceView.cs`、`UiKit.cs` 以 main 为准，WinterUI 多出来的功能接到 main 的写法上）。合完先验这 4 样都回来了：开游戏有主界面、床能进第一视角、壁炉画面能开背包、窗台有以物易物。截图给 Claude。
3. 然后再做第 1~4 部分。

### 〔2026-12-13 Claude 新建〕裁定：两套 Core 撞车，**Core 全部以 main 为准**
沃克巴蒂合并时发现 `codex/winterui` 带着 Codex 自己的一套 Core（`WinterRules.cs` 的 `PackCommand` / `Pack` / `State.Cells` / `CookedPrice`，还有改过的夜间数值），和 main 上照用户数值总表重写的 Core 对不上。定法：
- **不合 `codex/winterui` 的 Core**：`Assets/Scripts/Core/**`、`tools/CoreTests/**` 一律取 main 的；`WinterRules.cs` 删掉。Codex 那套夜间数值（火灭 −45、没动就 −65、床减夜损……）作废，以 `GDD.md` 数值总表为准。
- **只搬界面**：`WinterUI.cs`、`Assets/Resources/Winter/**` 的图、`DayHud` / `WindowSill` / `RoomActions` / `FireplaceView` / `UiKit` / `CatAnimator` / `RoomHotspots` / `GreyboxController` 里 WinterUI 多出来的界面，接到 main 的命令上。
- 做法：从最新 main 拉 `wb/T06c-ui`（旧的那个合并提交不要了），`git checkout origin/codex/winterui -- <上面那些界面文件和图>`，再逐处把 `Pack.*` 换成下表；`.meta` 跟着图一起取，不手写。
- **背包**〔2026-12-13 Claude 改，用户：「背包系统本来是已经整好的，只需要合并整合，不用重新搞」「收尾阶段，房间里点背包要出来和买卖时一样的、能解锁格子的整页背包，不要下面那个框」〕：**WinterUI 的背包页整套保留**（皮背包九宫格 + 下面 5 格随身栏、拖动换位、垃圾桶、扩充 3 格 · 12 冰晶、右键吃）。房间里点挎包 / 按 B、Tab 打开的就是这一页；main 房间底下滑出来的两排框（`DayHud` 里 `_bagOpenT` 那段 `UiKit.Bag(_barRect)`）删掉。壁炉里拖去烤的那排、窗台 5 格栏不动。#60「两排固定格」在房间里作废，以这页为准。
  - Core：把 `WinterRules.cs` 里**背包那一半**留下来接到 main：`State.Cells`、`Pack.Add / Sync / Valid`、`PackCommand` 的 `Swap`、`Discard`、`Expand`（`Eat` 也可以留，内部改成发 main 的 `EatRaw` / `EatCooked`）。改一处：main 的熟食和特殊道具在 `Inventory` 里（`ItemId` 8~18），`Sync` 要把 19 样都排进格子——格子编码用 `(int)ItemId + 1` 做 kind，`Pack.Cooked` / `Ingredient` 那套换算删掉；`Trade` 里 `cookedSlot` 那段不要（卖熟食走 main 的 `TradeCommand`）。`Exchange`、`SellCooked`、`Upgrade`、`Continue`、`Gift`、`CookedPrice` 和 Codex 改的夜间数值都不要，用下表 main 的。`Evaluate` 里那句「成功后 `Pack.Sync` 放不下就 `pack.full`」保留。存档 `Cells` 照 Codex 的读法（405ed7c 的旧档迁移测试一起带过来）。
  - 测试：`WinterTests.cs` 带过来，改到 main 的命令上；`dotnet test` 全过再推。

| WinterUI 原来调的 | main 上换成 |
|---|---|
| `PackCommand(Eat, 格)` | 生的 `DayCommand(EatRaw, 物品)`；熟的 `DayCommand(EatCooked, 物品)`（或直接 `DayHud.Eat(物品)`） |
| `PackCommand(SellCooked, 格, 第几位客人)` / `CookedPrice` | `TradeCommand(客人, 熟食, false)`，价钱 `UnitCrystals(客人, 熟食, false)` |
| `PackCommand(Exchange, 格, 第几位客人)` / `Pack.Gift` | **新** `ExchangeCommand(客人, 给的, 换的)`；列选项用 `ExchangeAllowed(客人, 给的, 换的)` |
| `PackCommand(Discard, 格)` | 保留（背包页的垃圾桶，整格扔）；main 的 `DiscardCommand` 也能用 |
| `PackCommand(Upgrade, 设施)` / `Pack.Price` | `UpgradeCommand(设施)`，价钱 `Config.UpgradeCosts[等级 − 1]` |
| `PackCommand(Expand)` | 保留（扩充 3 格 · 12 冰晶，8 → 11 → 14） |
| `PackCommand(Swap, a, b)` | 保留（拖动换位） |
| `PackCommand(Continue)` | `ContinueEndlessCommand`（#64） |
| `State.Cells[i]` | 保留；kind 改成 `(int)ItemId + 1`（19 样，含熟食、特殊道具），数量还是 `% 100` |
| `State.Exchanged` | `State.ExchangedToday`（客人集合） |

〔2026-12-13 Claude 新建〕沃克巴蒂验收时报的 4 个问题（温度计只到 60 画不出白狐 65°、客人卡「卖出的冰晶」被划线挡住、窗台卡片一行字看不见 + 一个空白按钮、交易按钮压温度计）**都不在 main 上**（main 的温度计管子画到约 76°，65° 的头像画得出来；main 没有「卖出」这行字），是 WinterUI 合进来以后的界面。搬 WinterUI 时顺手修：温度计用 main 的 `DayHud.DrawThermometer`；卡片那几处照 main 的 `UiKit.Text` 颜色写，空按钮删掉；交易按钮跟 #52 一起挪。

**顺序（沃克巴蒂）**：先 **A + C**——第 2 部分（只动 main 的房间代码，不碰 WinterUI）+ 验收 Claude 交出来的（#59、#61、#64 的 Core、#65），一条一推；再照上面的表把 WinterUI 搬到 main 上，搬完先截 4 张（主界面、床第一视角、壁炉背包、窗台以物易物）给 Claude，之后才动第 3 部分。

## 第 1 部分：验收 main 上已经做好的（先做，不写代码）

拉 `main`，点 **Build Room**，进 Play，截下面这些（发给 Claude，不进 git）：

| UI # | 截什么 | 看什么 |
|---|---|---|
| 43、12、14 | 〔2026-12-13 Claude 新建〕左上新状态栏：一早、做了 3 件事、睡一觉第二天早上 | 挂历天数跟着翻（第 1 → 第 2 天），「再撑 N 天开春」对；火柴盒「剩几根/8」和 8 根火柴新旧对得上，划掉一根亮一下；三块切片是心 / 火苗 / 冰晶图标 + 数字；字是毛笔字、不压到画；水印没了 |
| 35、36 | 温度计缩小一张、点开放大一张，冷 / 暖各一次 | 木框右边没有白渣；点一下放大、再点缩回；缩小时挂在状态栏下面、不和它叠 |
| 37、40 | 开窗后按餐铃三次，各截一张 | 第一位从右边滑进来；换人时上一位从左边走、下一位从右边进；送完说「外面没有客人了」；「叮」刺不刺耳 |
| 38 | 转盘：一早、用掉 4 件事、火柴用完 | 指针从太阳（左）转到月亮（右）；木框上的雪贴着屏幕顶；不压右上的便签 |
| 11 | 外婆便签第一天、第二天 | 字在纸上，不压右下的卷轴和叶子 |
| 40、44 | 铜铃近景一张、鼠标放上去一张 | 〔2026-12-13 Claude 改〕铃贴屏幕左边、不挡东西；高亮是贴着铃外轮廓的一圈光，不是方块 |
| 57、58 | 〔2026-12-13 Claude 新建〕便签晃的时候、壁炉里烤好东西浮起来时 | 便签中间没有井字缝；烤好的东西是沿形状一圈光，不是方框 |
| 45、47 | 窗台物品栏（有客人时）、挎包鼠标放上去 | 能卖的东西沿外轮廓淡淡亮一圈；右下冰晶牌是冰晶图标 + 数字 |
| 51 | 〔2026-12-13 Claude 新建〕猫左右、上下走几步，录 3 秒 | 没有半透明重影；脚步和移动对得上、不打滑。顿的话说一声 |
| 46 | 壁炉画面拖果子进去 | 光是拱形、和炉膛口的半圆对上；对不上就调 `FireplaceView.firebox`（Inspector 里）再截 |

## 第 2 部分：main 上的（Claude 的代码，沃克巴蒂接手改）

### #24 猫脚下加影子
- `Assets/Scripts/Game/CatAnimator.cs`（或猫的 SpriteRenderer 所在物体）：加一个子物体画一块椭圆影子（半透明深棕 `(0.12, 0.08, 0.05, 0.35)`，宽约猫身宽 0.8 倍、高 0.25 倍），跟着猫走，排序在猫下面、地板上面。
- 影子用现成的贴图 `Assets/Art/Views/view_shadow.png`（窗台货物底下那张），别新画。
- 猫睡觉 / 蜷成一团时影子缩小一点；摇树跳起来时影子变小变淡。
- 验：猫在屋里走一圈、摇树、睡觉各截一张。

### #16 壁炉火光的遮挡阴影改成半弧形
- 现在是长方形（房间遮挡图在 `Assets/Art/Room/occ_*.png`，壁炉那张可能叫 `occ_fireplace*`；也可能是 `FireplaceView` 里画的那块）。先在 Unity 里找到是哪个物体（Scene 里点壁炉口那块暗影）。
- 改成贴合壁炉拱口的形状：上面是半圆拱、下面直边。是贴图的话：在图片软件里把那张遮挡图的上沿改成圆拱，边缘羽化 6–10 像素；是代码画的：换成用拱形贴图画。
- 验：火大、火小、火灭各截一张，看暗影边是不是顺着拱口。

### #29 窗口画面两侧墙壁的白缝
- `Assets/Art/Views/` 里窗口画面的图层（墙、窗框）。在 Play 里进窗口画面，找白缝在哪两层之间（通常是墙图边上留了透明 / 白边，或两层没对齐）。
- 先试改位置 / 缩放让两层压住缝；不行就在图片软件里把墙图边缘往外补几像素同色木纹。
- 验：16:9 和 16:10 两种窗口比例各截一张，两边都没有白缝。

### #30 窗口画面中间的雪地贴图
- 要新图：先问 DSH 有没有；有图就换 `WindowSill.ground` / `drift` 用的那张（同名覆盖最省事），没图先跳过这条，WORKLOG 里写「等 DSH 出图」。

### #15 第一天新手教程
- Core 已有 `GameState.TutorialStep`，外婆便签（`DayHud.DrawNote`）第一天也已经按步骤打勾。缺的是「指一下」：
- 每一步在要点的东西上画一个轻轻上下浮动的箭头 + 一句话（用 `UiKit.Outlined` 写字）：添柴 → 壁炉；摇树 → 茶树；烤 → 壁炉；开窗 → 窗口；交易 → 窗台上的货；睡觉 → 床。做完一步才指下一步；右上角加「跳过教程」，点了以后第一天不再指。
- 箭头位置：房间里用 `RoomHotspots` 里各交互点的位置，窗口里用 `WindowSill` 的货物位置。
- 验：从新游戏开始把第一天走完，每一步截一张；再开一局点「跳过」截一张。

## 第 3 部分：WinterUI 里的（Codex 交出来以后做）

先把 WinterUI 分支合上最新 `main`（冲突时 `DayHud.cs`、`WindowSill.cs` **以 main 为准**），再按顺序做：

| UI # | 做什么 |
|---|---|
| 40 | 去掉「请下一位客人」按钮，统一用 main 的餐铃（`WindowSill.RingBell`）。客人出场一律从右边滑进来（#37）。 |
| 36 | WinterUI 里如果另有一份温度计，删掉，用 main 的（平时缩小、点开放大）。 |
| 41、49 | 〔2026-12-13 Claude 改〕用户又说了一遍：现在还是小窗口、右边那几块框没合成一个——要**一个大窗口**，像深空当铺：右边客人那栏往上下都拉长，交换的东西全收进这一个框里。交易选项（卖、以物易物）收进**右边一个竖长的菜单框**：上面客人名字和头像，中间一条条交易（每条：给什么 → 得什么、数量），选中的高亮；最下面「结算」/「换」按钮。框用 `UiKit.Board` 画，靠屏幕右边、上下留 150 左右；顺便挡住右边窗框的瑕疵。左边原来那些按钮全部去掉。 |
| 42、23 | 冰晶升级：冰晶飞到**被升级的那样东西**上（不是屏幕中间）；冰晶画在最上层（`GUI.depth` 最小 / 最后画），到点就消失、闪一下，**不能被别的东西挡住、裁掉一半**。 |
| 39 | 设置齿轮：鼠标放上去 0.4 秒内转半圈，同时放大到 1.08 倍、**沿齿轮外轮廓**亮一圈暖光（〔2026-12-13 Claude 改〕用 `UiKit.OutlineTexture(齿轮画的位置, 齿轮图, UiKit.Warm, 0.8f, 4f * s)`，先画光再画齿轮；不要 `UiKit.Glow` 的方块光）；移开转回去、缩回、光灭。 |
| 31 | 拖食物去烤，一次默认 1 个。main 的壁炉本来就是一次烤 1 个（`FireplaceView` 每次只发一条 `DayCommand(Cook)`），所以是 WinterUI 的壁炉 / 拖放数量默认值不对：找到那里的默认数量改成 1，滚轮加减照旧。验：拖一个果子进去只烤 1 个、只扣 1 个。 |
| 18 | 删掉小屋里的储物箱（物体、代码、存档里的字段一起删）。 |
| 32 | 〔2026-12-13 Claude 改〕只删狐火蜜（`git grep` 一遍名字，引用删干净）。特殊道具、特殊剧情**不删了**——用户新数值表要了，见第 6 部分。 |
| 27 | 以物易物数值：同一种东西不能换同一种（换的两边物品必须不同）；换出去的总价值 ≥ 换进来的总价值（按 Core 的买入价算），不能白赚。 |
| 45 | 〔2026-12-13 Claude 新建〕WinterUI 里所有「方块光」高亮（背包格子、按钮、可点的东西）改成沿外轮廓的淡光：有图的用 `UiKit.OutlineTexture` / `OutlineSprite`（px 3~4、alpha 0.5 左右），没图的纯框保持原样。 |
| 52 | 〔2026-12-13 Claude 新建〕窗台的交易选项木牌现在压着温度计、餐铃压着货（截图里「卖烤果子」「换物」两块板子叠在温度计上）。**全部收进 #41 那个右边竖长窗口**，左边不留任何交易木牌；餐铃、台面上的货、物品栏、温度计各占各的位置，互不重叠。窗口照深空当铺：顶上客人名字；表头「出售」/「换物」两个页签；一行一条（左边东西图标 + 名字，右边价钱 + 冰晶图标），点一行选中；底下虚线隔开写「你的冰晶 N」「总计 ±N」；最下面一个按钮「卖出 1 件」/「换」。 |
| 53 | 〔2026-12-13 Claude 新建〕主菜单点「设置」：直接在主菜单上弹设置面板（盖在主菜单上，关了回主菜单），不进游戏。 |
| 54 | 〔2026-12-13 Claude 新建〕背包统一：房间、壁炉、窗台点挎包（或按 Tab / B）弹出来的是**同一个**大背包（`ui_bag_grid.png`），不再有的地方弹一排方格。房间那排方格（main 的 `DayHud.DrawBag` 里的 `Bar8`）换成这个大背包；以后 #19 格子背包也在这一个上做。 |
| 59 | 〔2026-12-13 Claude 新建〕第一天便签没做完时点窗 / 门：`Check(OpenWindowCommand)` 返回 `window.tutorial` 时，**屏幕正中**弹一块小木牌（`UiKit.Board`）写「先完成外婆的便签」，下面一行写还差哪一条（从便签任务里取第一条没打勾的），1.6 秒淡出，同时便签闪一下（`DayHud` 便签加一个 0.6 秒的发亮 / 抖动）。 |
| 60 | 〔2026-12-13 Claude 新建〕背包「没满说满」：现在只有前 4~5 格能放东西。**全部背包统一成卖东西时那个样子**：两排格子，上排 6 格放熟食（烤果子、烤坚果、烤蘑菇、烤鱼、烤肉、热茶），下排 8 格放生的（木头、木炭、水果、坚果、蘑菇、茶叶、鱼、肉）；每样东西固定在自己那格，数量写在格子右下，0 个时变淡，**不会「满」**。房间、壁炉、窗台都弹这一个（#54）；窗台上熟的、生的都能拖去卖（#28）。另外加一个「储存」页（和卖东西时的背包长得一样，标题写「储存」），放特殊道具（第 6 部分第 6 条），以后 #19 的升级、#20 垃圾桶也做在这一个上。做完 #19 的「格子数随升级变」那套就不要了——以这条为准。 |
| 61 | 〔2026-12-13 Claude 新建〕房间里壁炉的描边歪了：打开 `Art_Source/T05/` 下的房间图和 `tools/art/cut_room.py` 里壁炉（`fireplace`）的多边形，对着图把每个点挪到壁炉外沿（烟囱两边、炉台前沿），重跑 `python3 tools/art/cut_room.py` 出新的 `hl_fireplace.png`、`hlo_fireplace.png`，Build Room 后截图。不会量就截一张带坐标的图给 Claude。 |
| 62 | 〔2026-12-13 Claude 新建〕胜利 / 失败结局的文字动画、特效：照 `docs/tasks/T06b-screens.md` 结局那节接上（字一个个出来、雪 / 火光特效），截图给用户看。 |
| 22 | 背包界面换成 `Assets/Art/UI/ui_bag_grid.png`；设置、背包图标换成 `ui_gear.png`、`ui_bag.png`。 |
| 9、10、13 | 主界面、结局：照 `docs/tasks/T06b-screens.md` 做（没做完的接着做）。 |

## 第 4 部分：要改 Core 的（〔2026-12-13 Claude 改〕用户：「全部交给 WB」——方案就写在这里，沃克巴蒂照做）

动 `Assets/Scripts/Core/` 前先读 `docs/design/ARCHITECTURE.md`：Core 不能引用 UnityEngine；每改一处都要在 `tools/CoreTests/` 加测试，`dotnet test tools/CoreTests` 全过再提交。

### #19 格子背包 + #20 垃圾桶 + #21 背包升级
〔2026-12-13 Claude 改〕用户定：**用 WinterUI 已经做好的背包页**（见第 0 部分「背包」），合并进来就行，下面原方案不用照做。
- **配置**（`GameConfig`）：`SlotCap = 10`、`BarSlots = 5`、`BagBaseSlots = 3`、`BagSlotsPerLevel = 3`；背包等级 1–3，升 2 级 10 冰晶、升 3 级 20 冰晶（沿用 `UpgradeCosts`，用户定「数值不变」）。
- **存法**（`Inventory`）：新增 `Slot { ItemId? Item; int Count; }`，两组格子 `Bar`（5 格）和 `Bag`（3 + 3×(等级−1) 格）。**`this[item]` 和 `Counts` 保留**，改成从格子里加总算出来，这样现有的界面、交易、做饭代码不用跟着改。
- **放进来**（`Add`）：先补同种东西、没满 10 的格子（物品栏先、背包后），再放空格；放不下的数量返回给调用的地方。所有会多出东西的操作（摇树、买东西、以物易物、小树苗）先 `Check`：放不下就返回原因 `"bag.full"`（`GameText` / `UiText` 里加一句「背包满了」），不扣火柴、不扣冰晶。
- **拿出去**（`TryRemove`）：从数量最少的那格先拿，拿空的格子变回空格。
- **新命令**：`MoveSlotCommand(从哪组, 第几格, 到哪组, 第几格)`——目标空就挪过去，同种就合并（超过 10 的留在原格），不同种就对调；`DiscardCommand(哪组, 第几格)`——整格扔掉（垃圾桶）；`UpgradeBagCommand`——扣冰晶、背包多 3 格。这三个都**不花火柴**。
- **冰晶**：还是 `GameState.Crystals`，不进格子（界面上单独一格）。
- **存档**（`SaveData`）：存两组格子和背包等级；读旧存档（只有 `Counts`）时按物品栏先、背包后、每格 10 个装进去，装不下的丢掉并写一条日志。
- **界面**：WinterUI 的背包换成格子（用 `ui_bag_grid.png`），能拖着换位置、拖到垃圾桶上松手就扔（先弹一句「扔掉 3 个蘑菇？」确认）。

### #28 烤熟的也能卖（〔2026-12-13 Claude 改〕用户已定：「烤完先放进背包，想吃再吃」）
**〔2026-12-13 Claude 改〕main 已做（下面 1~8 步 Claude 都写了，69 个 Core 测试全过）。沃克巴蒂验收：**
- Build Room 后进屋，按 B 打开挎包：下排 8 格生的、上排 6 格熟的（烤果子、烤坚果、烤蘑菇、烤鱼、烤肉、热茶），两排木框接得上，上排顶上有雪；截图。上下排挤了、空了调 `UiKit.CookedRowOverlap`。
- 壁炉里烤一个果子：火、行动照扣，体温只扣「烤东西的力气」（不再当场加），飘字「水果烤好了，放进包里」，第一天第一次烤还会飘「烤好的在包里上面一排，点一下就吃」；上排「烤果子」多 1。
- 点上排烤果子（屋里、壁炉里左键或右键都行）：体温 +3.0，火柴不少；没有了会摇头说「烤果子没有了」。
- 开窗：窗台 5 格栏里会先放这位客人收的、再放包里有的熟食（喜欢的那位先放）；拖去卖，小鹿收烤果子 6、山雀收 5。
- 读一个今天以前的旧存档，背包不丢、熟食格是 0。
- 第一天便签「在壁炉里烤两次果子」照常能划掉，开窗照常解锁。
有问题截图写进 WORKLOG。**搬进 WinterUI**：WinterUI 自己的背包、交易窗口照 `UiKit.Bag` / `BagSlotRect` / `DayHud.Eat` 改，熟食图用 `cooked_*.png`（`GreyboxSceneBuilder.ItemSprites()` 已经按 14 格装好）。
先看 WinterUI：烤好的东西如果已经能进背包，只做第 4 步。不能的话（main 现在是烤完当场吃掉），照下面改 Core：
1. **加物品**：`ItemId` 末尾加 `CookedFruit, CookedNut, CookedMushroom, CookedFish, CookedMeat, CookedTea`（只能加在最后，前面的编号不能动，旧存档才读得出来）。
2. **烤**（`DayAction.Cook`）：前面照旧（要有火、炉子等级够、扣生的、扣火、算「烤东西花力气」的体温 `cost`、`MealsCookedToday++`、用 1 根火柴），但**不再加** `CookedBodyGains`：改成 `body -= cost`，背包里 `Add(熟的, 1)`。背包满了（#19 做完以后）返回 `bag.full`，什么都不扣。
3. **吃**：新加 `DayAction.EatCooked`，和 `EatRaw` 一样**不用火柴**：扣 1 个熟的，体温 + `CookedBodyGains[生的]`（热茶 + `TeaBodyGain`），上限 `MaxBodyTemperature`，日志 `cooked.<物品>`。旧的 `RawBodyGains` 不动。
4. **卖**：客人收的东西（`GuestDef.Buys`）加上熟的，价钱按 `GDD.md`「数值总表」第 4 条（〔2026-12-13 Claude 改〕生的基础价 +2，喜欢的客人再 +1）。
5. **存档**：`SaveData` 读的时候 `Inventory` 长度比现在短（旧档 8 格）就在后面补 0，别判坏档；`version` 不用改。
6. **新手教程**：第一天「在壁炉里烤两次果子」（`DayHud` 便签任务）、`AdvanceTutorial`、开窗前要烤两次（`MealsCookedToday < 2`）都不用改；烤完第一次时弹一句提示「烤好的果子在包里，点一下就吃」（`UiKit.Float` 或外婆便签都行）。
7. **界面**：熟的用 `Assets/Art/Items/cooked_*.png`（拖动时 `cooked_*_drag.png`）；在背包里点熟的 = 吃（发 `EatCooked`），和点生的吃一样的手感。
8. **测试**：`tools/CoreTests` 加：烤完背包多 1 个熟的、体温只扣力气；吃熟的不扣火柴、体温加对；旧 8 格存档能读；熟的卖价对。`dotnet test` 全过再提交。
做完截一张背包里有熟果子、一张卖给客人的，写进 WORKLOG。

### #64 春归结局 + 继续无尽挑战（〔2026-12-13 Claude 新建〕用户：「直接派任务到 wb」）
用户原话：「第 10 天晚上度过且睡觉之后，如果在各项指标都合格达标的情况下，第 11 天白天将直接进入春归结局为好结局，触发好结局结算动画。可自行选择是否继续进行无尽挑战。」
「只睡觉不烧火」照现在的表是第 10 夜长冬，撑不到春天，数值**不改**。

**main 已做（Claude，Core 底子）**：
- 第 10 夜睡完体温 > 0 → `Ending.Spring`（原来就有）。
- 新命令 `ContinueEndlessCommand`：只有春归、还没进无尽时能用（不然 `endless.invalid`）；清掉结局、`GameState.Endless = true`、翻到第 11 天（满火柴、新客人），日志 `endless.start`。无尽里不再有春归，过到长冬为止。
- 存档多一个 `Endless`（旧档 = false）。测试 `SpringThenEndlessGoesOnUntilLongWinter`；96 个全过，编译通过。

**沃克巴蒂做**（分支 `wb/T06c-ui`，一条一提交）：
1. **好结局结算动画**：第 11 天早上春归不再只是日记一页，接 #62 / `T06b-screens.md` 结局那节：雪化、光照进来、字一个个出来，结算写天数、认识的客人数、攒的冰晶。
2. **两个按钮**：结算最后给「继续无尽挑战」（发 `ContinueEndlessCommand`，关掉结算回屋里第 11 天）和「再来一次」（现在 `DayHud.TurnPage` 里的 `controller.NewGame()`）。现在 main 春归后只有「再来一次」，按钮在 `DayHud.DrawDiary`。
3. **无尽里的文字**：左上牌子 / 挂历现在写「再撑 N 天开春」「最后一天」（`DayHud.cs` 两处 `cfg.DaysToSurvive - st.Day`），`st.Endless` 时改成「无尽挑战 · 第 N 天」；日记「明天是最后一天了」「这是最后一夜了，醒来就是春天」（`RoomActions` 睡前卡）在无尽里不要出。
4. **无尽的规则**照 `GDD.md` 12.4（第 11 天起夜损每天 +1——现在公式 5 + 天数已经是；客人需求每 2 天 +1；每 4 天一次寒潮 +4；床上可「结束挑战」进结算）。这几条要改 Core（`GameSession`），先在 `tools/CoreTests` 写测试再改；拿不准就先做 1~3，把问题写进 WORKLOG 等 Claude。
5. **无尽长冬**的结算和普通长冬分开写：「你多守了 N 夜」，不算失败。
6. 截图：春归结算、点继续后第 11 天的屋子、无尽里的挂历、无尽长冬结算。

## 第 6 部分：用户定的整套数值（〔2026-12-13 Claude 新建〕UI #55）

全部写在 `docs/design/GDD.md` 开头「数值总表」，和后面各节冲突时以它为准。先查 WinterUI 里 Codex 是不是已经按这套做了（这份表很可能就是 Codex 那边整理的）：做了的打勾，没做的照表改。按下面顺序，一条一个提交，每条都在 `tools/CoreTests` 加测试、`dotnet test` 全过：
1. **第 4 条价格**（`GameConfig` 的客人买卖价、3 心熟客价、熟食价 + 喜欢的客人 +1）——和 #28 一起做。〔2026-12-13 Claude 改〕**main 已做**：`GameConfig.BaseSellPrices` 一张表（2/4/3/2/3/4/4/5），客人表只写收 / 卖哪几样；卖 = 基础价（毛利 15% → 0）、买 = 基础 + 2（`BuyMarkup`）、好感 ≥ 6 买 = 基础价；首访折扣、木炭涨价默认关掉（开关还在）。沃克巴蒂验收：开窗看名牌上的价、拖着买卖的价对得上这张表；名牌上不再写「第一次来便宜 1/4」。
2. **第 1、2 条夜间结算**（体温分档、室温流失、寒潮加损、床铺加成）。改完跑一局「只睡觉不烧火」，确认约第 9 夜长冬。〔2026-12-13 Claude 改〕**main 已做**：夜损 = 5 + 天数（`BaseNightTemperatureLoss` 4 → 5），火 ≥ 2 −3、火 ≤ 1 +3；夜间体温按睡前室温分档（`NightBodyChanges`：≥40 +1、30–39 0、20–29 −2、10–19 −4、0–9 −8），火灭再 −1（`ExtinguishedNightExtraBodyChange`），床 Lv2 +1 / Lv3 +2 不变；日记判断火灭改读新日志 `night.fire.out`。照表算「只睡觉不烧火」是**第 10 夜**长冬（测试 `SleepingWithoutFireReachesLongWinterAroundNightNine` 写了每晚的数），撑不到春天这点对。寒潮加损（+2/+3/+4）等第 11 条寒潮日程一起做。沃克巴蒂验收：睡一觉看日记里的夜损、体温变化对得上这张表；火灭睡一觉日记要写火灭。
3. **第 5 条**做饭扣体温、火势目标（核对现有 `CookingBodyChanges`、`FireTargets`）。〔2026-12-13 Claude 改〕核对过，main 现有的数和表一样，不用改。
4. **第 7 条升级**、**第 11 条寒潮**（排程、保底、预报、寒潮当天提示）。〔2026-12-13 Claude 改〕**main 已做（Core）**：
   - 升级：main 原来没有升级命令，新加 `UpgradeCommand(FacilityId)`（10 / 20 冰晶，最高 3 级，不用火柴；原因键 `upgrade.max` / `upgrade.funds`）。壁炉、床、树各级的效果 main 原来就和表一样。窗户 Lv2 / Lv3 多来普通客人（50%；70% 再 40%）新做了，从升级后第二天起算。**升级的界面 main 没有**（在 WinterUI），沃克巴蒂把 WinterUI 的升级按钮改成发 `UpgradeCommand`。
   - 寒潮：开局排好整局（`GameState.ColdWaveDays`，存档里也存；旧档读的时候补排）；寒潮夜夜损 +2/+3/+4、体温 −2/−3/−4；当天清早日记写「今晚寒潮，室温会额外多流失 X 度」，第二天日记写「昨夜寒潮」。**预报**（1 心「三天内」/ 2 心「明天后天」/ 3 心精确、风铃永久精确）的显示在 WinterUI 的来客板，读 `GameSession.ColdWaveIndex(第几天)`。
5. **第 8 条特殊动物概率**、**第 9 条首次出现剧情**、**第 3 条交易随机剧情**（对话框：木牌底 + 毛笔字，点一下继续）。〔2026-12-13 Claude 改〕第 8、9 条 **main 已做**：特殊动物按概率来（`SpecialChances`、没达标 10%），概率每天清早定好，开窗前的预览、温度计上的小纸片和真开窗一样；第一次来写日志 `story.first.<客人>`、+1 冰晶，窗台上飘它那句话（`GameText.FirstStory`）。日记里「明天…也会来」改成「也许会来」。最后一根火柴自动开窗时那句话 main 不飘——WinterUI 做正式对话框时一起接。〔2026-12-13 Claude 改〕第 3 条 **main 已做**：成交后 35% 冒一句（`TradeStoryChance`），其中 20% 多给 1 冰晶、20% 提示下一位可能来的特殊客人，日志 `story.trade.<客人>.<talk|gift|hint>.<第几句>`；多给的冰晶单独报在 `Preview.StoryCrystals`，价钱显示不受影响；窗台上接在「+3 冰晶」下面飘那句话（`GameText.TradeStory`，用户给的 4 句例句 + 通用 3 句），长句停 4 秒。**正式对话框**（`ui_dialog.png`、点一下继续、位置见上面 #63）由沃克巴蒂在 WinterUI 里接这两种日志。
6. **第 10 条五件特殊道具** + 背包「食材 / 特殊」两页。〔2026-12-13 Claude 改〕**main 已做**：`ItemId` 末尾加 `HandWarmer, LampOil, WindChime, Shutter, PremiumTea`（`ItemKinds.IsSpecial`）；兔子 / 红狐 / 猫头鹰 / 灰狼 / 白狐各卖自己那件（`GameConfig.SpecialItems`，按表价，不加 2，每次来访 1 件，风铃整局 1 次，窗台台面上摆在最前面）；新命令 `UseItemCommand`（不用火柴）：暖手炉当晚体温 +2、护窗板当晚夜损 −4（床边睡前卡片上出按钮）、夜灯油 +2 根火柴体温 −1 每天 1 次（屋里打开挎包时上排左边出按钮）；风铃买了就生效（`GameSession.HasWindChime`，来客板的精确预报读它）；高级茶喝热茶时自动用掉 +3。存档存今晚两样有没有用；读加道具之前的 14 格档补 0。场景构建器装 `special_*.png`。**背包「特殊」页**（每件一个「使用」按钮、写效果和剩余次数、用不了写原因）在 WinterUI 做，发 `UseItemCommand`，原因键 `special.tonight / special.today / special.passive`（中文在 `GameText.Reason`）。沃克巴蒂验收：重新 Build Room；开窗等兔子，台面上有暖手炉，买下后去床边看按钮、睡一觉看日记体温多 +2；火柴盒点了夜灯油会显示 10/8，看着别扭就截图给 Claude。
7. **第 6 条教程**：外婆便签的任务和数字照表改；教程奖励 2 冰晶 + 1 木头。〔2026-12-13 Claude 改〕奖励 **main 已做**（便签第 6 步做完 +2 冰晶 +1 木头，日志 `tutorial.reward`）；表里各步的数和 main 现有的一样。
**图已经有了**（〔2026-12-13 Claude 新建〕UI #56）：对话框 `Assets/Art/UI/ui_dialog.png`（用 `UiKit.Nine(rect, tex, new Vector4(40, 40, 40, 40), k)` 画，字用 `UiKit.Font`，左边可以放说话客人的小头像，右下角一个小三角「点一下继续」；〔2026-12-13 Claude 改〕UI #63：**位置在物品栏正上方一点**——底边 = 物品栏顶边往上 16（×`UiKit.Scale`），水平居中、宽不超过物品栏；不能压住物品栏、餐铃、温度计、右边交易窗口，截图验）；五件道具 `Assets/Art/Items/special_handwarmer`（暖手炉）、`special_shutter`（护窗板）、`special_premiumtea`（高级茶）、`special_windchime`（风铃）、`special_lampoil`（夜灯油）。前两张是新文件：在 Unity 里点一下 Refresh 生成 `.meta` 后一起提交；后三张是原地换图，`.meta` 不变。
改完一条，把 GDD 后面对应的小节也改成一样的数，并在那里标 `〔2026-12-13 沃克巴蒂 改〕`。拿不准的（例如「回复 +3」是 +3 还是 +3.0 度）先问 Claude。

## 第 5 部分：缺图的（〔2026-12-13 Claude 新建〕）

| UI # | 缺什么 | 怎么办 |
|---|---|---|
| 43、11 | 左上状态栏 | 〔2026-12-13 Claude 改〕**已做**：用户给了整块图，main 的 `DayHud.DrawHudPanel` 已接好（`ui_hud_panel.png` + `.json`）。沃克巴蒂：① 重新 Build Room，截图看左上：挂历天数、「再撑 N 天开春」、火柴盒「剩几根/8」、8 根火柴新旧、三块切片的图标和数字都对得上，睡一觉挂历翻成下一天，做一件事火柴少一根并亮一下；温度计在状态栏下面、不和它叠。② WinterUI 照搬：把 `DrawHudPanel` 和上面那组 `Hud*` 常数整段拷过去，替换 WinterUI 的左上木牌（数字从 WinterUI 自己的状态里取）。字压到画上、位置歪的，改 `Hud*` 常数，别改图 |
| 12 | 冰晶图标（现在格子里写的是字） | 同上，和 `icon_crystal.png` 用同一张 |
| 30 | 窗口中间雪地 | 见第 2 部分 |

## 字体、图标（〔2026-12-13 Claude 改〕用户已定，main 已接好）

- #14 字体：马善政毛笔楷书，`Assets/Art/Fonts/MaShanZheng-Regular.ttf`，main 的 `UiKit.Font` 已经用它。WinterUI 里凡是自己设字体（`GUIStyle.font`、`Font.CreateDynamicFontFromOSFont`、`TMP` 字体）的地方，全部改成用 `UiKit.Font`；字号太大太小（毛笔字比雅黑看着小一点）逐个调，截图给 Claude 看。
- #12 冰晶图标：`icon_crystal.png`（火苗 `icon_flame.png`、体温 `icon_heart.png`）。WinterUI 里写着「冰晶」两个字的格子、价钱旁边，换成这个图标。

## 还要用户定

- 〔2026-12-13 Claude 改〕暂无。（#28 用户已定：烤完先放进背包，见第 4 部分）
