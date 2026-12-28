# SeaLink 安装器 1.0 · Windows x64

适用于 Windows 10/11 x64，需要 .NET Framework 4.8。安装器采用本机窗口，所有模组和脚本都在 EXE 内。无需登录、拖 JSON 或安装 Python。SeaLink 仍处于测试阶段。安装器未做代码签名。

## 在 PCL、HMCL 已有游戏里安装

1. 退出目标游戏，打开 **SeaLink-Setup-1.0-x64.exe**。在左侧选择 **PCL**、**HMCL** 或 **全部**，用整合包名称、MC 版本或加载器筛选。相同游戏库可同时出现在两个启动器筛选结果里。
2. 选择你在启动器里平时玩的那一项，核对右侧的目录和加载器。两个相同版本号的整合包可能位于不同的文件夹。未自动找到时，点 **选择目录** 指向启动器目录、游戏库、.minecraft、versions 或具体的游戏实例。刷新会回到常用位置自动扫描。
3. 保持推荐的 SeaLink 1.2.1，点 **安装 SeaLink** 后确认路径。1.2.1 在 1.2.0 的基础上增加了游戏内版本及按键提示，控制功能相同。加载器不匹配或目录不明确时，安装会被禁用。共享目录会影响使用同一个 mods 路径的其他配置。
4. 模组放进客户端的 mods 文件夹。SeaLink 目录包含脚本、示例与 README.txt。若常用系统路径里未发现 Node.js 18+，安装器会默认带上实例内的便携版 Node.js 24.19.0，约 89 MB，不改系统 PATH。关闭游戏后可在同一实例点 **撤销安装**。
5. 启动选中的游戏，进世界后关闭菜单，按 **Ctrl+F8** 绑定角色。回到安装器，选中该实例，点 **复制 MCP 配置**。把复制内容中的 sealink 项合并到支持本机 stdio 的可信客户端。该配置默认只读，其他 AI 客户端设置不会被改动。

在游戏实例的 SeaLink 目录中，可运行 `node main.cjs status --fields minecraft,loader,loaderVersion` 核对当前客户端。如果只装了便携运行时，请在 PowerShell 使用 `.\runtime\node.exe main.cjs status --fields minecraft,loader,loaderVersion`。

AI 操作需要另行生成 `node config.cjs --allow-control` 配置，重新加载客户端后在游戏里按 **Ctrl+F9** 授权。再次按下可撤权。授权期间能够写入实例目录的本机程序也可能发起操作。请遵守服务器规则，不要把生成的配置、绑定信息或 link 目录分享给别人。

## 其他启动器与压缩包

点击 **分析整合包**，也可从资源管理器把 **一个 ZIP 或 MRPACK** 拖到窗口或 EXE 上。安装器会检查整合包清单并匹配电脑里已安装的游戏。包内包含多个可识别的游戏版本时，在左侧逐一选择。

1. 在左下方核对游戏实例和实际路径。只有一个匹配的游戏目录时自动选中，多个目录时请从下拉列表中选择。目标须使用相同的 Minecraft 小版本和加载器种类，加载器补丁版本也须满足 SeaLink 要求。
2. 若启动器没有被自动识别，点 **指定游戏目录**，选择包含 mods、config 的游戏文件夹。没有独立版本清单时，需要游戏目录使用痕迹及明确的压缩包版本信息。请仔细核对确认框。空目录、路径指向 mods 本身、版本明显冲突或游戏库根目录无法作为未识别实例使用。
3. 点击 **安装到游戏**。确认后由安装器备份原文件、安装 JAR 和脚本、按需写入便携运行时并检查结果。无需手动解压补充包。安装完成后可复制 MCP 配置或撤销本次安装。尚未安装原整合包时，请先用你玩 Minecraft 的启动器安装它，SeaLink 安装器只负责 SeaLink。

- 识别 CurseForge manifest.json、Modrinth modrinth.index.json、MCBBS mcbbs.packmeta、HMCL 的 modpack.json 和 minecraft/pack.json、MultiMC 的 mmc-pack.json 以及 versions 下的原始版本 JSON 等常见结构。识别依赖清单内容，不使用包名猜测。
- 只在内存读取有限大小的清单，不提取包内程序，不改动原包。版本冲突、清单损坏、加密或文件信息不足时可能无法匹配。只缺加载器小版本时可查看候选名称，无法确认兼容性时不会导出。
- **导出 ZIP** 是备用方式，会创建一个新的压缩包。仅含一个匹配的 JAR、配套工具和可选的 Windows x64 运行时。手动解压时需要自行备份、移出旧版 SeaLink JAR，并让 mods 和 SeaLink 并列。手动解压不创建安装器撤销记录。

## 本地备份与限制

- 安装器会识别模组元数据中的 sealinkmain。被替换的文件和撤销记录保留在目标目录的 .sealink-backups 下。不要手动改动备份。安装后又编辑过的文件会阻止撤销，以免覆盖新内容。玩家绑定、存档和其他模组不属于安装内容。
- 扫描使用本机常见安装位置、PCL 和 HMCL 目录配置以及实例标记。特殊目录、链接、网络盘或自定义隔离策略可能不被识别。请核对路径后再确认。
- 覆盖 47 种游戏和加载器组合，每组两版。Fabric 24 种、Forge 13 种、NeoForge 10 种。支持清单从 1.19 到 1.21.11，三个加载器的可用小版本不同。JAR 已完成编译或基于已编译版本生成的提示补丁检查，尚未逐一进入实际游戏验证。
- 本安装器离线工作。自动化测试使用临时实例、离屏渲染和模拟数据，未验证每种启动器设置或每种整合包导出格式。SeaLink 沿用 All Rights Reserved。Node.js 使用随附的原始许可文件。

---

# SeaLink Setup 1.0 · Windows x64

Use Windows 10/11 x64 with .NET Framework 4.8. This offline beta installer is unsigned. Select **PCL**, **HMCL** or **All**, then choose the installed Minecraft profile or modpack. Check the game directory and loader, close the game, then confirm the installation. Use **Folder** for a nonstandard library. Shared directories may affect several profiles. The recommended SeaLink 1.2.1 adds clearer version and key hints to 1.2.0.

Existing SeaLink files are backed up under .sealink-backups. Use **Undo** with the game closed. The optional portable Node.js 24.19.0 runtime is private to the selected instance. No PATH changes are made. Bind with **Ctrl+F8** in a world. Use **Copy MCP** to copy the read-only configuration for a trusted local stdio host. See the installed README.txt for control and revocation.

For other launchers, drop a ZIP or MRPACK into the app or click **Analyze modpack**. Select the matching installed game on the left or browse to the folder containing mods and config. If a custom launcher provides no local version metadata, confirm the game matches the archive before proceeding. Click **Install in game** and confirm. The installer handles backup, placement and checks. The original modpack must be installed first. **Export ZIP** is an optional alternative. Manual extraction has no automatic rollback. Gameplay across the full build matrix remains unverified.
