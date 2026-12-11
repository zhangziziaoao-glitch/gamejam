# 审查清单（Unity / C#）

## 正确性
- [ ] 实现符合任务的验收标准，没有遗漏
- [ ] 空引用：`GetComponent`、`Find`、序列化字段为空时有检查，或在 `Awake` 中报错提示
- [ ] 物理逻辑写在 `FixedUpdate`，输入读取在 `Update`；移动乘了 `Time.deltaTime` / `fixedDeltaTime`
- [ ] 协程、事件订阅在 `OnDisable` / `OnDestroy` 中正确停止和取消订阅
- [ ] 场景切换、重开游戏后状态被正确重置（静态变量、单例）
- [ ] 不依赖帧率的逻辑（暂停时 `Time.timeScale = 0` 也正常）

## 性能（Game Jam 级别，只抓明显问题）
- [ ] `Update` 里没有 `GetComponent`、`Find`、`FindObjectOfType`、字符串拼接、LINQ 分配
- [ ] 频繁生成/销毁的对象（子弹、特效）考虑对象池
- [ ] 没有每帧 `Debug.Log`

## 结构与可读性
- [ ] 命名空间 `GameJam.<模块>`；类名 PascalCase；私有字段 `_camelCase`
- [ ] 可调参数用 `[SerializeField] private`，不用 public 字段；关键参数加 `[Tooltip]`
- [ ] 一个脚本一个职责；单例数量克制
- [ ] 魔法数字提取为字段或常量

## 资源与仓库
- [ ] 新资源都有 `.meta`；没有提交 `Library/`、`Temp/`、构建产物
- [ ] 场景/预制体改动和代码改动在交接说明里写明
- [ ] 没有提交大于 50MB 的文件（GitHub 限制 100MB）
