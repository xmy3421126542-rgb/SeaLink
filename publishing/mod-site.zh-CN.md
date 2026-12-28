# SeaLink 1.2.1 测试版

想让本机脚本看看你手里拿着什么，或者找出脚边的石头？SeaLink 让 Minecraft Java 版客户端通过本机文件回答这些问题。你可以直接使用命令行，也可以让支持工具调用的 AI 客户端代为查询。单人世界和多人服务器均可使用，默认只读。

**本次为测试版。** 当前验证包括模拟游戏回复的本地测试，尚未在实际游戏中逐一验证各版本组合。请先在可备份的世界中试用。多人游戏请遵守服务器规则。

完整包内的 `index.html` 可以本地识别启动器的版本 JSON。将 `.minecraft/versions/实例名/实例名.json` 拖入页面，即可匹配 Minecraft 小版本和加载器。文件仅在本机解析。如果有冲突或缺少信息，请按启动器手选。每个 JAR 只供对应的游戏版本和加载器使用。安装绑定后，在 `SeaLink` 目录执行 `node main.cjs status --fields minecraft,loader,loaderVersion` 可确认运行中的客户端版本。

## 选对安装包

1. 在版本清单 `docs/compatibility.md` 中同时匹配游戏小版本和加载器。清单覆盖 1.19、1.20、1.21 系列的部分版本，提供 Fabric、Forge 和 NeoForge 构建。每个实例只选一个对应的 SeaLink JAR，放入客户端的 `mods` 目录。服务器无需安装。
2. 清单中早于 1.20.5 的版本使用 [Java 17](https://www.minecraft.net/en-us/article/caves---cliffs--part-ii-out-today-java)，从 [1.20.5 起使用 Java 21](https://feedback.minecraft.net/hc/en-us/articles/26136167989005-Minecraft-Java-Edition-1-20-5-Armored-Paws)。按版本清单核对加载器与依赖。
3. 将工具包 `SeaLink-Tools-1.3.0-beta.zip` 中的 `SeaLink` 文件夹放到实例目录，与 `mods` 同级。脚本需要 Node.js 18 或更新版。`SeaLink-1.3.0-beta-source.zip` 供查阅源码，安装时无需下载。

## 第一次查询

进入世界，关闭菜单和聊天框，确认当前角色后按 **Ctrl+F8** 绑定。macOS 使用 **Cmd+F8**。绑定会核对游戏名和角色 UUID。打开实例中的 `SeaLink` 文件夹，在终端里运行以下命令。

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,x,y,z
node main.cjs find minecraft:stone 8 8 --compact
```

第一条检查连接，第二条查询当前位置，第三条在半径 8 格的立方区域内查找石头，最多显示 8 处。`find` 支持 1–20 格的半径，最多返回 96 处。`hotbar` 读取九格快捷栏，`read X Y Z` 查询已加载位置的方块。

## 什么时候可以控制角色

你在游戏内按 **Ctrl+F9**（macOS 为 **Cmd+F9**）授权后，能写入该实例目录的本机程序可以提交操作。请只运行可信程序。关闭菜单并确认角色能行动后，脚本可以调整视角、切换第 1–9 格快捷栏，或向前后左右移动、跳跃，每次 1–20 个游戏刻。

- `place` 要求主手持有方块，并瞄准实心支撑面。目标必须是紧邻该面的空气格。
- `build` 要求创造模式和至少 2 级命令权限。每次只能在空气格请求放置一个符合条件的原版实心方块。请用 `read` 核实结果，尤其是在请求超时后。

`stop` 只停止脚本移动。再次按控制键可撤权。`node main.cjs pause` 会暂停连接并撤权，`node main.cjs resume` 只恢复只读。

## 搭配 AI 使用

Claude Desktop、Claude Code、Gemini CLI 等支持本机 stdio MCP 的客户端可以启动 `mcp.cjs`。DeepSeek Chat Completions 宿主也可使用随附的本机函数调用示例。两种方式都默认只读，控制还需要宿主明确加入 `--allow-control`，并由玩家在游戏中授权。

在模拟样例中，`o200k_base` 对完整 `ping` 输出计为 229 个 token，选取 `name,x,y,z` 后为 23 个。统计只含单次命令输出，实际用量随数据变化，不含模型上下文、工具封装和回复。详见 `docs/tokens.md`。

SeaLink 不监听网络端口，不调用模型，也不需要模型密钥。AI 宿主可能把查询结果发给模型服务。请确认角色名、坐标等信息的分享范围。转发时使用原始安装包，保留本机生成的 `owner.txt`、`owner.uuid` 和 `link` 目录，不要上传。
