## What's new in 1.3.0 Beta

This release updates **SeaLink Tools to 1.3.0 Beta** and **Windows Setup to 1.1 Beta**. If you already have the matching 1.2.1 client mod, update the tools and keep your JAR and binding.

1. **Batch building.** Submit a block list or several boxes in one call. A local worker handles individual placements.
2. **Local blueprints.** Preview a plan and choose its origin. Supported JSON and single-palette Java or Create NBT files stay on your computer.
3. **Region inspection.** Pick two opposite corners and count blocks by type or state, including both boundaries. This works in read-only mode.
4. **Automatic verification.** The worker checks all targets first, skips matches and refuses to start if a target is occupied by a different block. It reads back each placement and reports totals and up to five problem coordinates. A failure stops further work and leaves completed placements in place.

Batch placement requires creative mode, operator privileges and control authorization. It supports selected solid vanilla building materials and cannot restore machine settings, containers or entities. [Blueprint formats and limits](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/batch.md)

### Token comparison for the same 71-block pavilion

All three runs used Minecraft Java 1.21.1, NeoForge 21.1.256 and the same SeaLink 1.2.1 client mod in local sandboxes. Server-side checks matched the reference at all 150 positions, including 71 blocks and 79 air cells.

| Build method | MCP calls | Request + reply | Total tokens | Saved vs. 1.2.1 | With one tool list | Time |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1.2.1 · Per-block placement and reads | 142 | 3,563 + 1,824 | **5,387** | — | 5,672 | 14.484 s |
| 1.3.0 · 7 boxes in one call | 1 | 146 + 26 | **172** | **96.8%** | 771 | 21.531 s |
| 1.3.0 · Existing local NBT | 1 | 30 + 26 | **56** | **99.0%** | 655 | 22.609 s |

**What counts.** Each MCP tool call (name and arguments) and text reply was tokenized separately with `o200k_base`. Totals exclude tool discovery. Loading the full control tool list once adds 285 tokens in 1.2.1 or 599 in 1.3.0, bringing savings to **86.4%** and **88.5%** respectively. The NBT file was already on disk. No model was called. Design work, plan generation or transfer, chat history, reasoning, host overhead and optional progress messages are excluded. Actual AI costs vary by model and context.

**Time in game.** All runs placed 71 blocks. Preflight checks raised game reads from 71 to 142 and the new runs took longer. The baseline uses a completed run and excludes a fixed 0.6 s wait between phases. A separate read-only scan of all 150 positions used 79 tokens and is excluded from construction totals.

[Raw data for both tokenizers](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/benchmarks/1.3.0-beta.csv) · [Download the offline chart](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Token-Comparison.html) · [Download transcripts and recount script](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Benchmark.zip)

**[Windows x64 installer](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Setup-1.1-beta-x64.exe)** · [Full manual bundle](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-1.3.0-beta-full.zip) · [Tools only](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Tools-1.3.0-beta.zip) · [All assets and checksums](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.3.0-beta) · [AI installation guide](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/ai-install.md)

The unsigned Windows installer requires .NET Framework 4.8. For manual installation, use just one JAR matching your game version and loader from the full bundle. Only NeoForge 1.21.1 has partial gameplay testing.
