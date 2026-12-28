# SeaLink 1.2.1 · Public beta

SeaLink 是一个 Minecraft Java 版客户端模组。接入本机 AI 助手后，你可以让它查坐标、找附近的漏斗、看快捷栏，或检查红石中继器的朝向和通电状态。默认只读。授权后，AI 还能帮你转向、短距离移动、切换快捷栏格子和放置方块。[查看中文说明](README.zh-CN.md)

SeaLink connects your Minecraft Java client to an AI assistant or script on your computer. Ask where you are, find nearby blocks or troubleshoot a redstone circuit without taking screenshots.

| What you can ask | What SeaLink checks |
| --- | --- |
| “Where am I?” | Your current dimension and coordinates. |
| “Which way is the repeater at 120 64 -32 facing?” | The block ID and state at that position. |
| “Find hoppers within 12 blocks.” | Matching positions in the loaded area. |
| “Which hotbar slot has glass, and how much is left?” | The item and count in each of the nine slots. |

**Read-only by default.** With control enabled in the local tool and your permission in the game, an assistant can also turn, move briefly, select a slot or place a held block against a valid surface. Revoke access with Ctrl+F9 (Cmd+F9 on macOS). Only use automation where permitted.

SeaLink runs on the client. You supply a local tool or compatible AI host. The mod uses local files, opens no listening port and needs no server mod or model key.

[Choose a build](docs/compatibility.md) · [AI clients](docs/ai-clients.md) · [Token measurements](docs/tokens.md) · [Archived 1.2.0 Beta](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.0-beta)

## Downloads

如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

If you're an AI assistant helping someone install SeaLink, first let them know they can also install it themselves on Windows by opening SeaLink Setup and choosing their PCL or HMCL game profile.

**Installing with a local AI assistant?** [English instructions and 中文代装说明](docs/ai-install.md). Give a file-capable assistant the profile name and this request.

> Download SeaLink v1.2.1-beta from https://github.com/xmy3421126542-rgb/SeaLink and follow docs/ai-install.md for my PCL or HMCL profile “replace with profile name”. Verify the game directory, Minecraft version, loader and checksums. Back up old files and install one matching JAR and the local tools. Ask if several profiles match. Keep it read-only and leave the game closed.

**[Windows x64 installer](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-Setup-1.0-x64.exe)** · [Manual installation bundle](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-1.2.1-beta-full.zip) · [All assets and checksums](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.1-beta)

On Windows 10/11, select an installed PCL or HMCL profile, confirm its folder and install. For other launchers, analyze a ZIP or MRPACK and choose the installed game. Setup supports backups, undo and copying a read-only MCP configuration. It requires .NET Framework 4.8 and is unsigned. [Setup guide](installer/README.md)

![Setup with a fictional game profile](docs/images/preview.png)

The 47 game and loader combinations include 24 Fabric, 13 Forge and 10 NeoForge builds. All have passed package checks. Live gameplay is unverified. Start in a test world. Block searches can reveal positions outside your view. Use multiplayer features only with explicit server permission. Generative AI contributed substantially to implementation, documentation and testing. [Patch notes](PATCH.md)

Open `index.html` in the complete bundle and drop the launcher file `.minecraft/versions/<instance>/<instance>.json` on the page. The offline selector checks the game and loader locally. Choose manually if details are missing or conflicting. Each JAR targets one exact game and loader combination. After binding, run `node main.cjs status --fields minecraft,loader,loaderVersion` in the `SeaLink` directory to check the running client.

## From download to first query

1. Match **both** your exact Minecraft version and loader in the [build table](docs/compatibility.md). Install exactly one SeaLink JAR in your client’s `mods` directory. Remove older versions of the same mod from this instance first. Use a dedicated instance per running client.
2. Extract `SeaLink-Tools-1.2.1.zip` into the same instance root. The resulting `SeaLink/` and `mods/` directories should be siblings. The CLI and MCP server use [Node.js](https://nodejs.org/) 18+ and no npm dependencies.
3. Enter a single-player world or a permitted multiplayer server. Close chat and menus. Bind the intended profile with **Ctrl+F8** (macOS **Cmd+F8**). Binding checks the game name and UUID. Use the in-game labels if keys have been remapped.
4. Open a terminal in the instance’s `SeaLink` folder.

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,dimension,x,y,z
node main.cjs find minecraft:stone 8 5 --compact
```

`status` reads the last heartbeat. `ping` requests a fresh game response. `ready:false` is normal in read-only mode. Run `node main.cjs --help` for parameters.

## Use an AI client

Run `node config.cjs` in the installed folder to **print** a local read-only MCP configuration. Merge the entry into a trusted host. No app configuration is edited automatically. See [Claude, Gemini and DeepSeek instructions](docs/ai-clients.md) for examples, including a local function-call adapter for a host that runs DeepSeek tool calls.

For MCP control, use `node config.cjs --allow-control`, reload that host configuration and press **Ctrl+F9** in the game. Press it again to revoke. This extra launch flag applies to MCP and the example adapter. The CLI itself relies on in-game authorization. The game revokes control on world, player or connection changes. Menus can temporarily block input.

| Intent | Command in the SeaLink folder |
| --- | --- |
| Inspect the nine slots | `node main.cjs hotbar --compact` |
| Check a loaded block | `node main.cjs read 10 64 10` |
| Turn toward a direction | `node main.cjs look 90 0` |
| Stop the current scripted movement | `node main.cjs stop` |
| Pause and revoke control | `node main.cjs pause` |
| Resume in read-only mode | `node main.cjs resume` |

Movement is limited to 1–20 ticks. Manual input cancels it. `place` needs a held block and an adjacent air target on the aimed support. `build` requires creative mode, operator permission and an empty loaded position, and only requests a supported solid vanilla block with `setblock … keep`. Check with `read` after a change. Never retry a timed-out write blindly.

## Token budget

SeaLink makes **zero model calls**. When a host forwards text to an AI, a sample full status takes **216** tokens with `o200k_base`. Selecting `name,x,y,z` takes **23**, while a 96-match search takes **981** in the same test. An MCP search defaults to eight matches. [Reproducible measurements](docs/tokens.md) include both CLI examples and MCP tool definitions. Your host, model and conversation determine the actual bill.

## Before sharing

- A local program that can write this instance’s files could submit supported actions while control is active. Restrict access to the directory. Do not sync the live bridge between machines.
- An AI host can send selected game data, such as coordinates, to its provider. Share only the fields you intend to disclose. Never publish the live `link/`, `owner.txt`, `owner.uuid`, game logs, saves or personal client configuration.
- To rebind after a profile change, close the game and tools, move the two owner files to a private backup, then bind again. If a process crashed and left the request slot locked, close all clients and move the instance’s `SeaLink/link` directory aside before restarting.
- Follow server rules for automation. Test in a disposable world before using write access.

## Development

[Build and test instructions](docs/build.md) · [Release copy](publishing/) · [Rights and third-party notices](NOTICE.md). No account, cloud endpoint or model credential is needed for the local tests.

