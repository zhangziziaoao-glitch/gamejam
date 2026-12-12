# T06a 存档（Codex）〔2026-12-12 Claude 新建〕

> T06 拆成两半：**T06a 存档**现在就能做，不碰界面；**T06b 流程画面**（标题、外婆的开场信、夜间日记、结局画面、白天退出提示）等 T05 合并后再做。

- **分支**：从最新 `main` 拉 `codex/T06-save`。
- **依据**：GDD 10.3（存档与读档）、`docs/design/ARCHITECTURE.md`「存档」「随机数」两条。
- **不要碰**（别人正在改，碰了合并会打架）：`Assets/Scripts/Game/GameController.cs` 和 `Assets/Scripts/UI/`（DSH 的 T05，在 `codex/T05-ui`）、`Greybox*.cs`、`RoomHotspots.cs`、`WindowSill.cs`、`SpriteAnimator.cs`、`Assets/Editor/GreyboxSceneBuilder.cs`、所有场景（Claude 的 T05a，在 `claude/T05a-room`）。〔2026-12-12 Claude 改：加 WindowSill.cs〕

## 要做的

1. **Core：`SaveData`**（`Assets/Scripts/Core/`，`GameJam.Core` 程序集，不引用 Unity）
   - 一个只有 **public 字段** 的 `[Serializable]` 类，Unity 的 `JsonUtility` 能直接存：不用属性、字典、可空类型、元组。
   - 现在 `GameState` 里的东西**全部**要存：天数、行动、体温、室温、火、冰晶、背包、设施等级、好感、`Purchases`、`BudgetSpent`（客人今天花掉的冰晶）、`MetGuests`（来过的客人，首访便宜看它）〔2026-12-12 Claude 改：交易规则新加的两个，漏存的话读档后钱包复原、首访便宜重来〕、今天的来客和已抽好的两位普通客人、开没开窗、`RandomState`、`GuestRandomState`、`LastTreeShakeEmpty`（摇树保底）、`MealsCookedToday`、`TutorialStep`、结局、寒潮加成、帮忙 / 事件 / 灯油是否用过、树苗和次数。
     - 字典改成条目数组，例如 `{ guest, value }`；`Purchases` 的元组键改成 `{ guest, item, count }`；`MetGuests` 存成客人数组。〔2026-12-12 Claude 改〕
     - 可空的 `Sapling` 改成 `hasSapling` + `sapling` 两个字段。
   - 加 `version = 1`。读到更高的版本就拒绝，原因键 `save.version`，不要崩。
   - `SaveData.From(GameState)`；读档走现有的 `GameSession.Restore`，需要的话加一个接 `SaveData` 的重载。
2. **Core 测试**（`tools/CoreTests/`，加 `SaveTests.cs`）
   - **往返**：存了再读，所有字段一样（逐字段比，或比两次序列化的结果）。
   - **读档不能刷结果**（GDD 10.3 的重点）：同一局分别在「清晨」「摇树后」「开窗后」三个时间点存档。原局和读回来的那局执行同一串命令（含摇树、开窗、交易、睡下），每一步的状态都要完全一样，连摇树掉落和客人都一样。
   - 保底：上一次摇树空手时存档，读回来下一次一定不空手。
3. **Game：`SaveService`**（`Assets/Scripts/Game/SaveService.cs`，普通 C# 静态类就行）
   - 单档位，路径 `Application.persistentDataPath/save.json`，用 `JsonUtility`。
   - 接口：`HasSave`、`Save(GameSession)`、`TryLoad(out GameSession session, out string reasonKey)`、`Delete()`。
   - 写入要原子：先写 `save.json.tmp` 再替换。文件坏了，`TryLoad` 返回 false、原因键 `save.corrupt`，不崩。
   - 加一个 EditMode 测试：`JsonUtility` 存了再读，和 Core 测试的往返结果一致。〔2026-12-12 Claude 改：换目录〕
     - **不要放进 `Assets/Tests/EditMode/`**：`tools/CoreTests` 会用 dotnet 编译那个目录里所有 `.cs`，那里没有 Unity，用了 `JsonUtility` 的测试会让 Core 测试编不过。
     - 放到新目录 `Assets/Tests/EditModeGame/`，配一个新的 `GameJam.Game.Tests.asmdef`：照抄 `Assets/Tests/EditMode/GameJam.Core.Tests.asmdef`，名字改掉，`references` 里多加 `GameJam.Game`。
     - 这条只能在 Unity 里跑：交给沃克巴蒂在编辑器的 Test Runner 里跑一次，`.meta` 也由编辑器生成，不要手写。

## 不在这次做

- 床铺「只存档」、睡下自动存档的**按钮和调用**：`GameController` 在 T05 分支上。两边合并后，由 Claude 或 DSH 接一行：只存档 → `SaveService.Save`；睡下 → `Execute(SleepCommand)` 成功后 `SaveService.Save`。
- 标题界面的「继续」、白天退出提示：T06b。

## 交付

- 推送 `codex/T06-save`。
- `docs/handoff/T06.md`：做了什么、怎么跑测试、测试输出原文、**自检记录**（`AGENTS.md` 三遍），以及已知问题。
- `docs/WORKLOG.md` 最上面加一条。
