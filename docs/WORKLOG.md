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
