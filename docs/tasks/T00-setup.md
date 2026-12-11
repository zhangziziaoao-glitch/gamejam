# T00 执行说明（Codex 通过 unityMCP 在本机编辑器里完成）

> 适用：Unity **6000.0.64f1**，工程 `D:\Unity\Projects\gamejam`，分支 `codex/T00-unity-init`。
> 目标：满足 `docs/reviews/T00.md` 的全部 [必须] 项。
> **所有 Unity 设置都必须在编辑器里完成（通过 `unityMCP` 调编辑器 API 或菜单），提交编辑器生成的文件。不准手写 `.unity`、`.asset`、`.meta` 等 Unity 文件。** asmdef（JSON）和 `.cs` 可以直接写。
> 每一步做完，用 `unityMCP` 回读结果作为证据，记进交接说明。

## 0. 前置检查（不通过就停下）
- [ ] 本会话是在这台电脑上运行的**本地** Codex，不是云端环境（云端访问不到本机的 `127.0.0.1:8080`）
- [ ] 能调用 `unityMCP`：回读当前工程路径和编辑器版本，必须是 `D:\Unity\Projects\gamejam` 和 `6000.0.64f1`
- [ ] 能读写 `D:\Unity\Projects\gamejam`（没有 Windows 报错 1920）
- [ ] `git checkout codex/T00-unity-init`、`git pull`，再 `git fetch origin main` 并读 `origin/main` 上的 `docs/reviews/T00.md`

**任何一项不通过：不要继续，也不要改用手写文件绕过。** 把报错原文写进 `docs/handoff/T00.md` 的「已知问题」，推送后告诉人类成员。常见原因：
- `unknown MCP server 'unityMCP'`：当前会话没加载本机配置里的 `mcp_servers.unityMCP`（地址 `http://127.0.0.1:8080/mcp`），或者跑在云端环境。
- 报错 1920：Codex 的 Windows 沙箱用受限账户运行命令，读不到 `D:\` 下的工程。需要人类成员按 Codex 文档给这个目录授权，或对这个项目放宽沙箱。
- Unity 里 MCP For Unity 面板没有显示 Connected。

## 1. 装包
用 `UnityEditor.PackageManager.Client.Add`（不指定版本）逐个安装，等价于 Package Manager 里的 Add package by name：
- [ ] `com.unity.render-pipelines.universal`
- [ ] `com.unity.2d.sprite`
- [ ] `com.unity.ugui`
- [ ] `com.unity.inputsystem`（如果编辑器要求重启，重启后重新确认 `unityMCP` 已连上再继续）
- [ ] `com.unity.test-framework`

**MCP 插件**：`Packages/manifest.json` 里不能出现 `file:D:/...` 这种本机路径。改成插件 README 给的 Git 地址（一般是 `https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity`）。**注意：你正通过这个插件操作编辑器，替换时连接会断。** 建议放在最后一步做：先提交其他所有改动，再改这一行并让编辑器重新解析；连接恢复后回读确认。如果替换后连不上，把这一行恢复成原样但**不要提交这一行**，在交接说明里写明，由人类成员处理。
- [ ] 最终提交的 `Packages/manifest.json` 里没有 `file:` 开头的依赖

## 2. 输入设置
- [ ] Player Settings → **Active Input Handling = Both**（可能需要重启编辑器；重启后重新确认 `unityMCP` 已连上）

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
- [ ] 把 `Assets/Tests/EditMode/GameJam.Core.Tests.asmdef` 整个替换成：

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

- [ ] 通过 Test Runner（EditMode）运行全部测试，`SmokeTest` 通过；把运行结果记进交接说明

## 7. 检查并提交
- [ ] 通过 `unityMCP` 读 Console，没有错误
- [ ] File → Save Project（确保设置都写进磁盘）
- [ ] `git status` 里应该能看到：`Packages/manifest.json`、`Packages/packages-lock.json`、`ProjectSettings/` 下的多个 `.asset`、`Assets/` 下的 `.meta`、`Assets/Settings/`；**不应该**出现 `Library/`、`Temp/`、`Logs/`、`UserSettings/`
- [ ] 提交并推送：`git add -A`、`git commit -m "T00: editor-generated project setup"`、`git push`
- [ ] 推送后从 GitHub 回读分支，确认上面这些文件真的在远端
- [ ] 在 `docs/reviews/T00.md` 的「回复」一节逐条回复（这个文件在 `main` 上，回复写在你的分支里即可，合并时一起进 `main`）
- [ ] 把 `docs/TASKS.md` 里 T00 的状态改成 `待审查`，一起提交推送

## 8. 交接说明
在 `docs/handoff/T00.md` 里写**证据**（`unityMCP` 的返回值或文件里的实际值），不能只写「已完成」：包和版本（看 `packages-lock.json`）、URP Asset 和 Renderer 路径、Build Profiles 里的场景、Sorting Layers、Transparency Sort 的值、Active Input Handling、Test Runner 结果、MCP 插件那一行的处理结果。然后告诉人类成员：可以让 Claude 审查了。
