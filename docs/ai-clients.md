> **Tools 1.3.0 Beta** · [安装与升级 / Install and upgrade](ai-install.md) · [批量建造与区域检查 / Batch building and inspection](batch.md) · `sealink_batch`

# 用 AI 客户端连接 SeaLink / Connecting AI clients

SeaLink 使用本机 Node.js 18+ 进程。支持本地 MCP 标准输入输出（stdio）的宿主可直接启动它。只允许填写远程 URL 的网页聊天窗口无法直接运行本例。如果宿主能处理 DeepSeek 的函数调用，可使用下方的本机适配器。

Use a local host that can start a Node.js 18+ MCP process over stdio. A web chat that only accepts remote URLs cannot start this example. A DeepSeek host that handles function calls can use the adapter below.

## 先验证游戏端 / Check the game first

安装器自带的便携版 Node.js 不会加入系统 PATH。使用便携版时，在 `SeaLink` 目录的 PowerShell 中把命令开头的 `node` 换成 `.\runtime\node.exe`。

If you use the portable Node.js runtime, replace `node` with `.\runtime\node.exe` in PowerShell from the `SeaLink` folder. Setup leaves the system PATH unchanged.

以下为默认按键。macOS 请把 Ctrl 换为 Cmd。已改键时以游戏内提示为准。  
These are the default shortcuts. Use Cmd in place of Ctrl on macOS and follow the in-game hints after remapping.

1. 安装模组，在单人或多人世界中按 Ctrl+F8 绑定。在游戏实例的 `SeaLink` 目录运行下面两条命令。第一条读取最近心跳，第二条查询当前游戏。  
   Install the mod and press Ctrl+F8 in a world to bind your player. From the instance’s `SeaLink` directory, check the latest heartbeat and then request a live reply.

   ```sh
   node main.cjs status --fields online,control,ready
   node main.cjs ping --fields x,y,z
   ```

2. 运行 `node config.cjs` 生成本机只读配置，把输出中的 `sealink` 合并到已有的 `mcpServers` 对象中，保留其他设置。脚本只打印配置，不修改应用。也可在[只读模板](../examples/mcp.readonly.json)中手填脚本绝对路径，例如 `C:/Games/My Instance/SeaLink/mcp.cjs`。不要公开含本机路径的配置。  
   Run `node config.cjs` and merge the printed `sealink` entry into the host's existing `mcpServers` object. This prints a read-only configuration without modifying any app. Alternatively, edit the [template](../examples/mcp.readonly.json) with absolute paths. Keep the generated paths private.

3. 脚本与游戏实例分开放置时，给 `args` 追加 `"--home"` 和实例的 `SeaLink` 目录两个独立参数。也可由宿主设置 `SEALINK_HOME`。优先级为 `--home`、环境变量、脚本所在目录。  
   If scripts and game files live separately, append `"--home"` and the instance’s `SeaLink` folder as two arguments. This takes priority over the host’s `SEALINK_HOME` variable, which overrides the script directory.

## MCP 宿主 / MCP hosts

### Claude Desktop

打开应用设置里的 **Developer → Edit Config**，合并只读配置，保存后完全退出并重新启动 Claude Desktop。Windows 配置文件位于 `%APPDATA%\Claude\claude_desktop_config.json`，macOS 位于 `~/Library/Application Support/Claude/claude_desktop_config.json`。[MCP 官方本机接入指南](https://modelcontextprotocol.io/docs/develop/connect-local-servers)

Under **Developer → Edit Config**, merge the read-only entry, save, quit the app completely and reopen it. See the [official local server guide](https://modelcontextprotocol.io/docs/develop/connect-local-servers).

### Claude Code

在要使用 SeaLink 的项目目录执行下面的命令。请替换示例路径。`--scope local` 将设置限定在当前项目和当前用户，`--` 之后的参数交给本机进程。[Claude Code 官方指南](https://code.claude.com/docs/en/mcp)

From your project directory, replace the example path and run the commands below. Local scope keeps this entry private to you in that project. The arguments after `--` start the server. See the [Claude Code guide](https://code.claude.com/docs/en/mcp).

```sh
claude mcp add --scope local --transport stdio sealink -- node "/absolute/path/to/SeaLink/mcp.cjs"
claude mcp list
```

### Gemini CLI

把只读配置合并到用户的 `~/.gemini/settings.json` 或项目的 `.gemini/settings.json`。在可信目录运行 `gemini mcp list` 检查连接，保留工具调用确认。请先确认目录可信，再处理信任提示。[配置位置](https://geminicli.com/docs/cli/tutorials/mcp-setup/) 和 [MCP 配置说明](https://geminicli.com/docs/tools/mcp-server/)

Merge the read-only entry into user or project settings. Run `gemini mcp list` in a trusted folder and keep confirmation prompts enabled. Review a folder before granting trust. See [setup](https://geminicli.com/docs/cli/tutorials/mcp-setup/) and [MCP settings](https://geminicli.com/docs/tools/mcp-server/).

### 通过 DeepSeek 宿主使用 MCP / DeepSeek with an MCP host

如果本机宿主同时支持所选 DeepSeek 模型的工具调用和本地 stdio MCP，可在其 MCP 管理器里配置相同的 `command` 与 `args`。配置文件格式以该宿主为准。仅选择模型不会启用本机进程。

If your host supports both tool calls for your chosen DeepSeek model and local stdio MCP, copy the same command and arguments into its MCP manager. Use the host’s configuration format. Choosing a model alone does not start a local process.

## 试用只读工具 / Try read-only tools

先让宿主调用 `sealink_read`，一次只发一个请求。下面每行都是独立的 MCP 工具参数。  
Ask the host to call `sealink_read` one request at a time. Each line below is a separate MCP argument object.

```jsonl
{"op":"status","fields":"online,control,ready"}
{"op":"status","fields":"minecraft,loader,loaderVersion"}
{"op":"ping","fields":"x,y,z,hand"}
{"op":"hotbar"}
{"op":"read","args":[120,63,-33]}
{"op":"find","args":["minecraft:stone",8,8]}
```

`status` 和 `ping` 默认会告诉 AI 当前游戏版本、加载器和加载器版本。第二条只查询这三项。若加载器缺少版本信息，相应字段可能为 `unknown`。SeaLink 自身版本在 `version` 字段。读取的是客户端版本，跨版本联机时服务器版本可能不同。

By default, `status` and `ping` report the running Minecraft client version, loader and loader version. The second example selects just those three fields. Missing version metadata may appear as `unknown`. The field `version` refers to SeaLink. A server using protocol translation may run a different game version.

`fields` 仅适用于 MCP 的 `status` 和 `ping`。最后一行在半径 8 的立方区域内查找石头，最多返回 8 处。MCP 和下方函数适配器默认最多返回 8 处，可指定 1 至 96。`complete` 为 `false` 时结果不完整。[命令输出用量](tokens.md)

MCP accepts `fields` for `status` and `ping` only. The last example searches a radius-8 cube for stone, returning up to eight hits. MCP and the function adapter default to eight hits and accept limits from 1 to 96. A false `complete` flag signals partial results. See [CLI output sizes](tokens.md).

## 控制与撤权 / Control and revocation

运行 `node config.cjs --allow-control` 可生成包含控制开关的配置。  
Run `node config.cjs --allow-control` to print the configuration with the control tool enabled.

只有需要控制时才改用[控制配置](../examples/mcp.control.json)，或在已有启动参数末尾添加 `--allow-control`，然后重启宿主。此时 `sealink_control` 才可见。玩家仍需在游戏内按 Ctrl+F9 授权，关掉菜单并确认 `control`、`ready` 都为 `true`，才能执行 `look`、`slot`、`move`、`place` 或 `build`。`stop` 只停止脚本移动，在已启用控制工具的宿主中无需再次授权。

To expose `sealink_control`, switch to the [control configuration](../examples/mcp.control.json) or append `--allow-control` to the startup arguments, then restart the host. To use `look`, `slot`, `move`, `place` or `build`, the player must also press Ctrl+F9 in-game, close menus and confirm both `control` and `ready` are true. The exposed `stop` operation only halts scripted movement and works without an active in-game grant.

再次按 Ctrl+F9 关闭控制，或在实例的 `SeaLink` 目录运行 `node main.cjs pause` 暂停。`node main.cjs resume` 只恢复只读。超时后先检查游戏状态，避免重复建造。若要移除工具，删除宿主中的 `sealink` 配置并重新启动。

Press Ctrl+F9 again to revoke access or run `node main.cjs pause` in the instance’s `SeaLink` folder. Running `node main.cjs resume` restores read-only access. Check the game after a timeout before repeating any action. Remove the `sealink` entry and restart the host to disconnect it.

## DeepSeek 函数调用 / DeepSeek function calls

工具包和安装器把适配器放在 `SeaLink/examples/`，请在游戏实例的 `SeaLink/` 下运行本节命令。使用 Git 源码时，适配器与脚本的相对路径不同，请在仓库根目录运行。只用 MCP 可跳过本节。

For an installed copy, keep the adapter in `SeaLink/examples/` and run the commands below from the instance’s `SeaLink/` folder. A source checkout uses different relative imports, so run from the repository root there. Skip this section for MCP.

以下示例适用于能在本机执行函数的 **Chat Completions** 宿主。适配器只读标准输入并输出一条工具消息，不发送 API 请求，不保存密钥。宿主负责与模型交互。请使用完整的 `tool_calls` 元素。流式响应需按 `index` 分组拼好参数，组装后可保留非负整数 `index`。[DeepSeek 工具调用](https://api-docs.deepseek.com/guides/tool_calls/) 和 [Chat Completions 格式](https://api-docs.deepseek.com/api/create-chat-completion/)

This example targets a local **Chat Completions** host. The adapter reads one completed `tool_calls` item from stdin and prints one tool message. It neither contacts an API nor stores credentials. Your host handles the model exchange and assembles any streamed argument fragments first. See [DeepSeek tool calls](https://api-docs.deepseek.com/guides/tool_calls/) and the [Chat Completions schema](https://api-docs.deepseek.com/api/create-chat-completion/).

1. 运行 `node examples/local-tool.cjs --tools`，将输出数组作为 `tools`。默认提供 `sealink_read` 和只读版 `sealink_batch`。让宿主设置 `SEALINK_HOME` 指向实例的 `SeaLink` 目录。

   Run `node examples/local-tool.cjs --tools` and pass the output array as `tools`. It includes `sealink_read` and read-only `sealink_batch` by default. Set `SEALINK_HOME` in the host to the installed `SeaLink` directory.

2. 保留完整的助手消息。将每个调用对象分别通过标准输入传给 `node examples/local-tool.cjs`，写完后关闭输入。`sealink_read` 和 `sealink_control` 使用 `op` 和可选的 `args`。`sealink_batch` 使用[批量操作字段](batch.md)。请勿把模型生成的内容拼进命令行。

   Keep the full assistant message. Feed each call separately to `node examples/local-tool.cjs` through stdin, then close stdin. Use `op` and optional `args` for `sealink_read` and `sealink_control`. Use the [batch fields](batch.md) for `sealink_batch`. Keep model text out of shell commands.

   ```json
   {"id":"call_01","type":"function","function":{"name":"sealink_read","arguments":"{\"op\":\"status\"}"}}
   ```

3. 解析输出，把含 `role`、`tool_call_id` 和 `content` 的工具消息按顺序追加到助手消息之后。每个调用对应一条结果。若 `content` 内含 `error`，先处理错误。进程非零退出时由宿主处理无效输入。  
   Parse stdout and append the returned tool message after the assistant message. Preserve `role`, `tool_call_id` and `content`. Supply one result per call. Handle an `error` inside `content` or a nonzero process exit before continuing.

4. 控制模式下由宿主在列出工具和实际执行时都追加 `--allow-control`，并遵循上述游戏内授权要求。  
   For control, the host must add `--allow-control` when listing **and** executing tools. The same in-game authorization rules apply.

**隐私 / Privacy**　SeaLink 只在本机交换文件。宿主可能将工具结果发送到所选模型服务，包括角色名、坐标或物品信息。请先确认分享范围，保留宿主的调用确认。不要上传 `owner.txt`、`owner.uuid` 或 `link` 目录。  
SeaLink exchanges files locally. Your host may send results such as the player name, coordinates or items to its model provider. Review what you share and keep host confirmations enabled. Keep `owner.txt`, `owner.uuid` and `link` private.
