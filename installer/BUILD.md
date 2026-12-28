# 构建 SeaLink Setup / Rebuilding SeaLink Setup

Use Windows x64, .NET Framework 4.8 with its csc.exe and WPF assemblies, and Python 3.11 or newer. Use the SeaLink-Setup-1.0-source.zip release attachment for the complete build inputs. Run these commands from that extracted project root. Build inputs are in inputs/1.2.0, including the original mod source archive, tools and 47 JARs. The installer sources are in installer/. The make_patch script verifies each original artifact and emits the 1.2.1 resource and version patch. It preserves the Java instructions, changes the version constant and updates the loader metadata and translations. The third argument also creates a corresponding mod source tree.

Prepare the official [Node.js Windows x64 executable](https://nodejs.org/dist/v24.19.0/win-x64/node.exe) as node/node.exe and the [complete upstream license](https://raw.githubusercontent.com/nodejs/node/v24.19.0/LICENSE) as node/LICENSE.txt, preserving the exact bytes. This source distribution includes LICENSE.txt. Check [upstream checksums](https://nodejs.org/dist/v24.19.0/SHASUMS256.txt). The builder checks both SHA-256 values before embedding the runtime. It does not run Node at build time.

~~~powershell
python installer/make_patch.py inputs/1.2.0 generated/1.2.1 generated/source
python installer/build.py inputs/1.2.0 generated/1.2.1 node build dist/SeaLink-Setup-1.0-x64.exe
~~~

For offline testing use a separate console build. The test app never shows the setup window. It renders the pages in memory, tests selection, checks all 94 combinations of package and release, verifies archive export and performs installation, version changes and undo in a newly created subdirectory. Run it in a dedicated empty scratch folder. Inspect the PNGs and fixture before discarding this folder. The optional --scan flag additionally checks local launcher discovery without installing to an actual profile.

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
