# Core 测试

安装 .NET 10 SDK 后，从仓库根目录运行：

```console
dotnet test tools/CoreTests/CoreTests.csproj
```

这个命令直接编译 `Assets/Scripts/Core` 下的纯 C# 源码，并运行 `Assets/Tests/EditMode` 的测试，无需安装 Unity。测试涵盖开局数值、库存边界、客人表、随机数续跑和未实现命令的禁用结果。
