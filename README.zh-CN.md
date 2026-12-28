# SeaLink 1.2.1 · 公开测试版

SeaLink 是一个 Minecraft Java 版客户端模组。接入支持本机工具的 AI 后，你可以直接问它自己在哪、附近有什么方块，或让它帮你排查红石线路，不用来回截图、抄坐标。

| 你可以这样问 AI | SeaLink 能查到什么 |
| --- | --- |
| “我现在在哪个维度？坐标是多少？” | 当前维度和角色的 X、Y、Z 坐标 |
| “帮我看看 120 64 -32 这个中继器朝哪边，有没有通电。” | 指定坐标的方块类型、朝向、通电状态等方块属性 |
| “找出周围 12 格里的漏斗，列出坐标。” | 附近已加载区域内匹配的方块位置 |
| “快捷栏哪一格有玻璃？还剩多少？” | 快捷栏 9 个格子里的物品和数量 |

**默认只读。** 如果你想让 AI 动手，需要开启工具的控制权限，并在游戏内按 Ctrl+F9 授权。它就能帮你转向、短距离移动、切换快捷栏格子，或在对准有效支撑面时放下手中方块。再按一次即可撤权。macOS 使用 Cmd+F9。多人游戏请先确认服务器允许这些操作。

只需在客户端安装，服务器无需装模组。SeaLink 通过本机文件与脚本或 AI 工具通信，不开放网络端口。模组本身无需模型密钥，AI 服务由你选择和配置。

[English](README.md) · [版本清单](docs/compatibility.md) · [AI 接入](docs/ai-clients.md) · [Token 实测](docs/tokens.md) · [历史版本 1.2.0](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.0-beta)

## 下载与安装

如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

**想让 AI 代装？** 把下面这句话连同实例名发给能联网、读写本机文件的 AI。详见[代装步骤与校验](docs/ai-install.md)。

> 请从 https://github.com/xmy3421126542-rgb/SeaLink 的 v1.2.1-beta 发行页下载 SeaLink，按照 docs/ai-install.md 安装到我的 PCL 或 HMCL 实例「填实例名」。请先确认实际游戏目录、小版本和加载器，校验下载文件，备份旧版，只装对应的一个模组和配套脚本。遇到多个候选先让我选。保持只读，不启动游戏。

**[Windows x64 安装器](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-Setup-1.0-x64.exe)** · [手动安装包](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-1.2.1-beta-full.zip) · [发行文件与 SHA-256](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.1-beta)

Windows 10/11 用户可选安装器。选中 PCL、HMCL 里已有的游戏版本或整合包，核对路径后安装。也可以分析 ZIP 或 MRPACK，再选择已经装好的游戏目录。安装器支持备份、撤销和复制只读 MCP 配置。它需要 .NET Framework 4.8，尚未签名。[安装器说明](installer/README.md)

![安装器示例，使用虚构实例](docs/images/preview.png)

本版有 47 个游戏与加载器组合，包含 24 个 Fabric、13 个 Forge 和 10 个 NeoForge 构建。全部通过文件检查，实机测试待完成。请先使用测试世界。多人游戏仅在服主明确允许时使用，方块搜索能返回视野外的位置。源码、文档与测试大量使用了生成式 AI 辅助制作。[补丁说明](PATCH.md)

完整包内的 `index.html` 可以本地识别启动器的版本 JSON。将 `.minecraft/versions/实例名/实例名.json` 拖入页面，即可匹配 Minecraft 小版本和加载器。文件仅在本机解析。如果有冲突或缺少信息，请按启动器手选。每个 JAR 只供对应的游戏版本和加载器使用。安装绑定后，在 `SeaLink` 目录执行 `node main.cjs status --fields minecraft,loader,loaderVersion` 可确认运行中的客户端版本。

## 安装与首次连接

1. 在[版本清单](docs/compatibility.md)同时匹配游戏小版本和加载器。先把同实例的旧版 SeaLink 移出，再将**一个**对应的 JAR 放进客户端 `mods`。不要同时安装三种加载器的包。
2. 将 `SeaLink-Tools-1.2.1.zip` 解压到实例根目录。确认 `SeaLink` 与 `mods` 同级。命令行和 MCP 服务需要 [Node.js](https://nodejs.org/) 18 或更高版本，无需安装 npm 包。
3. 进入单人世界或允许使用自动化的多人服务器，关掉聊天框和菜单。按 **Ctrl+F8** 绑定当前角色。macOS 默认用 **Cmd+F8**。绑定会校验游戏名和 UUID。
4. 在实例的 `SeaLink` 目录打开终端，先做只读检查。

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,dimension,x,y,z
node main.cjs find minecraft:stone 8 5 --compact
```

`status` 读最近心跳，`ping` 向游戏发起查询。只读模式下 `ready` 为 false 属于正常情况。使用 `node main.cjs --help` 查看参数。

## 交给 AI 操作

- **只读**　运行 `node config.cjs`，复制它输出的本机 MCP 配置，合并到受信任的宿主。这个命令不会直接修改其他应用。
- **允许控制**　运行 `node config.cjs --allow-control`，用输出配置重新加载 MCP，再在游戏里按 **Ctrl+F9**。macOS 用 **Cmd+F9**。再按一次关闭。纯命令行直接受游戏内开关限制。
- **立即暂停**　运行 `node main.cjs pause`。用 `node main.cjs resume` 恢复后仍是只读。换世界、换角色或重新连接也会撤权。打开菜单只会暂时阻止动作。

[Claude、Gemini 与 DeepSeek 接入教程](docs/ai-clients.md)提供本地 MCP 配置与函数调用示例。网页端需要能够运行本地工具的宿主。宿主可能把选中的坐标等游戏信息发给模型提供商。

| 操作 | 示例 |
| --- | --- |
| 读取快捷栏 | `node main.cjs hotbar --compact` |
| 查看已加载的方块 | `node main.cjs read 10 64 10` |
| 转向 | `node main.cjs look 90 0` |
| 短时移动 | `node main.cjs move forward 4` |
| 停止脚本移动 | `node main.cjs stop` |

单次移动限制 1～20 游戏刻，手动输入会中止移动。`place` 要求手持方块并对准有效支撑面。`build` 要求创造模式和管理员权限，只会向已加载的空气格尝试放置限定的原版实心方块。操作后用 `read` 核实，超时不要直接重复执行。

## Token 消耗

本地运行 SeaLink 不调用模型。按 `o200k_base` 实测，完整状态样例占 216 个 token，只取角色名与坐标占 23 个，返回 96 处搜索结果的样例占 981 个。MCP 默认只返回至多 8 个搜索结果。详见[两套分词器的实测表](docs/tokens.md)，实际用量还受宿主、模型、上下文和回复长度影响。

## 隐私与排查

- 同一运行目录只给一个游戏实例使用。开启控制时，能写入该目录的本机程序也可能提交操作。不要同步或公开 `link/`、`owner.txt`、`owner.uuid`、游戏日志和个人配置。
- 更换账号时，关闭游戏和脚本，将两个 owner 文件移到私密位置备份，再重新绑定。脚本异常退出导致请求一直占用时，关闭游戏和全部工具，移走 `SeaLink/link` 后重启。
- 首次试用请在测试世界进行。多人服务器是否允许自动化由服务器管理者决定。

[编译与测试](docs/build.md) · [发布文案](publishing/) · [权利及第三方说明](NOTICE.md)

