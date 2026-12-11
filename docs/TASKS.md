# 任务板

> 游戏方案确定后，由 Claude 在此拆分任务。

| 编号 | 任务 | 负责人 | 状态 | 分支 | 验收标准 |
|---|---|---|---|---|---|
| T00 | 创建 Unity 工程（见下） | Codex | 待开始 | `codex/T00-project-setup` | 见下 |

## T00 创建 Unity 工程
- 用 Unity LTS 版本，在仓库根目录创建工程（`Assets/`、`Packages/`、`ProjectSettings/` 位于根目录）。
- 2D 还是 3D 模板：等游戏方案确定后再定；**方案确定前不要开始 T00**。
- 设置 Asset Serialization = Force Text、Version Control = Visible Meta Files。
- 建立目录：`Assets/Scripts/`、`Assets/Scenes/`、`Assets/Prefabs/`、`Assets/Art/`、`Assets/Audio/`。
- 一个空的 `Assets/Scenes/Main.unity`，加入 Build Settings。
- 验收：`Library/` 等目录没有被提交；所有资源都有 `.meta`；`ProjectVersion.txt` 已提交。
