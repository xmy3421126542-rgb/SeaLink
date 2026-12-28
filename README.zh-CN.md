# SeaLink 1.2.1 · 公开测试版

**把你在 Minecraft 里想做的事告诉 AI，让它和你一起把想法做出来。**

有个大致的想法就可以开始。你来描述想要的效果、手头的材料和希望保留的部分。AI 可以查看你已经建好的结构，结合现场空间和方块状态，和你一起确定设计、算出尺寸、安排施工顺序。

设计定下来后，你可以照着方案自己搭，也可以授权 AI 操控角色，帮你逐块施工。搭好一段，AI 就能对照设计检查结果。遇到机器不工作、布局不合适，或你中途有了新想法，都可以接着在原有基础上调整。

SeaLink 是连接 Minecraft Java 版与 AI 助手的客户端模组。你选择能运行本机工具的 AI，SeaLink 负责把游戏现场的信息提供给它，并在你授权后执行操作。

## 从设计到施工和调试

| 功能 | AI 可以协助完成的工作 |
| --- | --- |
| **方案设计** | 根据你想实现的效果、可用空间和材料限制，比较不同做法，整理材料清单和分阶段施工步骤。 |
| **建筑规划与施工** | 以现有建筑为基准，计算各部分的坐标、高度和间距，检查施工位置是否被占用。授权后分段搭建框架、铺设平台、补齐缺失的方块。 |
| **蓝图定位与验收** | 根据你提供的图纸尺寸、朝向和分块信息，计算拼接位置。对照已放好的结构检查接缝、高差、错位与漏放，列出需要调整的坐标。 |
| **红石机器搭建** | 根据启动条件、工作时长和冷却周期规划电路，安排供电、延时和控制线路。授权后搭建支撑结构，协助放置可用的元件并核对朝向。 |
| **红石故障排查** | 分段读取红石粉信号强度、火把亮灭、中继器方向和延时档位。对比启动前后的状态，追查断路、持续供电和时序异常的原因。 |
| **模组产线检查** | 对照布局检查机械动力和 AE2 设备的位置、朝向及可读取的连接状态，逐段核对传动、供料和回收线路，标出缺件或接错的位置。 |
| **环境与材料检查** | 确认维度、坐标、视角和准星指向，搜索附近已加载的方块，核对快捷栏九格的物品与数量。 |
| **角色控制** | 授权后短距离移动、跳跃、转向、切换快捷栏、放置手持方块或停止脚本移动。 |

## 你决定 AI 可以动手到哪一步

**默认只读。** 检查和规划无需开启控制。通过 MCP 施工时，先在 AI 工具中启用控制，再在游戏里按 Ctrl+F9 授权。再按一次即可撤权。macOS 使用 Cmd+F9。多人游戏请先确认服务器允许自动化。

**施工范围**　普通放置需要手持方块并对准有效支撑面。按坐标直接建造需要创造模式和管理员权限，只能在已加载的空气格放置受支持的原版实心方块。当前版本无法直接导入整份蓝图或拆除已有方块。

**检查范围**　AI 可以逐格读取客户端已加载的方块及其公开状态。短促的红石脉冲可能出现在两次读取之间。SeaLink 无法直接操作机器设置界面或读取 AE2 网络内部数据。

只需在客户端安装，服务器无需装模组。SeaLink 通过本机文件与脚本或 AI 工具通信，不开放网络端口。模组本身无需模型密钥，AI 服务由你选择和配置。

[English](README.md) · [版本清单](docs/compatibility.md) · [AI 接入](docs/ai-clients.md) · [Token 实测](docs/tokens.md) · [历史版本 1.2.0](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.0-beta)

## 下载与安装

如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

**AI 代装**　把仓库链接、启动器和游戏实例名发给能联网、读写本机文件的 AI，让它按照[代装步骤](docs/ai-install.md)匹配版本、校验文件并安装。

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

| 操作 | 命令 |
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

