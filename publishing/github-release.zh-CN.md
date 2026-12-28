# SeaLink 1.2.0 · 测试版

**本次为测试版。** 1.2.0 支持单人世界和多人服务器，新增本机 MCP 工具、DeepSeek 函数调用适配示例、按字段查询状态和限制搜索结果数量。本地回归测试使用模拟游戏数据，尚未逐一进行各版本的游戏实机测试。请在备份世界中先验证只读查询。

完整包内的 `index.html` 可以本地识别启动器的版本 JSON。将 `.minecraft/versions/实例名/实例名.json` 拖入页面，即可匹配 Minecraft 小版本和加载器。文件仅在本机解析。如果有冲突或缺少信息，请按启动器手选。每个 JAR 只供对应的游戏版本和加载器使用。安装绑定后，在 `SeaLink` 目录执行 `node main.cjs status --fields minecraft,loader,loaderVersion` 可确认运行中的客户端版本。

## 下载与升级

| 文件 | 用途 |
| --- | --- |
| 与实例匹配的 SeaLink JAR | 对照 `docs/compatibility.md`，按游戏小版本和加载器选一个，放入客户端 `mods` |
| `SeaLink-Tools-1.2.0.zip` | 本机命令行与工具脚本，使用 Node.js 18+ |
| `SeaLink-1.2.0-source.zip` | 源码与开发资料，普通安装可省略 |

Fabric、Forge、NeoForge 各有对应构建，覆盖 1.19、1.20、1.21 系列的部分小版本。仅使用版本清单中列出的组合。早于 1.20.5 的列出版本使用 [Java 17](https://www.minecraft.net/en-us/article/caves---cliffs--part-ii-out-today-java)，[1.20.5 及以后使用 Java 21](https://feedback.minecraft.net/hc/en-us/articles/26136167989005-Minecraft-Java-Edition-1-20-5-Armored-Paws)。

升级时先退出游戏和本机脚本，备份旧文件并移走旧版 SeaLink JAR。将工具包内的 `SeaLink` 文件夹置于实例目录，与 `mods` 同级。保留原有绑定文件。首次使用时，在游戏中关闭菜单后按 Ctrl+F8 绑定当前角色，macOS 使用 Cmd+F8。

## 连接检查与用量

从实例的 `SeaLink` 目录运行下列命令。`status` 读取本机心跳，`ping` 获取即时回复。

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,x,y,z
node main.cjs find minecraft:stone 8 8 --compact
```

| 模拟命令输出 | o200k_base | cl100k_base |
| --- | ---: | ---: |
| `ping` | 229 | 230 |
| `ping --compact` | 152 | 151 |
| `ping --fields name,x,y,z` | 23 | 22 |
| 半径 8 的石头搜索，紧凑输出 8 处 | 76 | 75 |
| 同一搜索，紧凑输出 96 处 | 780 | 779 |

表格只统计命令输出，不含模型上下文、工具封装和模型回复。数值随数据变化，不能用来推算账单。`docs/tokens.md` 提供示例及复现命令。

## 接入与授权

- 默认只读。`sealink_read` 支持连接状态、方块查询、附近搜索和快捷栏。`find` 半径为 1–20，结果上限为 96。MCP 和函数调用示例默认只取 8 处。
- `docs/ai-clients.md` 提供 Claude Desktop、Claude Code、Gemini CLI 及 DeepSeek 宿主的接入示例。宿主需要能运行本地 stdio MCP，或能执行 DeepSeek Chat Completions 函数调用。启用 `sealink_control` 需在宿主启动参数中加入 `--allow-control`。
- 在游戏内按 Ctrl+F9（macOS 为 Cmd+F9）授权后，可调整视角、选取第 1–9 格快捷栏、移动或跳跃 1–20 个游戏刻。`place` 向瞄准的实心支撑面相邻空气格放置手持方块。`build` 限创造模式、命令权限至少 2 级，每次只向空气格请求放置一个符合条件的原版实心方块。超时后请先用 `read` 核实。
- `stop` 只停止脚本移动。再次按控制键，或运行 `node main.cjs pause` 可撤权。`node main.cjs resume` 恢复只读。

授权期间，能写入实例目录的本机程序都可能发出请求。请只运行可信脚本，并遵守服务器规则。SeaLink 自身不调用模型，不需要 API 密钥。宿主可能将工具结果发送给模型服务。反馈问题时请注明游戏小版本、加载器、Java 版本、复现步骤和脱敏后的错误，勿上传 `owner.txt`、`owner.uuid` 或 `link` 目录。
