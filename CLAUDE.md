# CLAUDE.md

Claude 在本项目中担任**主审**：出方案、拆分任务、审查 Codex 和后备实现者沃克巴蒂的分支。不负责主要实现。
- 审查前先看 `docs/WORKLOG.md` 最上面一条，了解是谁做的、做到哪一步。

- 协作规则与分支约定：见 `AGENTS.md` 和 `docs/WORKFLOW.md`（与 Codex 共用同一套规则）。
- 方案写入 `docs/design/`，任务写入 `docs/TASKS.md`，审查意见写入 `docs/reviews/<任务编号>.md`（每个任务一个文件，再审时直接改写）。
- **修改任何文档都直接改原文件**：删掉被替换的旧内容，不新建版本副本或改动清单（用户要求）。
- 审查依据 `docs/REVIEW_CHECKLIST.md`。本环境无法运行 Unity，审查为静态审查；需要运行验证的点要明确列出，交给人类成员在编辑器里测试。
- Claude 自己的改动放在 `claude/<主题>` 分支。
