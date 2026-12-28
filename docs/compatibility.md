# SeaLink 1.2.1 · 版本与验证状态 / Build and test matrix

**47 个客户端包均已核对，1.21.1 的 NeoForge 版通过局部沙盒测试。** 下表每个有数字的加载器单元格对应一个独立的 JAR。横线表示本版未提供该组合。每个实例只装一个包，请严格匹配游戏小版本和加载器。不要把整个 mods 文件夹复制到游戏中。

**47 client packages checked. Partial sandbox verification for NeoForge 1.21.1 only.** Each numbered loader cell corresponds to a separate JAR. A dash indicates no build. Match both the exact game version and loader and install only the single matching file.

| Minecraft | Java | Fabric Loader | Forge | NeoForge | 游戏内测试 / Gameplay |
| --- | --- | --- | --- | --- | --- |
| 1.21.11 | 21 | ≥ 0.16.10 | — | 21.11.48 | 待验证 / Pending |
| 1.21.10 | 21 | ≥ 0.16.10 | — | 21.10.64 | 待验证 / Pending |
| 1.21.9 | 21 | ≥ 0.16.10 | — | — | 待验证 / Pending |
| 1.21.8 | 21 | ≥ 0.16.10 | — | 21.8.57 | 待验证 / Pending |
| 1.21.7 | 21 | ≥ 0.16.10 | — | — | 待验证 / Pending |
| 1.21.6 | 21 | ≥ 0.16.10 | — | — | 待验证 / Pending |
| 1.21.5 | 21 | ≥ 0.16.10 | — | 21.5.101 | 待验证 / Pending |
| 1.21.4 | 21 | ≥ 0.16.10 | — | 21.4.161 | 待验证 / Pending |
| 1.21.3 | 21 | ≥ 0.16.10 | — | 21.3.100 | 待验证 / Pending |
| 1.21.2 | 21 | ≥ 0.16.10 | — | — | 待验证 / Pending |
| 1.21.1 | 21 | ≥ 0.16.10 | 52.1.22 | 21.1.256 | 仅 NeoForge 沙盒 / NeoForge sandbox only |
| 1.21 | 21 | ≥ 0.16.10 | 51.0.33 | 21.0.167 | 待验证 / Pending |
| 1.20.6 | 21 | ≥ 0.16.10 | 50.2.17 | 20.6.144 | 待验证 / Pending |
| 1.20.5 | 21 | ≥ 0.16.10 | — | — | 待验证 / Pending |
| 1.20.4 | 17 | ≥ 0.16.10 | 49.2.13 | 20.4.253 | 待验证 / Pending |
| 1.20.3 | 17 | ≥ 0.16.10 | 49.0.2 | — | 待验证 / Pending |
| 1.20.2 | 17 | ≥ 0.16.10 | 48.1.0 | — | 待验证 / Pending |
| 1.20.1 | 17 | ≥ 0.16.10 | 47.4.22 | — | 待验证 / Pending |
| 1.20 | 17 | ≥ 0.16.10 | 46.0.14 | — | 待验证 / Pending |
| 1.19.4 | 17 | ≥ 0.16.10 | 45.4.5 | — | 待验证 / Pending |
| 1.19.3 | 17 | ≥ 0.16.10 | 44.1.23 | — | 待验证 / Pending |
| 1.19.2 | 17 | ≥ 0.16.10 | 43.5.0 | — | 待验证 / Pending |
| 1.19.1 | 17 | ≥ 0.16.10 | 42.0.9 | — | 待验证 / Pending |
| 1.19 | 17 | ≥ 0.16.10 | 41.1.0 | — | 待验证 / Pending |

## 如何看表 / Reading the table

- Fabric 共 24 个构建，表中是模组声明的最低 Loader 版本。项目使用 0.18.4，不依赖 Fabric API。Forge 的 13 个版本与 NeoForge 的 10 个版本列出编译依赖版本，建议按表搭配。其他加载器补丁版本待验证。
- The 24 Fabric entries show the declared minimum loader version. The build targets Loader 0.18.4 and needs no Fabric API. The thirteen Forge and ten NeoForge entries show build dependencies. Other loader patch levels remain untested.
- Fabric 使用固定快捷键，Forge 与 NeoForge 可以改键。默认用 Ctrl+F8 绑定和 Ctrl+F9 切换授权，macOS 使用 Cmd。客户端模组 ID 为 sealinkmain。
- Fabric uses fixed shortcuts. Forge and NeoForge support rebinding. Bind with Ctrl+F8 and toggle control with Ctrl+F9. Use Cmd on macOS. The client mod ID is sealinkmain.

## 已验证 / Verified locally

1.2.0 是编译及运行时映射检查的基线。1.2.1 更新了显示版本、两种语言的引导文本和元数据，未更改控制代码的指令。47 个补丁包已核对版本常量、资源和 SHA-256。下方涉及编译、注入和 SDK 的测试记录属于 1.2.0 基线。

Compilation, injection and SDK checks below refer to the 1.2.0 baseline. Version 1.2.1 replaces the version constant, translations and loader metadata without modifying Java instructions. All 47 patched JARs passed metadata, constant and checksum checks. See [patch details](../PATCH.md).

- 已用本地依赖编译并按目标加载器处理运行时名称。检查了 47 个 JAR 的元数据、目标游戏版本、Java 字节码等级、语言资源与包完整性。另核对了 24 个 Fabric 包的 96 处注入方法签名。
- Compiled against local dependencies with loader-specific mappings. Verified metadata, game targets, bytecode levels, language resources and archive integrity. Checked 96 Fabric injection signatures across 24 targets.
- Windows 上通过 98 项 Java 检查和 49 组 Node.js 测试，使用临时目录模拟游戏回复。覆盖绑定、参数限制、撤权、MCP 工具列表与调用、DeepSeek 函数适配和本机配置生成。
- On Windows, 98 Java checks and 49 Node.js tests passed using isolated fixtures. Coverage includes binding, limits, revocation, MCP discovery and calls, DeepSeek function calls and local config generation.

- 额外使用官方 MCP TypeScript SDK 1.32.3 的客户端与解压后的工具包通过 stdio 连接，验证只读工具发现、坐标查询、授权前拒绝、授权后切换槽位及撤权后拒绝。模拟实例放在带有中文和空格的目录。
- The official MCP TypeScript SDK 1.32.3 client connected over stdio to the extracted tools. A simulated instance under a path with spaces and Chinese characters verified discovery, coordinate reads, denied calls before and after a grant, and an allowed slot change during the grant.

## 待验证 / Still pending

尚未逐版启动游戏、进入单人存档或多人服务器，也未用真实 AI 账号联调。macOS、Linux、其他模组组合、从空缓存开始的 Gradle 构建和 GitHub Actions 仍待验证。首次试用建议新建测试实例，验证绑定、只读查询、授权、移动中断及切换世界后撤权。

Beyond the isolated NeoForge 1.21.1 test, other game versions, single-player and public multiplayer sessions, live AI hosts, macOS and Linux, other mod combinations, fresh Gradle builds and hosted CI have not been verified. Use a disposable instance first. Check binding, read-only queries, opt-in control, manual movement interruption and revocation on world changes.

[AI 接入 / AI clients](ai-clients.md) · [Token 用量 / Token measurements](tokens.md)
