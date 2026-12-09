# ResourceMapper

**试行版**

通过映射当前已加载的 Unity 对象/资源，并用 Harmony 记录 `Resources.Load` / `AssetBundle.LoadAsset` 调用，列出路径、类型与数量。

仅在服务器控制台注册指令，不修改游戏状态。

## 命令

```text
resourcemap scan                 扫描并建立映射
resourcemap list [过滤词] [页码] 列出路径与实例 ID
resourcemap types                按类型统计数量
resourcemap patches              查看补丁记录的加载路径
resourcemap export               导出 resources.txt
resourcemap clear                清空映射
```

别名：`resmap`、`rmap`。

## 安装

1. 下载 Release 中的 `ResourceMapper.dll`
2. 放入 `%APPDATA%\SCP Secret Laboratory\LabAPI\plugins\global\`
3. 重启服务器，在控制台执行 `resourcemap scan`

## 构建

需要 .NET SDK 与 SCP:SL Dedicated Server 的 `SCPSL_Data\Managed` 目录。

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

输出：`dist/ResourceMapper.dll`

## 说明

这是一个试行版诊断插件，功能仅用于查看游戏内可调动的资源与路径，没有实际玩法改动。
