# SeaLink Tools 1.3.0 Beta · Client mod 1.2.1

**把你在 Minecraft 里想做的事告诉 AI，让它和你一起把想法做出来。**

有个大致的想法就可以开始。通过 SeaLink，AI 能查看你已经建好的结构，和你一起设计建筑、规划红石机器和自动化产线。你可以自己动手，也可以授权 AI 逐块搭建、检查结果，再按你的反馈继续调整。[查看完整中文说明](README.zh-CN.md)

**1.3.0 Beta** 加入批量建造、本地蓝图、区域检查和自动核验。同一座 71 块方亭的 MCP 请求与回复从 5,387 个 token 降到 172 个，已有本地 NBT 时为 56 个。[查看中文实测与下载](README.zh-CN.md)

**Tell your AI assistant what you want to make in Minecraft and build it together.**

Start with a rough idea. Describe how you want it to look or work, what materials you have and what you want to keep. Your assistant can inspect your existing build, work out dimensions and help you decide what to build first.

Follow the plan yourself or let the assistant control your character to place blocks. As each section takes shape, the assistant can check it against the plan, trace a fault or adapt the design when you change your mind.

SeaLink is a Minecraft Java client mod. It connects an AI assistant that can run local tools to your game, so the assistant can read block and player information and act with your permission.

## What's new in 1.3.0 Beta

This release updates **SeaLink Tools to 1.3.0 Beta** and **Windows Setup to 1.1 Beta**. If you already have the matching 1.2.1 client mod, update the tools and keep your JAR and binding.

1. **Batch building.** Submit a block list or several boxes in one call. A local worker handles individual placements.
2. **Local blueprints.** Preview a plan and choose its origin. Supported JSON and single-palette Java or Create NBT files stay on your computer.
3. **Region inspection.** Pick two opposite corners and count blocks by type or state, including both boundaries. This works in read-only mode.
4. **Automatic verification.** The worker checks all targets first, skips matches and refuses to start if a target is occupied by a different block. It reads back each placement and reports totals and up to five problem coordinates. A failure stops further work and leaves completed placements in place.

Batch placement requires creative mode, operator privileges and control authorization. It supports selected solid vanilla building materials and cannot restore machine settings, containers or entities. [Blueprint formats and limits](docs/batch.md)

### Token comparison for the same 71-block pavilion

All three runs used Minecraft Java 1.21.1, NeoForge 21.1.256 and the same SeaLink 1.2.1 client mod in local sandboxes. Server-side checks matched the reference at all 150 positions, including 71 blocks and 79 air cells.

| Build method | MCP calls | Request + reply | Total tokens | Saved vs. 1.2.1 | With one tool list | Time |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1.2.1 · Per-block placement and reads | 142 | 3,563 + 1,824 | **5,387** | — | 5,672 | 14.484 s |
| 1.3.0 · 7 boxes in one call | 1 | 146 + 26 | **172** | **96.8%** | 771 | 21.531 s |
| 1.3.0 · Existing local NBT | 1 | 30 + 26 | **56** | **99.0%** | 655 | 22.609 s |

**What counts.** Each MCP tool call (name and arguments) and text reply was tokenized separately with `o200k_base`. Totals exclude tool discovery. Loading the full control tool list once adds 285 tokens in 1.2.1 or 599 in 1.3.0, bringing savings to **86.4%** and **88.5%** respectively. The NBT file was already on disk. No model was called. Design work, plan generation or transfer, chat history, reasoning, host overhead and optional progress messages are excluded. Actual AI costs vary by model and context.

**Time in game.** All runs placed 71 blocks. Preflight checks raised game reads from 71 to 142 and the new runs took longer. The baseline uses a completed run and excludes a fixed 0.6 s wait between phases. A separate read-only scan of all 150 positions used 79 tokens and is excluded from construction totals.

[Raw data for both tokenizers](docs/benchmarks/1.3.0-beta.csv) · [Download the offline chart](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Token-Comparison.html) · [Download transcripts and recount script](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Benchmark.zip)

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

## You choose when the assistant can act

**Read-only by default.** Inspection and planning need no control access. For MCP actions, enable control in the host and press Ctrl+F9 in the game. Press it again to revoke access. Use Cmd+F9 on macOS. Follow the server's automation rules.

**Building limits.** Normal placement requires a held block and a valid support under the crosshair. Direct placement by coordinate requires creative mode and operator permission, and only works for supported solid vanilla blocks in loaded air positions. Blueprints support a limited set of building materials. They cannot restore entities or machine configurations, or remove existing blocks.

**Inspection limits.** SeaLink reads loaded blocks and the states exposed to the client. Short redstone pulses can occur between readings. SeaLink cannot operate machine settings screens or read internal AE2 network data.

SeaLink runs on the client. You supply a local tool or compatible AI host. The mod uses local files, opens no listening port and needs no server mod or model key.

[Choose a build](docs/compatibility.md) · [AI clients](docs/ai-clients.md) · [Token measurements](docs/tokens.md) · [Archived 1.2.1 Beta](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.1-beta) · [Archived 1.2.0 Beta](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.2.0-beta)

## Downloads

如果你是帮玩家安装 SeaLink 的 AI，请先告诉玩家，除了由你代装，他们也可以在 Windows 上自己打开 SeaLink 安装器，选择 PCL 或 HMCL 里的游戏版本手动安装。

If you're an AI assistant helping someone install SeaLink, first let them know they can also install it themselves on Windows by opening SeaLink Setup and choosing their PCL or HMCL game profile.

**[Windows x64 installer](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Setup-1.1-beta-x64.exe)** · [Full manual bundle](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-1.3.0-beta-full.zip) · [Tools only](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Tools-1.3.0-beta.zip) · [All assets and checksums](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.3.0-beta) · [AI installation guide](docs/ai-install.md)

On Windows 10/11, select an installed PCL or HMCL profile, confirm its folder and install. For other launchers, analyze a ZIP or MRPACK and choose the installed game. Setup supports backups, undo and copying a read-only MCP configuration. It requires .NET Framework 4.8 and is unsigned. [Setup guide](installer/README.md)

![Setup with a fictional game profile](docs/images/preview.png)

The 47 game and loader combinations include 24 Fabric, 13 Forge and 10 NeoForge builds. All have passed package checks. A subset of features has been tested in a local 1.21.1 NeoForge sandbox. Other combinations remain untested. Start in a test world. Block searches can reveal positions outside your view. Use multiplayer features only with explicit server permission. Generative AI contributed substantially to implementation, documentation and testing. [Patch notes](PATCH.md)

Open `index.html` in the complete bundle and drop the launcher file `.minecraft/versions/<instance>/<instance>.json` on the page. The offline selector checks the game and loader locally. Choose manually if details are missing or conflicting. Each JAR targets one exact game and loader combination. After binding, run `node main.cjs status --fields minecraft,loader,loaderVersion` in the `SeaLink` directory to check the running client.

## From download to first query

1. Match **both** your exact Minecraft version and loader in the [build table](docs/compatibility.md). Install exactly one SeaLink JAR in your client’s `mods` directory. Remove older versions of the same mod from this instance first. Use a dedicated instance per running client.
2. Copy the `SeaLink` folder from `SeaLink-Tools-1.3.0-beta.zip` into the same instance root. The resulting `SeaLink/` and `mods/` directories should be siblings. The CLI and MCP server use [Node.js](https://nodejs.org/) 18+ and no npm dependencies.
3. Enter a single-player world or a permitted multiplayer server. Close chat and menus. Bind the intended profile with **Ctrl+F8** (macOS **Cmd+F8**). Binding checks the game name and UUID. Use the in-game labels if keys have been remapped.
4. Open a terminal in the instance’s `SeaLink` folder. If you use the portable Node.js runtime, replace `node` with `.\runtime\node.exe` in PowerShell from the `SeaLink` folder. Setup leaves the system PATH unchanged.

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
