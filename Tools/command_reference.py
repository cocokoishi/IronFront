"""Render the human reference from the exact catalog embedded in both clients."""
from collections import defaultdict
from pathlib import Path
import argparse

root = Path(__file__).resolve().parents[1]
source = root / "Data" / "Commands.psv"
doc = root / "Docs" / "Commands.md"
options = argparse.ArgumentParser()
options.add_argument("--check", action="store_true")


def reference():
    groups = defaultdict(list)
    aliases = 0
    for raw in source.read_text(encoding="utf-8").splitlines():
        if raw.startswith("#") or not raw:
            continue
        group, usage, summary, example, words = raw.split("|")
        aliases += len(words.split())
        groups[group].append((usage, summary, example, words))
    count = sum(map(len, groups.values()))
    lines = ["# IronFront 指令索引", "",
             f"开发版现有 {count} 条共享命令和 {aliases} 个别名。这里列出的示例用于说明参数，能否执行取决于当前政权、控制权、资源和战争状态。", "",
             "在战局中按反引号或 / 打开控制台。左键条目填入命令，右键条目填入例子。Tab 循环补全，Shift + Tab 反向，方向键上、下调取历史，PageUp、PageDown 翻阅输出，Ctrl + L 清屏。", "",
             "在终端试用 `./ironfront --country GER -c 'help tp' -c 'search 补给' -c 'catalog 指挥'`。脚本、存档与 AI 接口见 [CLI 手册](CLI.md)。", "",
             " · ".join(f"[{g}](#{g})" for g in groups), ""]
    for group, rows in groups.items():
        lines.extend([f"## {group}", "", "| 语法 | 用途 | 示例 | 别名 |", "| --- | --- | --- | --- |"])
        for usage, summary, example, words in rows:
            other = "  ".join(f"`{k}`" for k in words.split())
            lines.append(f"| `{usage}` | {summary} | `{example}` | {other} |")
        lines.append("")
    lines.extend(["## 窗口专用", "",
                  "镜头和界面另有 `goto 卢沟桥`、`mapmode 补给`、`zoom 9`、`tilt 36`、`rotate 45`、`speed 2`、`pause`、`fps`、`clear` 和 `resetview`。单独执行 `tp` 可以开关选中部队后右键瞬移。", "",
                  "这份索引由 `python3 Tools/command_reference.py` 从 [Commands.psv](../Data/Commands.psv) 生成。", ""])
    return "\n".join(lines)


if __name__ == "__main__":
    if options.parse_args().check:
        if reference() != doc.read_text(encoding="utf-8"):
            raise SystemExit("Run python3 Tools/command_reference.py to refresh Docs/Commands.md")
    else:
        doc.write_text(reference(), encoding="utf-8")

