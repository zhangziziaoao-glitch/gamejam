# AGENTS.md — 给 Codex、沃克巴蒂（以及其他编码代理）的协作规则

本仓库是一个 Game Jam 参赛项目，引擎为 **Unity**。两位 AI 协作：

| 角色 | 负责 |
|---|---|
| **Codex** | 实现（主）：写 C# 脚本、搭场景/预制体、出图、修复审查问题 |
| **沃克巴蒂** | 实现（后备）：Codex 额度不足时接手 Codex 的工作，规则和 Codex 完全相同 |
| **Claude** | 主审：出方案与任务拆分、提建议、审查代码 |
| **人类成员** | 最终决策，在两者之间转达，在 Unity 编辑器里实际运行测试 |

开始任何工作前，先读：
0. `docs/WORKLOG.md` —— 工作日志，**最上面一条**就是上一位实现者停在哪里、下一步做什么
1. `docs/WORKFLOW.md` —— 分支与审查流程（必须遵守）
2. `docs/TASKS.md` —— 当前任务板，只做分配给你的任务
3. `docs/design/` —— 游戏设计方案；`docs/art/` —— 美术规范与出图提示词；`docs/tasks/` —— 单个任务的详细说明
4. `docs/reviews/` —— 针对你分支的审查意见

## 硬性规则
- **每次工作结束前，在 `docs/WORKLOG.md` 最上面加一条日志**（模板见该文件），提交并推送。额度快用完时，优先写日志再停。这是 Codex 和沃克巴蒂之间交接的唯一依据。
- 沃克巴蒂接手时，沿用同一个分支和任务编号继续做，不另开平行分支；分支名前缀仍用 `codex/`。
- **不要直接提交到 `main`。** 每个任务一个分支：`codex/<任务编号>-<简短名>`，例如 `codex/T03-player-move`。
- 一个分支只做一个任务；提交信息写清楚做了什么。
- 完成后在 `docs/TASKS.md` 中把任务状态改为 `待审查`，并在分支里附上 `docs/handoff/<任务编号>.md`（模板见 `docs/WORKFLOW.md`）。
- 收到审查意见后，在**同一分支**上修复，并在审查文件末尾逐条回复（已修复 / 不同意 + 理由）。
- 不要修改 `docs/design/`、`docs/art/` 和 `docs/reviews/` 中他人写的内容（回复区除外）；对方案有异议写进 handoff 文件。
- **修改文档时直接改原文件**，删掉被替换的旧内容；不要新建「v2」「修订版」之类的副本（见 `docs/WORKFLOW.md`）。

## Unity 约定
- **Unity 的 `.unity`、`.prefab`、`.asset`、`.meta` 文件必须由编辑器生成**（在本机通过 `unityMCP` 操作编辑器），不准手写。连不上编辑器时停下，在交接说明里报告，不要绕过。
- Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准，不要随意升级。
- Project Settings → Editor：**Asset Serialization = Force Text**，**Version Control = Visible Meta Files**。
- 每个资源都必须连同 `.meta` 文件一起提交；删除资源时也要删除对应 `.meta`。
- 代码放在 `Assets/Scripts/`，按功能分文件夹；命名空间 `GameJam.<模块>`。
- 不要提交 `Library/`、`Temp/`、`Logs/`、`UserSettings/`、构建产物（已在 `.gitignore` 中）。
- 编码规范见 `docs/REVIEW_CHECKLIST.md`，审查时按这份清单检查。
