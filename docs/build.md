# Building and testing / 构建与测试

Use a source checkout, a clean build directory and the official dependency repositories. Keep the tools ZIP and source ZIP separate. Only install one finished runtime mod in a test instance. Do not install a sources JAR or a development JAR.

以下命令从仓库根目录执行。首次 Gradle 构建会下载依赖。发布前请检查[版本清单](compatibility.md)，不要把本地游戏库、映射、存档、实例配置或构建缓存提交到仓库。

## NeoForge 1.21.1

Use JDK 21. The root project targets NeoForge 21.1.256 and includes the Gradle 9.2.1 wrapper. See the [NeoForge 1.21.1 MDK](https://github.com/NeoForgeMDKs/MDK-1.21.1-ModDevGradle).

```sh
sh ./gradlew --no-daemon clean build
```

Windows PowerShell uses `./gradlew.bat --no-daemon clean build`. The mod is in `build/libs`. See the [other NeoForge adapters](../neoforge/README.md) for target-specific source generation and local classpaths.

## Forge

Use JDK 17 through Minecraft 1.20.4 and JDK 21 for the newer targets. Install Python 3.10+ and an independent Gradle 8.12.1 with ForgeGradle 6. Build each target separately. The adapter generates sources from the common implementation and adjusts loader events and legacy game calls. See the [older MDK](https://github.com/MinecraftForge/MinecraftForge/tree/1.20.1/mdk) and [modern Forge project](https://github.com/MinecraftForge/MinecraftForge/tree/1.21.1/mdk).

```sh
gradle -p forge --no-daemon "-Pmc=1.20.1" clean build
```

Choose a target from the Forge column. You can pass `"-Ppython=/absolute/path/to/python"`. Output goes to `forge/build/libs`. Use the reobfuscated artifact through 1.20.4. For 1.20.6, 1.21 and 1.21.1 use Mojang names without reobfuscation. The root Gradle 9 wrapper belongs to the NeoForge and Fabric projects.

## Fabric

Use JDK 21, Python 3.10+ and [the Fabric subproject](../fabric/README.md). Older targets compile with Java 17 bytecode. Fabric Loader is required. Fabric API is not required. Use the remapped JAR from `fabric/build/libs`.

```sh
sh ./gradlew -p fabric --no-daemon "-Pmc=1.21.1" clean build
```

## Tests without a game / 无需启动游戏的测试

```sh
javac --release 17 -encoding UTF-8 -d build/test src/main/java/local/sealink/LocalAccess.java src/main/java/local/sealink/Protocol.java tests/java/AccessTest.java
java -cp build/test local.sealink.AccessTest
node --test tests/cli.test.cjs tests/mcp.test.cjs tests/structure.test.cjs tests/batch.test.cjs
```

For the optional Python tokenizer dependencies and cache preparation, see [token measurements](tokens.md). No model account is involved. Optional GitHub Actions templates under ci/ can be copied to .github/workflows/ to check the primary target and run manual port builds. No workflow publishes releases.

## Acceptance checklist / 实机验收清单

1. Start an isolated instance with the exact game, Java and loader versions. Check the client log and confirm there are no class-loading, remapping or Mixin errors. 用测试存档检查加载和按键冲突。
2. Bind a disposable character, confirm `ping`, `read`, `hotbar`, a capped `find` and rejection of `slot` before authorization. 验证其他角色不能复用绑定。
3. In a flat test area enable control, test short movement, manual interruption, `stop`, pause and resume. Change dimensions and confirm the previous authorization is gone. 检查断线与重连撤权。
4. Confirm the MCP host exposes one read tool by default and two tools only after explicit opt-in. Revoke in the game before closing the host. 验证每个宿主都不会在玩家未授权时执行写操作。
5. Record the exact version, OS, loader, Java, host and test date before marking any row as live-tested. Update the compatibility table only after the smoke tests pass.


## 离线版本选择器 / Offline selector

在源代码根目录运行 `python tools/selector.py /path/to/SeaLink-1.2.1`。目标发布目录应已有 `versions.json` 和 `mods`。脚本先匹配文件名并校验每个 JAR 的 SHA-256，再写入独立的 `index.html`。请保留同一目录内的工具包、源码包与文档，以便页面中的下载链接正常工作。

Run `python tools/selector.py /path/to/SeaLink-1.2.1` against the extracted release folder. It verifies the JAR paths and checksums in `versions.json` and rebuilds the offline page. Keep the relative paths of the ZIPs and docs unchanged.
