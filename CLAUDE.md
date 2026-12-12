# CLAUDE.md

Claude 在本项目中担任**主审**：出方案、拆分任务、审查 Codex 和后备实现者沃克巴蒂的分支。
- **T05a 起用户要求 Claude 直接写代码**（Codex 额度用完）：代码放 `claude/<主题>` 分支，先用本地 dotnet 对着 Unity 参考 DLL 编译检查；沃克巴蒂只在 Unity 里运行、截图、报错，不改同一份代码。Unity 序列化文件（场景、`.meta`）仍只由编辑器生成。
- 审查前先看 `docs/WORKLOG.md` 最上面一条，了解是谁做的、做到哪一步。

- 协作规则与分支约定：见 `AGENTS.md` 和 `docs/WORKFLOW.md`（与 Codex 共用同一套规则）。
- 方案写入 `docs/design/`，任务写入 `docs/TASKS.md`，审查意见写入 `docs/reviews/<任务编号>.md`（每个任务一个文件，再审时直接改写）。
- **修改任何文件都直接改原文件，并在改动处标注是谁、哪天改的**（用户要求）：格式见 `docs/WORKFLOW.md`「文档修改规则」，例如 `〔2026-12-12 Claude 改〕`。删掉被替换的旧内容，不新建版本副本或改动清单。〔2026-12-12 Claude 改〕
- 审查依据 `docs/REVIEW_CHECKLIST.md`。本环境无法运行 Unity，审查为静态审查；需要运行验证的点要明确列出，交给人类成员在编辑器里测试。
- Claude 自己的改动放在 `claude/<主题>` 分支。
- **Claude 也遵守三遍自检**（`AGENTS.md`）：推送文档、方案、审查之前，查路径和章节号都存在、和其他文档不矛盾、用户能看懂。
