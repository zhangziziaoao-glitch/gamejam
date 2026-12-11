# T00 手动操作清单（人类成员在 Unity 里点）

> 适用：Unity **6000.0.64f1**，工程 `D:\Unity\Projects\gamejam`，分支 `codex/T00-unity-init`。
> 目标：满足 `docs/reviews/T00.md` 的全部 [必须] 项。每一步做完打勾；遇到报错，把 Console 的原文发出来。
> 约 15 分钟。

## 0. 准备
- [ ] 用 Git 切到 `codex/T00-unity-init` 分支，先拉一下最新代码：`git checkout codex/T00-unity-init`、`git pull`
- [ ] 用 Unity Hub 以 **6000.0.64f1** 打开工程

## 1. 装包
Window → Package Manager → 左上角 **+** → **Add package by name…**，逐个输入（版本留空）：
- [ ] `com.unity.render-pipelines.universal`
- [ ] `com.unity.2d.sprite`
- [ ] `com.unity.ugui`
- [ ] `com.unity.inputsystem` → 弹窗问是否启用新输入系统并重启，选 **Yes**
- [ ] `com.unity.test-framework`

**MCP 插件**：在 Package Manager 里找到 MCP For Unity，**Remove**；然后 **+ → Add package from git URL…**，填插件 README 里给的 Git 地址（一般是 `https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity`）。目的：`Packages/manifest.json` 里不能出现 `file:D:/...` 这种本机路径。
- [ ] 装完后打开 `Packages/manifest.json` 确认没有 `file:` 开头的依赖

## 2. 输入设置
- [ ] Edit → Project Settings → Player → Other Settings → **Active Input Handling = Both**（会提示重启，确认）

## 3. URP 2D 渲染管线
- [ ] Project 窗口新建文件夹 `Assets/Settings`
- [ ] 在 `Assets/Settings` 里右键 → Create → Rendering → **URP Asset (with 2D Renderer)**，命名 `URP_2D`（会同时生成 `URP_2D_Renderer`）
- [ ] Edit → Project Settings → **Graphics** → Default Render Pipeline 选 `URP_2D`
- [ ] Project Settings → **Quality** → 每个等级的 Render Pipeline Asset 留空（跟随默认）或都选 `URP_2D`
- [ ] 选中 `URP_2D_Renderer`，在 Inspector 里：**Transparency Sort Mode = Custom Axis**，**Transparency Sort Axis = (0, 1, 0)**

> 用 2D Renderer 时，透明排序在 Renderer 资源上设置；Graphics 设置里的同名选项不生效，不用管。

## 4. Sorting Layers
- [ ] Edit → Project Settings → Tags and Layers → Sorting Layers，在 `Default` 后面按顺序添加：
  `Background`、`Floor`、`Props`、`Characters`、`Foreground`、`FX`、`UI`

## 5. 重建 Main 场景
现在的 `Main.unity` 是手写的，没有相机，要用编辑器重建。
- [ ] File → New Scene → 选 **Basic 2D (URP)**（或 Empty 后手动加相机）→ Create
- [ ] 选中 Main Camera：Projection = **Orthographic**，Size = **5.4**；Environment → Background Type = Solid Color，颜色 `#2E2F48`
- [ ] File → Save As → 覆盖 `Assets/Scenes/Main.unity`
- [ ] File → **Build Profiles** → Scene List → **Add Open Scenes**，确认 `Scenes/Main` 已勾选

## 6. 测试程序集
- [ ] 用文本编辑器把 `Assets/Tests/EditMode/GameJam.Core.Tests.asmdef` 整个替换成：

```json
{
  "name": "GameJam.Core.Tests",
  "rootNamespace": "GameJam.Tests",
  "references": ["GameJam.Core", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
  "includePlatforms": ["Editor"],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": ["nunit.framework.dll"],
  "autoReferenced": false,
  "defineConstraints": ["UNITY_INCLUDE_TESTS"],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] 在同一目录新建 `SmokeTest.cs`：

```csharp
using NUnit.Framework;

namespace GameJam.Tests
{
    public class SmokeTest
    {
        [Test]
        public void TestAssemblyCompiles() => Assert.Pass();
    }
}
```

- [ ] Window → General → **Test Runner** → EditMode → Run All，`SmokeTest` 显示绿色

## 7. 检查并提交
- [ ] Console 里没有红字
- [ ] File → Save Project（确保设置都写进磁盘）
- [ ] `git status` 里应该能看到：`Packages/manifest.json`、`Packages/packages-lock.json`、`ProjectSettings/` 下的多个 `.asset`、`Assets/` 下的 `.meta`、`Assets/Settings/`；**不应该**出现 `Library/`、`Temp/`、`Logs/`、`UserSettings/`
- [ ] 提交并推送：`git add -A`、`git commit -m "T00: editor-generated project setup"`、`git push`
- [ ] 把 `docs/TASKS.md` 里 T00 的状态改成 `待审查`，一起提交推送

## 8. 交接说明
在 `docs/handoff/T00.md` 里补上（可以直接贴截图或数值）：包和版本（看 `packages-lock.json`）、URP Asset 和 Renderer 路径、Build Profiles 里的场景、Sorting Layers、Transparency Sort 的值、Active Input Handling、Test Runner 结果。然后告诉 Claude 来审查。

## 9. 本地 Codex 接 Unity（T05 之前做完即可，不卡 T00）
T05（搭场景和界面）和 T15 第三阶段（导入美术）需要 Codex 直接操作编辑器。在那之前：
- [ ] 在这台电脑上用**本地版** Codex（命令行或编辑器插件）打开 `D:\Unity\Projects\gamejam`，不要用云端环境（云端访问不到本机的 `127.0.0.1:8080`）
- [ ] 本地 Codex 的配置里有 `unityMCP`（`http://127.0.0.1:8080/mcp`）
- [ ] 解决 Windows 报错 1920：Codex 的沙箱用了受限账户，读不到 `D:\` 下的工程。按 Codex 文档给这个目录授权，或对这个项目放宽沙箱
- [ ] 验证：让 Codex 通过 `unityMCP` 回读当前工程路径和编辑器版本
