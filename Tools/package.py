#!/usr/bin/env python3
"""Export native GUI and command-line packages, including third-party notices."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
PRESETS = {"linux-arm64": "Linux ARM64", "linux-x64": "Linux x64", "win-x64": "Windows x64"}


def resolve(variable, names):
    if os.environ.get(variable):
        return os.environ[variable]
    for name in names:
        if (ROOT / name).is_file():
            return str(ROOT / name)
    for name in names:
        if shutil.which(name):
            return name
    raise SystemExit("Set " + variable + " to the executable path")


def run(*args):
    print(">", *args, flush=True)
    subprocess.run(args, cwd=ROOT, check=True)


def source_url():
    upstream = "https://github.com/cocokoishi/IronFront"
    try:
        rev = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT,
                                      stderr=subprocess.DEVNULL, text=True).strip()
        return upstream + "/tree/" + rev
    except (FileNotFoundError, subprocess.CalledProcessError):
        return upstream


def add_docs(dst, windows):
    manuals = dst / "Docs"
    manuals.mkdir()
    figures = set()
    for guide in (ROOT / "Docs").glob("*.md"):
        shutil.copy2(guide, manuals)
        figures.update(re.findall(r"\(Screenshots/([A-Za-z0-9_.-]+\.png)\)", guide.read_text(encoding="utf-8")))
    # Keep embedded figures usable offline without shipping the gallery.
    (manuals / "Screenshots").mkdir()
    for name in sorted(figures):
        shutil.copy2(ROOT / "Docs" / "Screenshots" / name, manuals / "Screenshots")
    shutil.copytree(ROOT / "Docs" / "Experiments", manuals / "Experiments")
    (dst / "Tools").mkdir(exist_ok=True)
    shutil.copy2(ROOT / "Tools" / "agent.py", dst / "Tools" / "agent.py")
    notices = dst / "Licenses"
    shutil.copytree(ROOT / "Docs" / "Licenses", notices)
    for font in (ROOT / "Assets" / "Type").glob("*-OFL.txt"):
        shutil.copy2(font, notices)
    shutil.copy2(ROOT / "Docs" / "Assets.md", notices)
    shutil.copy2(ROOT / "LICENSE", dst / "LICENSE.txt")
    cli = "ironfront-cli.exe" if windows else "./ironfront-cli"
    gui = "IronFront.exe" if windows else "./IronFront"
    source = source_url()
    (dst / "开始游戏.txt").write_text(f"""IRONFRONT · 铁锋

完整解压后，启动 {gui}。请保留同目录下的 .pck 文件和 data_IronFront 目录。
主菜单点「立即参战」可从平津、波兰、低地或东线的交战双方接手。先保持暂停，点右侧简报「发起攻势」或「主力」，再按空格。
第一次游玩也可以先点「战术演练」。进入地图后按 F12 查看操作。
空格暂停，滚轮缩放，中键拖动，左键点选或框选军队，右键行军或进攻。
G 拉近部队，F11 收起界面，Shift 加中键拖动环视，右键回到指挥。地图上的双箭头表示推进，圆形火力标记表示交战。
Shift + 句点走一小时，句点走一天。选中待发部队可约定拂晓出发。
F9 打开电讯，N 看最新一期。要闻和军政日志分栏，Ctrl + F 检索。
Z 左键点邻国或右键拖前线，X 拖进攻线，Shift + X 指定突破方向。Enter 执行或暂停，Shift + Enter 黎明出击。
Shift + 右键追加行军或纵深目标，Ctrl + 右键支援。拖动地图上的编号调整目标。H 停止，Ctrl + Enter 归队。
S 在多选时选一半，单选驻军时抽调一师。Shift + J 组建军团。F6 查看参谋部战线。
Q 打开内阁，K 查看战斗，Ctrl + I 打开补给线。F1 恢复政区图。
E 打开外交，点「谈判」查阅条款，「援助」选择线路。R 打开贸易，再选「合同」查看货单。
U 打开陆军司令部，在「守备 → 敌后联络」中查看抵抗、空运和复国安排。
按反引号或 / 打开控制台，输入 talks YUG 或 agenda。输入命令时用 Tab 补全，F1 查帮助。
Ctrl + F5 快存，Ctrl + L 快读，Esc 返回上一级。Alt + L 切换中英文国名。
若需要强制指定静音驱动，可在终端启动 {gui} --audio-driver Dummy
直接接管中国可使用 {gui} -- --country CHI
无独立显卡时可降低画质。Linux 桌面可尝试 LIBGL_ALWAYS_SOFTWARE=1 ./IronFront -- --quality 0

独立命令行不需要图形桌面。
{cli} --country CHI
{cli} --opening poland --tag GER -c "opening status" -c "plans"
{cli} --observe -c "until 1941-06-01 09:00" -c "wars" -c "news 8"
{cli} --country CHI --hours 6 -c "tile 600" -c "journal 8"
{cli} --jsonl
在命令行输入 help 查询更多指令。安装 Python 3 后可选用附带的命令行示例。
python Tools/agent.py --opening poland --tag GER --months 1 --save staff.save

离线手册（用文本编辑器或 Markdown 阅读器打开）
Docs/CampaignOpenings.md  立即参战
Docs/ArmyOrders.md  组建军团、标绘和修改战线
Docs/FieldCommand.md  从选军到战报
Docs/Rivers.md  地图河流、工兵和补给
Docs/Newsroom.md  要闻门槛和报道来源
Docs/Balkans.md  巴尔干的交涉和占领
Docs/Resistance.md  敌后空运与恢复政府
Docs/ChinaCampaign.md  华北、淞沪与内迁
Docs/Indochina.md  跨境援助、进驻与禁运
Docs/Commands.md  完整指令索引
Docs/CLI.md  终端与 AI 接口
Docs/Experiments/README.md  交战结果、对照数据和复现方法
更多图示、数据表和更新说明见下方源码链接。

建议从 1936 年新开局体验全部改动。载入旧档前请先备份，并另存到新槽位。

Source / 源码与手册
{source}

GPL-3.0. See LICENSE.txt and Licenses/ for engine, runtime, font and data credits.
Godot Engine https://godotengine.org/license/
""", encoding="utf-8-sig")


def package(sdk, godot, rid, out):
    windows = rid.startswith("win")
    suffix = ".exe" if windows else ""
    target = out / ("IronFront-" + rid + ".zip")
    with tempfile.TemporaryDirectory(dir=ROOT / "build", prefix=".export-") as tmp:
        work = Path(tmp)
        stage = work / "IronFront"
        stage.mkdir()
        exe = stage / ("IronFront" + suffix)
        run(godot, "--headless", "--export-release", PRESETS[rid], str(exe))
        gui_data = next(stage.glob("data_IronFront_*"), None)
        if not exe.is_file() or not (stage / "IronFront.pck").is_file() or not gui_data or not (gui_data / "IronFront.dll").is_file():
            raise SystemExit(f"Incomplete export for {rid}")
        run(sdk, "publish", "Cli/IronFront.Cli.csproj", "-c", "Release", "-r", rid,
            "--self-contained", "true", "-p:PublishSingleFile=true",
            "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:EnableCompressionInSingleFile=true",
            "-p:DebugType=None", "--nologo", "-o", str(work / "cli"))
        cli = stage / ("ironfront-cli" + suffix)
        shutil.copy2(work / "cli" / ("IronFront.Cli" + suffix), cli)
        if not windows:
            exe.chmod(0o755)
            cli.chmod(0o755)
        add_docs(stage, windows)
        archive = work / target.name
        with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
            for asset in sorted(stage.rglob("*")):
                if asset.is_file() and asset.suffix not in {".pdb", ".tmp", ".log"}:
                    z.write(asset, str(asset.relative_to(work)))
        with archive.open("rb") as f:
            digest = hashlib.sha256()
            for block in iter(lambda: f.read(2 ** 20), b""):
                digest.update(block)
        out.mkdir(exist_ok=True, parents=True)
        shutil.move(archive, target)
        target.with_suffix(".zip.sha256").write_text(digest.hexdigest() + "  " + target.name + "\n")
        print("Built", target, target.stat().st_size, digest.hexdigest(), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("targets", choices=PRESETS, nargs="+")
    parser.add_argument("--output", type=Path, default=ROOT / "dist")
    args = parser.parse_args()
    godot = resolve("GODOT", ("godot", "godot4"))
    sdk = resolve("DOTNET", ("dotnet",))
    (ROOT / "build").mkdir(exist_ok=True)
    run(sdk, "build", "IronFront.csproj", "--nologo")
    run(godot, "--headless", "--import")
    for rid in dict.fromkeys(args.targets):
        package(sdk, godot, rid, args.output.resolve())


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        sys.exit(error.returncode or 1)
