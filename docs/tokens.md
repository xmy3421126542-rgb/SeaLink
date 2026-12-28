# 命令输出的 token 用量 / CLI output tokens

SeaLink 模组和客户端都不调用模型，无需模型账号或 API 密钥。下面的数字只统计一次命令写到标准输出的 JSON（含末尾换行）。如果把结果交给模型，系统提示、历史上下文、命令、工具封装和模型回复还会占用额外的 token。此表只展示示例，不用于计费。

The mod and CLI make no model calls and require no model account or API key. Counts cover one JSON response on stdout, including its final newline. They exclude system prompts, conversation history, commands, tool wrappers and model replies. These examples do not estimate your bill.

## 单次输出 / Per command

运行时在下列命令前加 `node main.cjs`。本例分档为低 ≤ 50、中 51–200、高 > 200。

Prefix each command with `node main.cjs`. The bands for these examples are Low ≤ 50, Medium 51–200 and High > 200.

| 命令 / Command | o200k_base | cl100k_base |
| --- | ---: | ---: |
| `status` | 216 · 高 High | 217 · 高 High |
| `status --compact` | 145 · 中 Medium | 145 · 中 Medium |
| `status --fields name,x,y,z` | 23 · 低 Low | 22 · 低 Low |
| `status --fields online,control,ready` | 13 · 低 Low | 13 · 低 Low |
| `status --fields minecraft,loader,loaderVersion` | 23 · 低 Low | 23 · 低 Low |
| `ping` | 229 · 高 High | 230 · 高 High |
| `ping --compact` | 152 · 中 Medium | 151 · 中 Medium |
| `ping --fields name,x,y,z` | 23 · 低 Low | 22 · 低 Low |
| `read 120 63 -33` | 19 · 低 Low | 19 · 低 Low |
| `read 120 63 -33 --compact` | 14 · 低 Low | 14 · 低 Low |
| `hotbar` | 93 · 中 Medium | 92 · 中 Medium |
| `hotbar --compact` | 68 · 中 Medium | 66 · 中 Medium |
| `find minecraft:stone 8 8` | 101 · 中 Medium | 101 · 中 Medium |
| `find minecraft:stone 8 8 --compact` | 76 · 中 Medium | 75 · 中 Medium |
| `find minecraft:stone 8 96` | 981 · 高 High | 981 · 高 High |
| `find minecraft:stone 8 96 --compact` | 780 · 高 High | 779 · 高 High |

只看坐标时用 `--fields name,x,y,z`。它会输出单行 JSON，`ping` 从新回复的 `client` 中取值。若所有公开字段都需要，用 `--compact`。搜索时，最后一个数字限制返回条数，`complete: false` 表示结果不完整。

Use `--fields name,x,y,z` for a one-line position report. With `ping`, those fields come from the fresh `client` reply. Use `--compact` to keep all public fields. The last argument of `find` caps the number of returned matches. A `complete` value of `false` means the result is partial.

## MCP 工具定义 / MCP tool definitions

这里单独计算一次紧凑的 `tools/list` 结果，包含工具名、说明、输入格式和注解。宿主可能转换、按需加载或缓存定义，不能把这个数字固定加到每次查询上。

These counts measure one compact `tools/list` result including names, descriptions, input schemas and annotations. A host may transform, lazy-load or cache definitions. This is not a fixed per-call cost.

| 模式 / Mode | o200k_base | cl100k_base |
| --- | ---: | ---: |
| 只读 / Read only | 144 · 中 Medium | 141 · 中 Medium |
| 读取与控制 / Read and control | 285 · 高 High | 278 · 高 High |

## 复现 / Reproduce

脚本在临时目录中模拟单人世界的只读心跳与回复，运行实际的 `main.cjs`。示例角色为 `DemoPlayer`，坐标为 `120.25, 64, -32.75`，快捷栏有九格。两次搜索均使用半径 8，同一区域内的石头超过 96 处。玩家名、坐标位数、物品、命中数量或分词器改变时，实际用量也会改变。

The script runs the real `main.cjs` against a simulated read-only single-player world in a temporary folder. It uses `DemoPlayer` at `120.25, 64, -32.75`, nine hotbar slots and more than 96 stone matches within radius 8. Names, coordinate lengths, items, match counts and tokenizer choice affect the totals.

在仓库根目录使用 Node.js 18+ 和 Python 3.10+。前两条命令仅用于准备依赖与词表，首次运行可能联网。已有缓存可直接运行最后一条，测量脚本离线运行，不访问实际游戏目录。

From the repository root, use Node.js 18+ and Python 3.10+. The first two setup commands may download packages and vocabularies. With those cached, run only the last command. The measurement runs offline without accessing your game files.

```sh
python -m pip install tiktoken==0.14.0
python -c "import tiktoken as t; t.get_encoding('o200k_base'); t.get_encoding('cl100k_base')"
python tools/token_report.py
```

添加 `--check` 对照此表，或使用 `--write` 更新本文。Use `--check` to compare against this report or `--write` to regenerate it.
