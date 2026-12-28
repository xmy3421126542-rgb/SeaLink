# SeaLink 1.2.1 · Beta

**This is a beta release.** Version 1.2.1 supports single-player worlds and multiplayer servers. It includes local MCP tools, a DeepSeek function adapter example, field selection and configurable search limits. Local regression tests use simulated game data. Live gameplay testing across the version matrix remains outstanding. Start with a read-only check in a backed-up world.

Open `index.html` in the complete bundle and drop the launcher file `.minecraft/versions/<instance>/<instance>.json` on the page. The offline selector checks the game and loader locally. Choose manually if details are missing or conflicting. Each JAR targets one exact game and loader combination. After binding, run `node main.cjs status --fields minecraft,loader,loaderVersion` in the `SeaLink` directory to check the running client.

## Downloads and upgrades

| Asset | Purpose |
| --- | --- |
| Matching SeaLink JAR | Choose one exact game and loader match from `docs/compatibility.md` and install it in the client’s `mods` folder |
| `SeaLink-Tools-1.2.1.zip` | Local CLI and tools for Node.js 18+ |
| `SeaLink-1.2.1-source.zip` | Optional source code and development files |

Fabric, Forge and NeoForge builds cover selected releases in the 1.19, 1.20 and 1.21 families. Choose only a listed combination. Use [Java 17](https://www.minecraft.net/en-us/article/caves---cliffs--part-ii-out-today-java) before 1.20.5 and [Java 21 from 1.20.5 onward](https://feedback.minecraft.net/hc/en-us/articles/26136167989005-Minecraft-Java-Edition-1-20-5-Armored-Paws).

To upgrade, exit the game and stop local scripts. Back up the old files, move the previous SeaLink JAR out of `mods` and extract the tools’ `SeaLink` folder next to `mods`. Keep existing binding files. For a new installation, close menus in-game and bind your character with Ctrl+F8 or Cmd+F8 on macOS.

## Connection check and output sizes

Run these commands in the instance’s `SeaLink` folder. `status` reads the local heartbeat, while `ping` requests a live reply.

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,x,y,z
node main.cjs find minecraft:stone 8 8 --compact
```

| Simulated CLI output | o200k_base | cl100k_base |
| --- | ---: | ---: |
| `ping` | 229 | 230 |
| `ping --compact` | 152 | 151 |
| `ping --fields name,x,y,z` | 23 | 22 |
| Radius-8 stone search, 8 hits, compact | 76 | 75 |
| Same search, 96 hits, compact | 780 | 779 |

These examples count tokens in command output only. They exclude model context, tool wrappers and replies. Actual counts depend on your data. For reproduction steps, see `docs/tokens.md`. The figures do not estimate charges.

## Integrations and control

- Read-only by default. `sealink_read` exposes connection checks, block reads, nearby searches and hotbar contents. `find` supports a radius of 1–20 blocks and up to 96 hits. MCP and the function adapter default to eight hits.
- See `docs/ai-clients.md` for Claude Desktop, Claude Code, Gemini CLI and DeepSeek host examples. Use a host that runs local stdio MCP or executes DeepSeek Chat Completions function calls. To expose `sealink_control`, add `--allow-control` to the host’s startup arguments.
- Grant in-game control with Ctrl+F9 or Cmd+F9 on macOS. Scripts can adjust your view, select slots 1–9, move or jump for 1–20 ticks. `place` uses a held block on the air space adjacent to the targeted solid face. `build` requires creative mode and command permission level 2 or higher. It requests one eligible solid vanilla block in an air space. After a timeout, verify with `read` before retrying.
- `stop` only halts scripted movement. Revoke access with the control shortcut or `node main.cjs pause`. Use `node main.cjs resume` to restore read-only mode.

While control is enabled, local programs with write access to the instance can submit requests. Use trusted scripts and follow server rules. SeaLink makes no model calls and needs no API key. Your host may forward results to a model provider. When reporting issues, include the game version, loader, Java version, steps to reproduce and redacted errors. Keep `owner.txt`, `owner.uuid` and the `link` folder private.
