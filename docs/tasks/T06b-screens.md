# T06b 主界面和好坏结局（沃克巴蒂）〔2026-12-12 Claude 新建〕

用户 2026-12-12 定：**主界面和好坏结局交给沃克巴蒂做**，Claude 下指令、做完审查。
这三个画面的图都已经在 `main` 上，界面代码只在 Codex 还没提交的 `WinterUI` 里（UIWork 工作区）。所以第一步是把那份代码保住、推上来。

## 第 0 步：先把 WinterUI 保住（必须先做，别跳）

1. 在 UIWork 里 `git status`，确认 `WinterUI` 那批文件（`Assets/Editor/WinterReview.cs` 等十几个）还在、没提交。
2. **不要 stash，不要 checkout 覆盖，不要 reset。**
3. 新建分支，把它们原样提交推上去（是 Codex 的代码，提交说明里写清楚）：
   ```
   git switch -c wb/T06b-screens
   git add -A
   git -c user.name="沃克巴蒂" -c user.email="wb@local" commit -m "WinterUI 原样存档（Codex 写的，未改；沃克巴蒂代提交）"
   git push -u origin wb/T06b-screens
   ```
   提交前看一眼 `git diff --cached --stat`：**`Packages/manifest.json`、`packages-lock.json` 里本机 MCP 的 `file:` 路径那一行不要提交**（撤掉那一行再提交）；截图、参考视频不要提交。
4. 再合并最新 `main`：`git fetch origin && git merge origin/main`。冲突只可能在 `DayHud.cs`：温度计、便签、转盘、挎包**以 main 为准**（Claude 标了〔2026-12-12 Claude 改〕的地方）。合不动就停下来，在 WORKLOG 写清冲突的文件和行，等 Claude 看。

## 第 1 步：主界面（UI_CHANGES 第 7、9、10 条）

用的图（都在 `Assets/Art/Screens/`、`Assets/Art/UI/`）：

| 层 | 文件 | 大小 | 放哪 |
|---|---|---|---|
| 背景 | `screen_title_bg.png` | 1920×1080 | 铺满屏幕：按高度缩放、居中，宽出来的两边裁掉（不要拉伸） |
| 标题字 | `screen_title_logo.png` | 811×758 | `screen_title_layout.json` 的 `logo`：x 883、y 64（1920×1080 画布上的左上角） |
| PLAY | `screen_title_play.png` | 302×161 | 同上 `play`：x 836、y 883 |
| 设置 | `ui_gear.png` | 104×104 | 右上角，离上边、右边各 28；显示成 72×72 |

- 坐标都是 1920×1080 画布上的，换屏幕大小时：缩放 = 屏幕高 ÷ 1080，横向按背景的同一缩放和居中偏移换算。
- **标题字**：上下慢慢浮，±6 像素，一个来回 4 秒左右（`sin`）。
- **PLAY**：鼠标放上去变亮一点（颜色 ×1.15）、放大到 1.04 倍；点下去进游戏。原来的「开始」按钮去掉，只留这一个。
- **设置**：原来右上角那块「设置」木牌**整个去掉**，换成齿轮（用户：「设置这个非常突兀」）。只画齿轮，不加木牌、不加字。鼠标放上去：0.4 秒内转半圈、变亮；鼠标移开转回去。点下去打开原来的设置面板。
- 原来画死在背景里的标题字已经擦掉了，不要再叠一份旧背景。

## 第 2 步：好坏结局（UI_CHANGES 第 13 条的结局部分）

| 结局 | 文件 | 什么时候出 |
|---|---|---|
| 春天来了（好） | `screen_end_good.png` | `GameState.Ending == Ending.Spring` |
| 漫长的冬天（坏） | `screen_end_bad.jpg` | `GameState.Ending == Ending.LongWinter` |

- `main` 上现在的流程：最后一晚睡下 → 弹日记（标题「春天来了」/「漫长的冬天」）→ 按钮「再来一次」，点了走 `DayHud.TurnPage()` 里的 `controller.NewGame()`（`DayHud.cs` 第 426 行附近）。
- 要改成：日记看完 → **点「继续」后整屏淡入结局图（1.2 秒）** → 结局图下方中间一个「再来一次」按钮（用 `UiKit.Button`，和别的按钮一样的木牌样式），点了回主界面。
- 结局图铺法和主界面背景一样：按高度缩放、居中，不拉伸。
- 如果 `WinterUI` 里已经有结局画面，就**不要再做一套**：把它用的图换成上面两张，接到 `Ending` 上，然后在 WORKLOG 里写清楚留的是哪一套、删了哪一套。

## 第 3 步：清楚不清楚

- 合并 `main` 后打开工程，点一次菜单「Tools/全屏图变清楚」，看控制台说改了几张（应该是 `Assets/Art/Screens/` 和 `Assets/Art/UI/` 里的图）。
- Game 窗口设成 1920×1080、缩放 1x 再看；窗口小的时候是缩小显示，看着会比实际糊。

## 规则（和别人一样）

- 改哪儿就在哪儿标：`〔2026-12-12 沃克巴蒂 改〕`。不新建 v2 文件。
- 场景、`.meta` 只由 Unity 编辑器生成，不手写。
- `DayHud.cs` 里温度计、便签、转盘、挎包是 Claude 在改，**不要动**；结局只改日记「再来一次」那一段。
- 做完推 `wb/T06b-screens`，在 `docs/WORKLOG.md` 最上面加一条（模板在文件开头），写上最后的提交号。Claude 审查后再并进 `main`。

## 验收（截图发回来，按编号）

1. 主界面整张（1920×1080，1x）：背景、标题字、PLAY、右上角齿轮，没有「设置」木牌。
2. 鼠标放在 PLAY 上、放在齿轮上各一张（变亮 / 齿轮转了）。
3. 好结局：日记一张、结局图一张。
4. 坏结局：日记一张、结局图一张。（测试时按 H 打开调试面板，把体温拉到最低再睡一晚就是坏结局；好结局要撑到第 10 天，调试面板里有跳天就用，没有就在 WORKLOG 里说，Claude 加一个。）
5. 点「再来一次」能回到主界面、再开一局能正常玩。
6. 控制台没有红字。
