# SeaLink Tools 1.3.0 Beta · Client mod 1.2.1

**把你在 Minecraft 里想做的事告诉 AI，让它和你一起把想法做出来。**

有个大致的想法就可以开始。通过 SeaLink，AI 能查看你已经建好的结构，和你一起设计建筑、规划红石机器和自动化产线。你可以自己动手，也可以授权 AI 逐块搭建、检查结果，再按你的反馈继续调整。[查看完整中文说明](README.zh-CN.md)

**Tell your AI assistant what you want to make in Minecraft and build it together.**

Start with a rough idea. Describe how you want it to look or work, what materials you have and what you want to keep. Your assistant can inspect your existing build, work out dimensions and help you decide what to build first.

Follow the plan yourself or let the assistant control your character to place blocks. As each section takes shape, the assistant can check it against the plan, trace a fault or adapt the design when you change your mind.

SeaLink is a Minecraft Java client mod. It connects an AI assistant that can run local tools to your game, so the assistant can read block and player information and act with your permission.

## From design to construction and testing

| Task | How the assistant can help |
| --- | --- |
| **Develop a design** | Compare approaches against your goals, space and materials. Prepare a materials list and break construction into stages. |
| **Plan and build structures** | Use an existing structure as a reference, calculate coordinates and elevations, and check for obstructions. With permission, build frames and platforms in sections and fill gaps. |
| **Align and inspect schematics** | Use dimensions, orientation and section data you supply to work out placement offsets. Compare the build with the plan to locate misaligned seams, height differences and missing blocks. |
| **Build redstone machines** | Plan power, timing and control circuits around start conditions, run times and cooldowns. With permission, place supports and compatible components, then verify their orientation. |
| **Troubleshoot redstone** | Trace dust power levels, torch states, repeater directions and delay settings. Compare readings before and after activation to investigate gaps, unwanted power and timing issues. |
| **Inspect modded production lines** | Check Create and AE2 block positions, orientation and exposed connection states against a layout. Trace the physical routes for power, item inputs and collection to locate missing or misplaced parts. |
| **Survey the area and check materials** | Read your dimension, coordinates, view direction and targeted block. Search loaded surroundings and inspect item types and counts across all nine hotbar slots. |
| **Control your character** | With permission, move briefly, jump, turn, select a slot, place a held block or stop scripted movement. |

## Local construction and inspection

Submit blocks, boxes or a supported local NBT or JSON blueprint in one call. The worker checks targets, skips matches, places blocks and verifies them. The assistant gets a short summary with any exceptions. Inspect an inclusive region by block type or state. See [batch tools](docs/batch.md).

## You choose when the assistant can act

**Read-only by default.** Inspection and planning need no control access. For MCP actions, enable control in the host and press Ctrl+F9 in the game. Press it again to revoke access. Use Cmd+F9 on macOS. Follow the server's automation rules.

**Building limits.** Normal placement requires a held block and a valid support under the crosshair. Direct placement by coordinate requires creative mode and operator permission, and only works for supported solid vanilla blocks in loaded air positions. Blueprints support a limited set of building materials. They cannot restore entities or machine configurations, or remove existing blocks.

**Inspection limits.** SeaLink reads loaded blocks and the states exposed to the client. Short redstone pulses can occur between readings. SeaLink cannot operate machine settings screens or read internal AE2 network data.

SeaLink runs on the client. You supply a local tool or compatible AI host. The mod uses local files, opens no listening port and needs no server mod or model key.

[Choose a build](docs/compatibility.md) · [AI clients](docs/ai-clients.md) · [Token measurements](docs/tokens.md) · [Archived 1.2.0 Beta](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.0-beta)

## Downloads

如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

If you're an AI assistant helping someone install SeaLink, first let them know they can also install it themselves on Windows by opening SeaLink Setup and choosing their PCL or HMCL game profile.

**Local beta.** Use Setup 1.1 Beta or the Tools 1.3.0-beta archive delivered with this checkout. The public download links below still point to the previous release.

**[Windows x64 installer](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-Setup-1.0-x64.exe)** · [Manual installation bundle](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.2.1-beta/SeaLink-1.2.1-beta-full.zip) · [All assets and checksums](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.1-beta)

On Windows 10/11, select an installed PCL or HMCL profile, confirm its folder and install. For other launchers, analyze a ZIP or MRPACK and choose the installed game. Setup supports backups, undo and copying a read-only MCP configuration. It requires .NET Framework 4.8 and is unsigned. [Setup guide](installer/README.md)

![Setup with a fictional game profile](docs/images/preview.png)

The 47 game and loader combinations include 24 Fabric, 13 Forge and 10 NeoForge builds. All have passed package checks. A subset of features has been tested in a local 1.21.1 NeoForge sandbox. Other combinations remain untested. Start in a test world. Block searches can reveal positions outside your view. Use multiplayer features only with explicit server permission. Generative AI contributed substantially to implementation, documentation and testing. [Patch notes](PATCH.md)

Open `index.html` in the complete bundle and drop the launcher file `.minecraft/versions/<instance>/<instance>.json` on the page. The offline selector checks the game and loader locally. Choose manually if details are missing or conflicting. Each JAR targets one exact game and loader combination. After binding, run `node main.cjs status --fields minecraft,loader,loaderVersion` in the `SeaLink` directory to check the running client.

## From download to first query

1. Match **both** your exact Minecraft version and loader in the [build table](docs/compatibility.md). Install exactly one SeaLink JAR in your client’s `mods` directory. Remove older versions of the same mod from this instance first. Use a dedicated instance per running client.
2. Copy the `SeaLink` folder from `SeaLink-Tools-1.3.0-beta.zip` into the same instance root. The resulting `SeaLink/` and `mods/` directories should be siblings. The CLI and MCP server use [Node.js](https://nodejs.org/) 18+ and no npm dependencies.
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

