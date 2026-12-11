# 技术方案（Unity）

## 目标
1. **规则与表现分离**：所有玩法规则写在不依赖 Unity 的纯 C# 层，便于审查和单元测试，也能在 Unity 之外用 `dotnet test` 跑测试（Claude 的环境里没有 Unity，靠这一点验证逻辑）。
2. **数值全部可配**：策划案第三章的每个数字都是配置项，调平衡不用改代码。
3. **每个按钮都能说出为什么禁用**（策划案 6.9）：规则层对每个动作返回「能不能做 + 原因 + 结果预览」。

## 工程
- Unity：**6000.0.64f1**（Unity 6 LTS，团队统一，不要升级或降级），**2D (URP) 模板**，参考分辨率 1920×1080，横屏。
- 输入：只有鼠标点击 / 触屏点击。

## 目录与程序集
```
Assets/
  Scripts/
    Core/        GameJam.Core.asmdef   ← 纯 C#，noEngineReferences = true，禁止 using UnityEngine
      Config/    GameConfig、GuestDef、ItemId 等数值与静态数据（默认值 = 策划案第三章）
      State/     GameState、Inventory、GuestState（可序列化）
      Rules/     各系统：Fire、Tree、Cooking、Night、Visitors、Trade、Affinity、Upgrades、ColdWave、Items
      GameSession.cs   对外唯一入口
    Game/        GameJam.Game.asmdef   ← MonoBehaviour：GameController、SaveService、配置加载
    UI/          GameJam.UI.asmdef     ← 面板、HUD、日记、结局
  Tests/
    EditMode/    GameJam.Core.Tests.asmdef
  Data/          GameConfig.asset（ScriptableObject，包一层 GameConfig）
  Scenes/ Prefabs/ Art/ Audio/
tools/
  CoreTests/     dotnet 测试项目，直接编译 Assets/Scripts/Core/**/*.cs 和 Assets/Tests/EditMode/**/*.cs
```

## 核心设计
- **命令模式**：玩家的每个操作都是一个命令（`AddFuel(Wood)`、`ShakeTree`、`Cook(Fish)`、`EatRaw(Fruit)`、`OpenWindow`、`Trade(...)`、`Upgrade(Fireplace)`、`Sleep` ……）。
  - `GameSession.Check(cmd)` → `CheckResult { bool ok; string reasonKey; Preview preview; }`，UI 用它决定按钮是否可点、显示消耗与结果预览。
  - `GameSession.Execute(cmd)` → `ExecResult { List<LogEntry> log; }`，同时写入当天的日记。
  - 规则只在 Core 里改状态；UI 只读 `GameState`，并订阅 `GameSession.StateChanged` 事件。
- **随机数**：自写一个可序列化的 `GameRandom`（如 xorshift），种子和当前状态都存进存档（读档后结果不变，见 GDD 10.3）。**不要用 `UnityEngine.Random` 或 `System.Random`**（后者没法序列化）。
- **寒潮**：开局一次性生成整局的寒潮日程（见 GDD 11.1）。
- **体温存储**：策划案里有 +2.5、+1.5 这样的半整数，体温在内部存为 `int` 的「十分之一度」（55° = 550），显示时取整或保留 1 位小数。不要用 float 比较阈值。
- **夜间结算**：严格按策划案 2.8 的 7 步顺序实现，每一步写一条日志，供「小屋日记」显示。
- **存档**：`GameState` → JSON（Unity 层用 `JsonUtility` 或 Newtonsoft），存到 `Application.persistentDataPath/save.json`，单档位。
- **文案**：客人名字、台词、按钮原因等文本放在数据里（`reasonKey` → 中文文本表），不硬编码在规则代码中。

## 测试要求
- 每个 Core 任务都要附 EditMode 测试，至少覆盖：正常路径、边界值（火 1/2、室温 39/40、上限 12/100）、禁用原因。
- 策划案 4.4 第一天教程的 6 步作为一个端到端测试。
- **结果预览必须由 `Check` 算出**（GDD 15.8）：测试要断言「`Check` 给出的预览」与「`Execute` 之后的真实状态」完全一致。
