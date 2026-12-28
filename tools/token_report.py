"""Measure the real CLI against a temporary file bridge, without a game or network."""

import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import time
from unittest.mock import patch

import tiktoken
import tiktoken.load


ROOT = Path(__file__).resolve().parents[1]
CLI = ROOT / "SeaLink" / "main.cjs"
REPORT = ROOT / "docs" / "tokens.md"
COMMANDS = [
    "status",
    "status --compact",
    "status --fields name,x,y,z",
    "status --fields online,control,ready",
    "status --fields minecraft,loader,loaderVersion",
    "ping",
    "ping --compact",
    "ping --fields name,x,y,z",
    "read 120 63 -33",
    "read 120 63 -33 --compact",
    "hotbar",
    "hotbar --compact",
    "find minecraft:stone 8 8",
    "find minecraft:stone 8 8 --compact",
    "find minecraft:stone 8 96",
    "find minecraft:stone 8 96 --compact",
]


def load_encodings():
    # Fail on an empty cache instead of letting tiktoken fetch vocabulary files.
    error = SystemExit("Missing vocabulary. Warm the tiktoken cache first. See docs/tokens.md.")
    with patch.object(tiktoken.load, "read_file", side_effect=error):
        return [tiktoken.get_encoding(name) for name in ("o200k_base", "cl100k_base")]


def heartbeat():
    # Preserve the mod's property order, including the optional crosshair field.
    return {
        "version": "1.2.1", "minecraft": "1.21.1", "loader": "NeoForge", "loaderVersion": "21.1.256",
        "protocol": 1, "time": time.time_ns() // 1_000_000,
        "online": True, "multiplayer": False, "paused": False, "control": False,
        "binding": "matched", "session": "fake-bridge-session", "name": "DemoPlayer",
        "dimension": "minecraft:overworld", "mode": "survival", "ready": False, "menu": False,
        "x": 120.25, "y": 64, "z": -32.75, "yaw": 45, "pitch": 80, "health": 20,
        "flying": False, "slot": 1, "hand": "minecraft:stone", "crosshair": "120, 63, -33 up",
    }


def reply_to(request, state):
    if request["session"] != state["session"] or request["dimension"] != state["dimension"]:
        raise ValueError("Wrong bridge context")
    reply = {"id": request["id"]}
    op = request["op"]
    if op == "ping":
        reply["client"] = {k: v for k, v in state.items() if k != "session"}
    elif op == "read":
        reply["state"] = "Block{minecraft:stone}"
    elif op == "hotbar":
        reply["slots"] = [
            "minecraft:stone 64", "minecraft:iron_pickaxe 1", "minecraft:torch 32",
            "minecraft:oak_planks 16", "minecraft:bread 8", "minecraft:water_bucket 1",
            "minecraft:ladder 16", "minecraft:air 0", "minecraft:air 0",
        ]
    elif op == "find":
        block, radius, limit = request["args"]
        if block != "minecraft:stone" or radius != "8":
            raise ValueError("Unexpected search")
        # Start at the lower corner of the radius-8 cube. More than 96 blocks match.
        hits = [f"{x}, {y}, -41" for y in range(56, 64) for x in range(112, 129)]
        reply["matches"] = hits[:int(limit)]
        reply["complete"] = len(hits) <= int(limit)
    else:
        raise ValueError("Unexpected operation")
    reply["ok"] = True
    return reply


def capture(home, command):
    link = home / "link"
    state = heartbeat()
    (link / "status.json").write_text(json.dumps(state), encoding="utf-8")
    request_file = link / "request.json"
    args = ["node", str(CLI), "--home", str(home), *command.split()]
    with subprocess.Popen(
        args, cwd=home, env={**os.environ, "SEALINK_HOME": str(home)},
        stdout=subprocess.PIPE, stderr=subprocess.PIPE,
    ) as child:
        try:
            if not command.startswith("status"):
                deadline = time.monotonic() + 6
                while child.poll() is None and time.monotonic() < deadline:
                    try:
                        raw = request_file.read_text(encoding="utf-8")
                    except (FileNotFoundError, PermissionError):
                        # Windows can expose a destination name before its rename handle closes.
                        time.sleep(0.01)
                        continue
                    request = json.loads(raw)
                    request_file.unlink()
                    reply = reply_to(request, state)
                    temp = link / "reply.tmp"
                    temp.write_text(json.dumps(reply), encoding="utf-8")
                    temp.replace(link / "reply.json")
                    break
            stdout, stderr = child.communicate(timeout=8)
        finally:
            if child.poll() is None:
                child.kill()
                child.wait()
    if child.returncode or stderr:
        raise RuntimeError(f"CLI failed for {command}: {stderr.decode('utf-8')}")
    text = stdout.decode("utf-8")
    if state["session"] in text or '"session"' in text or str(home) in text:
        raise RuntimeError("Unexpected private data in CLI output")
    return text


def count(encoder, text):
    n = len(encoder.encode_ordinary(text))
    level = "低 Low" if n <= 50 else "中 Medium" if n <= 200 else "高 High"
    return f"{n} · {level}"


def render():
    encodings = load_encodings()
    rows = []
    with TemporaryDirectory(prefix="sealink-demo-") as folder:
        home = Path(folder).resolve()
        (home / "link").mkdir()
        (home / "owner.txt").write_text("DemoPlayer", encoding="utf-8")
        (home / "owner.uuid").write_text("00000000-0000-4000-8000-000000000001", encoding="utf-8")
        for command in COMMANDS:
            text = capture(home, command)
            values = " | ".join(count(e, text) for e in encodings)
            rows.append(f"| `{command}` | {values} |")
    tools = json.loads(subprocess.check_output([
        "node", "-e", "const m=require('./SeaLink/mcp.cjs');console.log(JSON.stringify([[m.readTool,m.batchTool(false)],[m.readTool,m.controlTool,m.batchTool(true)]]))"
    ], cwd=ROOT))
    schema_rows = []
    for size, label in [(1, "只读 / Read only"), (2, "读取与控制 / Read and control")]:
        payload = json.dumps({"tools": tools[size-1]}, ensure_ascii=False, separators=(",", ":"))
        values = " | ".join(count(e, payload) for e in encodings)
        schema_rows.append(f"| {label} | {values} |")
    return """# 命令输出的 token 用量 / CLI output tokens

SeaLink 模组和客户端都不调用模型，无需模型账号或 API 密钥。下面的数字只统计一次命令写到标准输出的 JSON（含末尾换行）。如果把结果交给模型，系统提示、历史上下文、命令、工具封装和模型回复还会占用额外的 token。此表只展示示例，不用于计费。

The mod and CLI make no model calls and require no model account or API key. Counts cover one JSON response on stdout, including its final newline. They exclude system prompts, conversation history, commands, tool wrappers and model replies. These examples do not estimate your bill.

## 单次输出 / Per command

运行时在下列命令前加 `node main.cjs`。本例分档为低 ≤ 50、中 51–200、高 > 200。

Prefix each command with `node main.cjs`. The bands for these examples are Low ≤ 50, Medium 51–200 and High > 200.

| 命令 / Command | o200k_base | cl100k_base |
| --- | ---: | ---: |
""" + "\n".join(rows) + """

只看坐标时用 `--fields name,x,y,z`。它会输出单行 JSON，`ping` 从新回复的 `client` 中取值。若所有公开字段都需要，用 `--compact`。搜索时，最后一个数字限制返回条数，`complete: false` 表示结果不完整。

Use `--fields name,x,y,z` for a one-line position report. With `ping`, those fields come from the fresh `client` reply. Use `--compact` to keep all public fields. The last argument of `find` caps the number of returned matches. A `complete` value of `false` means the result is partial.

## MCP 工具定义 / MCP tool definitions

这里单独计算一次紧凑的 `tools/list` 结果，包含工具名、说明、输入格式和注解。宿主可能转换、按需加载或缓存定义，不能把这个数字固定加到每次查询上。

These counts measure one compact `tools/list` result including names, descriptions, input schemas and annotations. A host may transform, lazy-load or cache definitions. This is not a fixed per-call cost.

| 模式 / Mode | o200k_base | cl100k_base |
| --- | ---: | ---: |
""" + "\n".join(schema_rows) + """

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
"""


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true")
    mode.add_argument("--write", action="store_true")
    args = parser.parse_args()
    report = render()
    if args.check:
        if report != REPORT.read_text(encoding="utf-8"):
            raise SystemExit("Token report differs. Run with --write to refresh it.")
        print("OK: token report matches current CLI output")
    elif args.write:
        REPORT.parent.mkdir(exist_ok=True)
        REPORT.write_text(report, encoding="utf-8", newline="\n")
    else:
        sys.stdout.buffer.write(report.encode("utf-8"))
