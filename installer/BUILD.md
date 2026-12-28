# 构建 SeaLink Setup 1.1 Beta / Rebuilding SeaLink Setup 1.1 Beta

在 Windows x64 上使用 .NET Framework 4.8 与 Python 3.11 或更高版本。以下命令在包含 installer、SeaLink 和 examples 的项目根目录执行。输入中保留旧版工具和 47 个原始客户端包，用于验证与升级测试。实际打包的工具来自同一项目下的白名单文件。两个 JAR 版本均使用 Tools 1.3.0-beta。

Use Windows x64, .NET Framework 4.8 with its csc.exe and WPF assemblies, and Python 3.11 or newer. Run these commands from the extracted source root. Check that these inputs are present before building.

- installer/ contains the 1.1 Beta installer sources.
- SeaLink/ contains the Tools 1.3.0-beta modules main.cjs, config.cjs, detect.cjs, mcp.cjs, batch.cjs and structure.cjs. Use the project sources, never an installed game directory.
- examples/ contains local-tool.cjs and deepseek-tools.json. The builder adjusts the adapter imports for the installed examples directory.
- inputs/1.2.0 contains versions.json, 47 original JARs under mods/, the original mod source archive and the original tools ZIP for compatibility tests. Use the extracted contents of the 1.2.0 full release if needed.

The make_patch script produces the 1.2.1 resources and version patch. It preserves the Java instructions, changes the version constant and updates the loader metadata and translations. The optional third argument generates the original 1.2.1 source tree separately. Leave the current tools sources in place. Both 1.2.0 and 1.2.1 JAR selections ship with the same Tools 1.3.0-beta modules.

Prepare the official [Node.js Windows x64 executable](https://nodejs.org/dist/v24.19.0/win-x64/node.exe) as node/node.exe and the [complete upstream license](https://raw.githubusercontent.com/nodejs/node/v24.19.0/LICENSE) as node/LICENSE.txt, preserving the exact bytes. This source distribution includes LICENSE.txt. Check [upstream checksums](https://nodejs.org/dist/v24.19.0/SHASUMS256.txt). The builder checks both SHA-256 values before embedding the runtime. It does not run Node at build time.

~~~powershell
python installer/make_patch.py inputs/1.2.0 generated/1.2.1 generated/source
python installer/build.py inputs/1.2.0 generated/1.2.1 node build dist/SeaLink-Setup-1.1-beta-x64.exe
~~~

For offline testing use a separate console build. The test app renders pages in memory and checks selection, all 94 combinations of package and release, archive export, tool integrity, same-JAR upgrades, version changes and undo. Run it in a dedicated empty scratch folder. Inspect the PNGs and fixture before discarding this folder. Use --reuse only immediately after building the matching production bundle. Rebuild without it whenever inputs change. The optional --scan flag additionally checks local launcher discovery without installing to an actual profile.

~~~powershell
python installer/build.py inputs/1.2.0 generated/1.2.1 node build build/Smoke.exe --reuse --test
New-Item -ItemType Directory -Path build/qa
Push-Location build/qa
& ..\Smoke.exe
Pop-Location
~~~

The independent fixture suites use temporary directories. Run these from the same project root.

~~~powershell
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
foreach ($test in @('InstallTests','ScanTests','PackTests')) {
    & $csc /nologo /codepage:65001 /r:System.IO.Compression.dll /r:System.Web.Extensions.dll "/out:build\$test.exe" installer\Discovery.cs installer\Installer.cs installer\PackReader.cs "installer\tests\$test.cs"
    if ($LASTEXITCODE) {throw "Build failed"}
    if ($test -eq 'InstallTests') { & ".\build\$test.exe" inputs/1.2.0 } else { & ".\build\$test.exe" }
    if ($LASTEXITCODE) {throw "Test failed"}
}
~~~

No signing key or deployment pipeline is included. The generated app is unsigned. The original SeaLink notices and third-party terms remain in effect. The package contains no game client, mod loader, account files, world saves or actual game instance configurations.
