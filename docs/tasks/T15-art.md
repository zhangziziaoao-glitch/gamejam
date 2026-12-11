# T15 美术资源：按美术规范出图并导入 Unity

> **给 Codex 的任务说明。** 执行前先读：`docs/art/ART_BIBLE.md`（规格）、`docs/art/PROMPTS.md`（提示词）、`docs/design/GDD.md` 第 2、3、15 章（画面与 UI 设计）。

## 目标
画风要求：**玩家猫和十五位客人必须像同一个画师画的**（`ART_BIBLE.md` 6.1）。第一阶段通过的玩家猫设定图和红狐立绘是之后所有角色图的风格锚点。

做出一套画风统一、机位固定、能直接放进 Unity 的美术资源。画风对标《林间暖巢》的**镜头角度和墨线绘本气质**，但所有角色、构图、UI 都是我们自己的。

## 分支
`codex/T15-art`。可以分多次提交，每完成一个阶段提交一次。

## 执行步骤

### 阶段 1：风格样张（完成后停下，等人工确认）
1. 用 `PROMPTS.md` 生成以下 6 张：
   - **玩家猫设定图** `player_cat_sheet`（通过后存到 `docs/art/characters/player_cat_sheet.jpg`）
   - 主视角房间 `room_bg`（机位 A）
   - 客人 `guest_redfox`（把 `docs/art/characters/guest_redfox_sheet.jpg` 作为参考图传入）
   - 图标 `item_wood`、`item_fruit`、`special_lampoil`
2. 每张生成 2–4 个候选，选出最符合 `ART_BIBLE.md` 第 12 节验收清单的一张。
3. 把候选图放到 `Art_Source/T15-stage1/`，把选中的图放到 `Assets/Art/` 对应目录。
4. 写交接说明 `docs/handoff/T15.md`：用了哪个模型、完整的提示词、种子（如果有），以及选中的理由。
5. 把 `docs/TASKS.md` 里 T15 的状态改成 `待审查`，**然后停下**。等 Claude 审查、人工确认画风之后再继续。

### 阶段 2：批量出图
用阶段 1 通过的图作为风格参考（如果模型支持参考图），按顺序生成：
1. 主视角的遮挡件：`room_fg_table`、`room_fg_stools`、`room_fg_bed`、`room_fg_wall`
2. 窗口第一视角：`view_window_bg`、`view_window_frame`
3. 壁炉第一视角：`view_fireplace_out`、`view_fireplace_mid`、`view_fireplace_high`
4. 其余 14 位客人（每位都带上自己的设定图 + 两张风格锚点做参考；猞猁是备用角色，不出图）
5. 其余图标（9 种物品里剩下的 + 9 种特殊道具里剩下的）
6. UI 组件
7. 玩家猫精灵（按 `ART_BIBLE.md` 6.4 动画表：待机、走路、摇树、交互、睡觉；带上 `player_cat_sheet.jpg` 做参考）
8. 炉火逐帧（弱 / 稳 / 烈 × 8 帧）

### 阶段 3：导入 Unity
- 按 `ART_BIBLE.md` 第 10 节设置导入参数（建议写一个 `AssetPostprocessor` 按文件夹自动设置，放在 `Assets/Scripts/Editor/`）。
- 在 `Main.unity` 里把主视角拼起来：背景、遮挡件（底边锚点，按 Y 轴排序）、Polygon Collider 2D、两盏 2D 点光源（炉火、马灯）、一个全局光。
- 做一个调试开关：拖动「火 0–12」，炉火光的强度、半径和全局光的冷暖跟着变（ART_BIBLE 第 9 节）。

## 如果你不能直接生成图片
- 不要用别的方式凑图片（比如网上下载、截别的游戏的图）。
- 完成阶段 3 的工程部分，用色块占位图代替（尺寸、锚点、文件名和正式图一致），这样之后直接替换文件就行。
- 在交接说明里写清楚：哪些图需要人工用 `PROMPTS.md` 去出。

## 验收标准
- [ ] 每张图都通过 `ART_BIBLE.md` 第 12 节的清单，特别是**没有水印和文字**
- [ ] 文件名、尺寸、锚点和规范一致
- [ ] 客人的造型、服装、配色、比例和 `docs/art/characters/` 里的设定图一致
- [ ] 所有资源连同 `.meta` 一起提交；源文件和候选图只放在 `Art_Source/`
- [ ] 在 Unity 里打开 `Main.unity`，主视角能看到完整的房间，暖光斑位置正确，拖动火势调试开关有效
- [ ] `docs/handoff/T15.md` 记录了每张图的提示词
