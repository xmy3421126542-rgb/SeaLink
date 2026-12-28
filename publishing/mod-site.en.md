# SeaLink 1.2.1 beta

Ask a local script what you’re holding, check your coordinates or find stone near your feet. SeaLink answers through local files on your Minecraft Java Edition client. Run the command line directly or connect a tool-capable AI host. Single-player worlds and multiplayer servers start in read-only mode.

**This is a beta.** Local tests use simulated game replies. The full version matrix has yet to be verified in live gameplay. Try it in a backed-up world first and follow each server’s rules.

Open `index.html` in the complete bundle and drop the launcher file `.minecraft/versions/<instance>/<instance>.json` on the page. The offline selector checks the game and loader locally. Choose manually if details are missing or conflicting. Each JAR targets one exact game and loader combination. After binding, run `node main.cjs status --fields minecraft,loader,loaderVersion` in the `SeaLink` directory to check the running client.

## Pick the right files

1. Match both your exact game version and loader in `docs/compatibility.md`. The matrix covers selected releases in the 1.19, 1.20 and 1.21 families across Fabric, Forge and NeoForge. Install one matching SeaLink JAR in the client instance’s `mods` folder. The server needs no installation.
2. Use [Java 17](https://www.minecraft.net/en-us/article/caves---cliffs--part-ii-out-today-java) for listed versions before 1.20.5 and [Java 21 from 1.20.5 onward](https://feedback.minecraft.net/hc/en-us/articles/26136167989005-Minecraft-Java-Edition-1-20-5-Armored-Paws). Check the matrix for loader requirements and dependencies.
3. Extract the `SeaLink` folder from `SeaLink-Tools-1.3.0-beta.zip` next to `mods`. Scripts require Node.js 18 or later. The optional `SeaLink-1.3.0-beta-source.zip` contains the source code.

## Try a first query

Enter a world, close chat and menus, check your character and press **Ctrl+F8** to bind it. Use **Cmd+F8** on macOS. SeaLink checks both the player name and UUID. Run these commands in the instance’s `SeaLink` folder.

```sh
node main.cjs status --fields online,control,ready
node main.cjs ping --fields name,x,y,z
node main.cjs find minecraft:stone 8 8 --compact
```

The first command checks the connection. The second asks for your live position. The third searches a radius-8 cube and returns up to eight stone matches. `find` accepts a radius of 1–20 blocks and returns up to 96 hits. Use `hotbar` for all nine slots and `read X Y Z` for a block at a loaded position.

## Granting control

Press **Ctrl+F9** in-game (**Cmd+F9** on macOS) to allow control. Any local program with write access to the instance folder can then submit requests. Use trusted programs only. Once menus are closed and your character can act, scripts can adjust your view, select slots 1–9, move forward, back or sideways, or jump for 1–20 game ticks per request.

- `place` requires a block in your main hand. Aim at a solid support face. The target must be the adjacent air block.
- `build` requires creative mode and command permission level 2 or higher. Each request can place one eligible solid vanilla block into air. Check the result with `read`, especially after a timeout.

`stop` only halts scripted movement. Press the control shortcut again to revoke access. Running `node main.cjs pause` pauses the link and revokes control. Running `node main.cjs resume` restores read-only access.

## Using an AI host

Claude Desktop, Claude Code, Gemini CLI and other hosts with local stdio MCP support can start `mcp.cjs`. DeepSeek Chat Completions hosts can use the included local function adapter. Both default to read-only. Control requires the host’s `--allow-control` flag and the player’s in-game grant.

In a simulated sample, `o200k_base` counted 229 tokens for a full `ping` response and 23 for `name,x,y,z` alone. These counts cover one CLI response. Data varies, and model context, tool wrappers and model replies add to usage. See `docs/tokens.md`.

SeaLink opens no listening port, calls no model and needs no model key. Your AI host may forward results to a model provider. Review what you share, including player names and coordinates. Share original downloads and keep your local `owner.txt`, `owner.uuid` and `link` folder private.
