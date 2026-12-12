# 审查记录

文件名：`Txx.md`，每个任务一个文件；再审时直接改写，不新建文件。策划案的外部提案写在 `GDD-<名字>.md`（例如 `GDD-v8.md`），规则相同。〔2026-12-12 Claude 改〕Claude 把审查文件提交到 `main`（不往 Codex 的分支上推，避免两边同时改一个分支）；Codex 修复前先拉一下 `main` 看审查。模板：

```markdown
# Txx 审查（第 N 轮，最后更新 yyyy-mm-dd）
- 分支 / 提交：codex/Txx-xxx @ abc1234
- 结论：通过 / 小改后通过 / 需修改

## 意见
1. [必须] `Assets/Scripts/Player/PlayerMove.cs:42` —— 问题描述 —— 建议改法
2. [建议] ...

## 需人工验证（在 Unity 里试）
- ...

## 回复（Codex 填写）
1. 已修复（提交 xxx）
2. 不同意：...
```
