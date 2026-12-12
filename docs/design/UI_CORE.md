# 界面接 Core 速查（T05 用）〔2026-12-12 Claude 新建〕

给做 T05 界面的人（现在是沃克巴蒂）。规则全在 Core 里，**界面不自己算任何数**（GDD 15.8）：能不能点、点了会怎样、价格多少，都问 `Check`。分工和不能碰的文件见 `docs/TASKS.md` 的 T05。

## 1. 先做什么（按顺序，每做完一步在 Unity 里点一遍）

1. `GameController`（`Assets/Scripts/Game/GameController.cs`）：开局 `GameSession.NewGame(种子)`，存着 `Session`；提供 `Check(cmd)` / `Execute(cmd)`，执行后转发 `Session.StateChanged`；提供 `Interact(Hotspot)` 事件（`Hotspot` = `Window / Fireplace / Bed / Tree`）。
2. HUD：体温条、温度计（含「下一次行动后」的箭头）、剩余行动、冰晶、第几天。
3. 窗口画面：今日来客、开窗按钮、交易改在窗台上，由 T05a 的 `WindowSill` 做（用户 2026-12-12 定「物品放在窗台上交易」，见 `docs/reviews/T05.md` 第 4 节）。T05 在窗口画面里只做**聊天、送礼、请帮忙**，当前客人读 `WindowSill.FrontGuest`。`UI_Dev` 里已有的交易面板留着测 Core 用。〔2026-12-12 Claude 改〕
4. 壁炉面板：添木头 / 木炭、烤五种食物、煮茶。
5. 树、床的小面板：摇树；只存档 / 睡下（带今夜预览）。
6. 快捷键 1–5、禁用原因、「⏳1 / 免费」标记。

界面先做在 `Assets/Scenes/UI_Dev.unity`（或 prefab），用调试按钮代替猫走过去，不碰 `Main.unity`。

**能直接用的图**〔2026-12-12 Claude 改〕：客人立绘 `Assets/Art/Characters/guest_<名字>.png`（名字和 `GuestId` 一样，全小写，如 `redfox`、`whitefox`）；物品图标 `Assets/Art/Items/item_<物品>.png`（和 `ItemId` 对应，烤好的是 `cooked_<物品>.png`），特殊道具 `special_*.png`；窗口背景 `Assets/Art/Views/view_window_bg.png` + 窗框 `view_window_frame.png`（客人放两层中间），壁炉背景 `view_fireplace_mid.png`。缺的（木炭、蘑菇、茶叶、冰晶）先用色块。清单见 `ART_BIBLE.md` 第 7、11 节。

## 2. Core 的入口（命名空间 `GameJam.Core`）

| 要做的事 | 命令 |
|---|---|
| 添柴 | `new DayCommand(DayAction.Fuel, ItemId.Wood)` / `ItemId.Charcoal` |
| 摇树 | `new DayCommand(DayAction.Shake)` |
| 烤 / 煮茶 | `new DayCommand(DayAction.Cook, ItemId.Fruit)`（`Nut / Mushroom / Fish / Meat / Tea`） |
| 生吃 | `new DayCommand(DayAction.EatRaw, ItemId.Fruit)` |
| 开窗 | `new OpenWindowCommand()` |
| 买 / 卖 | `new TradeCommand(客人, 物品, buying, quantity)`；`quantity` 默认 1，卖东西传 3 / 5 是整批〔2026-12-12 Claude 改〕 |
| 睡下 | `new SleepCommand()` |

- `Check(cmd)` 返回 `CheckResult`：`Ok`（能不能点）、`ReasonKey`（不能点的原因，见第 4 节）、`CostsAction`（true 显示「⏳1」，false 显示「免费」）、`Preview`。**`Check` 不改状态**，悬停时随便调。
- `Execute(cmd)` 真正执行，返回 `ExecResult`：`Check`（同上）和 `Log`（日志键，给小屋日记用）。
- `Session.State`（`GameState`）只读，界面从这里取数显示。

## 3. 显示用到的数

| 显示 | 从哪取 | 注意 |
|---|---|---|
| 体温 | `State.BodyTemperature` | **存的是十分之一度**：550 = 55.0°，显示时除以 10 |
| 室温 / 火 / 行动 / 天 / 冰晶 | `RoomTemperature` / `Fire` / `ActionsRemaining` / `Day` / `Crystals` | 室温、火是整数 |
| 背包 | `State.Inventory[ItemId.Wood]` | |
| 今天会来的普通客人 | `State.TodayOrdinaryGuests` | 清晨就定了，开窗前也能显示（GDD 9.2） |
| 已经进门的客人 | `State.TodayVisitors`；`State.WindowOpened` | 交易只能和这些客人做 |
| 客人资料 | `Session.Config.Guests`（`GuestDef`：`Id`、`Name`、`RequiredTemperature`、`Sells`、`Buys`） | `Sells` 是客人卖给玩家的，`Buys` 是客人收的 |
| 好感 | `State.Affinity[客人]` | 0–1 点 0 心，2–3 一心，4–5 两心，6 三心 |
| 这次来访已买几份 | `State.Purchases.TryGetValue((客人, 物品), out n)`，取不到就是 0 | 买：每样最多 `Config.BuyLimitPerItem`（2）份；卖：最多 `Config.SellLimitPerItem`（5）件，零卖最多 `Config.SellLooseLimit`（2）件〔2026-12-12 Claude 改〕 |
| 一件多少钱 / 一笔多少钱 | `Session.UnitCrystals(客人, 物品, buying)`、`Session.TradeTotal(客人, 物品, buying, 件数)` | 已含首访、3 心、毛利、整批；界面别自己算〔2026-12-12 Claude 新建〕 |
| 客人钱包 | `Session.GuestBudgetRemaining(客人)` / `Session.GuestBudget(客人)`；`Session.IsFirstVisit(客人)` | 名牌上写「身上的冰晶 x / y」「第一次来」〔2026-12-12 Claude 新建〕 |

**预览（`Check(cmd).Preview`）**：
- `Fire` / `RoomTemperature` / `BodyTemperature`：这一步做完之后的值（悬停按钮显示「火 10 → 8」这类）；睡下的预览里这三个是第二天清晨的值。
- `EndsDay` 为 true 时（当天最后一次行动、或睡下），再看 `Night`：`Loss`（夜里降几度）、`MorningRoomTemperature`、`MorningBodyTemperature`、`BodyChange`、`Ending`。按 GDD 15.8 分两段显示，不要混成一个数。
- 开窗：`Check(new OpenWindowCommand()).Preview.Visitors` 就是「现在开窗会来」的客人；第一天锁着时 `Ok` 是 false，但 `Visitors` 照样有，可以先显示出来。`NextGuest / DegreesNeeded / RequiresConfirmation` 是特殊客人用的，T07 才有，现在都是空。
- 交易：`Preview.CrystalChange` 就是这笔的价钱（买为负，卖为正，三心减价已经算好）。**价格按钮上显示这个数，不要自己按表算。**
- 取暖费预览：`Session.HeatingFee(客人, 室温)`。

## 4. 禁用原因 → 显示的字

| ReasonKey | 显示（GDD 第 18 节；没写的按这里） |
|---|---|
| `body.tooCold` | 太冷了，先吃点东西或去睡吧 |
| `fire.out` | 火灭了，先添柴 |
| `fire.full` | 火已经满了 |
| `inventory.missing` | 没有这样东西了 |
| `fireplace.level` | 壁炉还要升级才能做 |
| `window.tutorial` | 外婆的便签：先把屋子烧暖，客人才肯来 |
| `window.open` | 今天已经开过窗了 |
| `trade.absent` | 这位客人不在 |
| `trade.limit` | 这次来访这样东西已经买了 2 份 |
| `trade.funds` | 冰晶不够 |
| `trade.cap` | 一次最多买 2 份〔2026-12-12 Claude 新建〕 |
| `trade.loose` | 零卖最多 2 件；拖着时滚轮选整批（3 件 / 5 件）〔2026-12-12 Claude 新建〕 |
| `trade.sellLimit` | ××这样东西这次收够了〔2026-12-12 Claude 新建〕 |
| `trade.budget` | ××身上的冰晶不够了〔2026-12-12 Claude 新建〕 |
| `trade.unavailable` | 这位客人不卖 / 不收这个 |
| `sapling.missing` / `sapling.exhausted` | 还没有第二棵树 / 今天摇过 3 次了 |
| `day.finished` / `game.finished` | 今天的行动用完了 / 这一局结束了 |
| `food.invalid` / `fuel.invalid` / `recipe.invalid` / `command.unsupported` | 不该出现：按钮本身就不该给这种组合，出现就是界面的 bug |

## 5. 交付（审查按这个看）

- 分支 `codex/T05-ui`（从最新 main 拉；沿用 `codex/` 前缀，AGENTS.md）。
- `docs/TASKS.md` T05 的验收清单逐条打勾；`docs/handoff/T05.md` 写清楚做了什么、怎么试。
- 截图：HUD、窗口画面里的聊天 / 送礼面板、壁炉面板、一次「最后一次行动」的两段预览。〔2026-12-12 Claude 改：交易改在窗台，归 T05a〕
- Console 没有红字；三遍自检（AGENTS.md）。
