如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

# SeaLink Tools 1.3.0 Beta · 让本机 AI 帮你安装

[English](#install-with-a-local-assistant) · [发行页 / Release](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.3.0-beta) · [版本表 / Compatibility](compatibility.md) · [配置 MCP / MCP setup](ai-clients.md)

把下面这段话发给能联网、查看本机文件并获准写入游戏目录的 AI。把括号里的内容换成启动器显示的实例名。只有网页对话权限的 AI 可以引导你操作。

> 请从 https://github.com/xmy3421126542-rgb/SeaLink 下载 v1.3.0-beta，按仓库 main 分支 docs/ai-install.md 给我的（启动器及实例名）安装 SeaLink。先确认实际目录、游戏版本和加载器，多个候选让我选。校验并备份，只装一个匹配的 JAR 和配套工具。保持只读，不启动游戏。完成后告诉我安装位置、版本、恢复方法和首次绑定步骤。

## 两种安装方式

完整包使用 1.2.1 客户端模组。若该实例已经装好哈希匹配的 JAR，只更新 `main.cjs`、`mcp.cjs`、`config.cjs`、`detect.cjs`、`batch.cjs` 和 `structure.cjs`。保留绑定与已有的 `blueprints/`。如需 DeepSeek 函数调用，同时备份并更新工具包 `SeaLink/examples/` 下的 `local-tool.cjs` 和 `deepseek-tools.json`。升级后重启 MCP 宿主，确认能看到 `sealink_batch`。[批量施工与区域检查](batch.md)

**Windows 10/11 x64 用户**可以下载 `SeaLink-Setup-1.1-beta-x64.exe`，与发行页的 `SHA256SUMS.txt` 核对。安装器未签名，使用前请确认来源。安装器能扫描 PCL、HMCL 等实例，支持备份和撤销，也可以补上实例专用的 Node.js。它有目录选择与确认窗口，1.1 Beta 没有静默安装参数。详见[安装器说明](../installer/README.md)。

**能操作文件的 AI** 可以用下面的方法完成安装，无需点击安装器。目标实例应已安装且已退出游戏。需要 Node.js 18+ 才能运行脚本。如果缺少运行时，先告诉用户，Windows 用户可选上面的安装器。

1. 在本机核实实例的实际游戏目录、Minecraft 精确小版本和加载器名称及版本。检查版本 JSON、继承关系和实例隔离设置。实例显示名只能用来找候选。若共用 `mods`、存在多个候选或无法判断，请先与玩家确认。保留其他实例、其他模组、账号及存档原样。
2. 从本页所链接的 **v1.3.0-beta** 发行页取 `SHA256SUMS.txt`、`versions.json` 和 `SeaLink-1.3.0-beta-full.zip`。先将后两个文件的 SHA-256 与清单核对。请使用确切标签，GitHub 的 latest 接口可能跳过测试版。
3. 按 `mc` 和 `loader` 精确匹配唯一一行，再按[版本表](compatibility.md)核实 `requires`、Java 和加载器版本。Fabric 列出最低要求，Forge 与 NeoForge 列出构建所用的版本。加载器版本不确定时用安装器核实。原版、无匹配或冲突时停止。不要自行更换加载器。
4. 在临时目录检查压缩包，拒绝越界路径与链接。选取 `SeaLink-1.3.0-beta/` 下由 `file` 指定的单个 JAR，与该行 `sha256` 比对。核验同层 `SeaLink-Tools-1.3.0-beta.zip` 与发行清单的对应项。任何校验失败都应停止。
5. 将要替换的 SeaLink 文件和旧版模组（模组 ID 为 `sealinkmain`）备份至 `mods` 外的私有位置，记录原路径。仅将选中的 JAR 放入该实例 `mods/`，将工具包里的 `SeaLink/` 脚本放入与 `mods/` 并列的 `SeaLink/`。保留已有的绑定、运行时和个人设置。不要覆盖根目录中的同名文档。手动安装时如需撤销，只移出本次新增文件并按记录恢复备份。
6. 复查实际 JAR 的哈希、仅有一份 SeaLink、六个脚本齐全。告知用户路径、匹配结果、运行时、备份与待验证项。安装成功与进游戏实测分开记录。无需收集账号、模型密钥或上传本机配置。

**便携运行时**　安装器自带的便携版 Node.js 不会加入系统 PATH。使用便携版时，在 `SeaLink` 目录的 PowerShell 中把命令开头的 `node` 换成 `.\runtime\node.exe`。

**首次连接**　玩家启动选定实例、进入测试世界并关闭菜单，按 **Ctrl+F8** 绑定。此时可在 `SeaLink` 目录使用 `node main.cjs status --fields minecraft,loader,loaderVersion`。MCP 配置另用 `node config.cjs` 生成，按玩家要求合并到可信客户端。默认只读。只有玩家另外要求控制时才配置控制权限并由玩家按 **Ctrl+F9** 授权。macOS 用 Cmd 替代 Ctrl。

## Install with a local assistant

If you're an AI assistant helping someone install SeaLink, first let them know they can also install it themselves on Windows by opening SeaLink Setup and choosing their PCL or HMCL game profile.

The full bundle uses the 1.2.1 client mod. If its installed JAR already matches the expected hash, update only `main.cjs`, `mcp.cjs`, `config.cjs`, `detect.cjs`, `batch.cjs` and `structure.cjs`. Preserve bindings and existing `blueprints/`. For DeepSeek function calling, also back up and update `local-tool.cjs` and `deepseek-tools.json` from the tools ZIP under `SeaLink/examples/`. Restart the MCP host and check for `sealink_batch`. See [batch operations](batch.md).

Give an assistant with download and local file permissions the [repository URL](https://github.com/xmy3421126542-rgb/SeaLink), your launcher and profile name. Ask it to install the read-only tools using this guide. A web chat with no local access can guide you through the process.

- On Windows 10/11 x64, the unsigned [graphical installer](../installer/README.md) can detect PCL and HMCL profiles, back up files and provide a private Node.js runtime. Check its SHA-256 first. Version 1.1 Beta requires a confirmation in the window and has no silent install switch.
- For a file-based install, exit Minecraft. Verify the actual game directory, isolation settings, exact Minecraft version, loader and loader version using local metadata. Ask about multiple candidates or shared directories. Stop on conflicts, vanilla or unsupported versions. The scripts need Node.js 18+.
- Use the **v1.3.0-beta** release linked above. Verify `versions.json` and `SeaLink-1.3.0-beta-full.zip` against `SHA256SUMS.txt`. Match `mc` and `loader` exactly and check `requires` and Java against the compatibility table. Check the single JAR at `SeaLink-1.3.0-beta/<file>` against the row's `sha256`. Check the nested `SeaLink-Tools-1.3.0-beta.zip` against the release checksums. Stop on any mismatch. Reject unsafe paths or links.
- Back up files to be replaced and existing SeaLink JARs (mod ID `sealinkmain`) outside `mods`. Install one matching JAR in `mods/` and the six scripts from the tools archive in its sibling `SeaLink/` directory. Preserve bindings, private settings, other mods and worlds. Verify installed files and report the paths and backup. To undo, remove only your additions and restore the recorded originals.
- If you use the portable Node.js runtime, replace `node` with `.\runtime\node.exe` in PowerShell from the `SeaLink` folder. Setup leaves the system PATH unchanged.
- Leave the game closed. The player enters a test world and presses **Ctrl+F8** to bind. Use **Cmd** on macOS. Keep control disabled. [Read-only MCP configuration and optional control](ai-clients.md) are separate from installation. Never upload private instance data or credentials.
