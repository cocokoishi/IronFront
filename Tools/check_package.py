"""Check the distribution on a native runner without a local Godot editor."""
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import subprocess
import sys
import tempfile
from xml.etree import ElementTree
import zipfile


def check_campaign(run, cli):
    # The opening archives are embedded in the core library. Exercise
    # the exact catalogue and both a prepared attack and a manual defence.
    scenario = ["opening list", "opening status", "plans", "operation 1 dawn", "hour 1",
                "save campaigncheck", "opening north CHI manual", "opening status",
                "load campaigncheck", "opening status", "check"]
    play = [json.loads(line) for line in run(cli, "--opening", "poland", "--tag", "GER", "--json",
            *(word for command in scenario for word in ("-c", command))).splitlines()]
    if len(play) != len(scenario) or not all(item["ok"] for item in play):
        raise RuntimeError("Packaged campaign scenario failed")
    keys = {row["key"] for row in play[0]["data"]}
    if keys != {"north", "poland", "lowlands", "east"}:
        raise RuntimeError(f"Campaign catalogue mismatch {keys}")
    before = play[1]["data"]
    after = play[-2]["data"]
    if (before["key"] != "poland" or not before["orders"] or not play[2]["data"]
            or play[7]["data"]["tag"] != "CHI" or play[7]["data"]["orders"]
            or before["orders"] != after["orders"] or after["tag"] != "GER"
            or play[-1]["timestamp"] != play[4]["timestamp"] or play[-1]["hour"] != 1):
        raise RuntimeError("Campaign control, hours or orders did not survive export and reload")


def expected_version(ref, ref_type):
    # Manual builds pass the branch name in GITHUB_REF_NAME. A release
    # tag must still agree with the product in the checked-out revision.
    source = Path(__file__).resolve().parents[1]
    prefix = ElementTree.parse(source / "Directory.Build.props").findtext("./PropertyGroup/VersionPrefix")
    if not prefix:
        raise RuntimeError("Missing project version")
    tag = "v" + prefix
    if ref_type != "branch" and tag != ref:
        raise RuntimeError(f"Release tag {ref} does not match project version {tag}")
    return "IronFront " + tag


def check(rid, ref, commit):
    expected_product = expected_version(ref, os.environ.get("GITHUB_REF_TYPE"))
    archive = Path("dist") / f"IronFront-{rid}.zip"
    expected = archive.with_suffix(".zip.sha256").read_text().strip().split()
    with archive.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    if [digest, archive.name] != expected:
        raise RuntimeError("Checksum mismatch")
    win = rid == "win-x64"
    extension = ".exe" if win else ""
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp) / "IronFront"
        with zipfile.ZipFile(archive) as z:
            for member in z.infolist():
                name = member.filename
                if not name.startswith("IronFront/") or ".." in Path(name).parts:
                    raise ValueError(name)
                z.extract(member, tmp)
                if not win and member.external_attr >> 16 & stat.S_IXUSR:
                    (Path(tmp) / name).chmod(0o755)
        gui = root / ("IronFront" + extension)
        cli = root / ("ironfront-cli" + extension)
        manual = root / "Docs" / "CampaignOpenings.md"
        figures = re.findall(r"!\[[^\]]*\]\((Screenshots/[^)]+)\)", manual.read_text(encoding="utf-8"))
        if not figures:
            raise RuntimeError("Missing campaign illustrations")
        for file in (gui, cli, root / "IronFront.pck", root / "LICENSE.txt",
                     *(manual.parent / image for image in figures),
                     next(root.glob("data_IronFront_*/IronFront.dll"))):
            if not file.is_file() or file.stat().st_size == 0:
                raise RuntimeError(f"Missing {file}")
        if commit not in (root / "开始游戏.txt").read_text(encoding="utf-8-sig"):
            raise RuntimeError("Source link does not match the release")
        env = {**os.environ, "IRONFRONT_SAVE_DIR": str(Path(tmp) / "saves")}
        def run(*args):
            return subprocess.check_output(args, cwd=root, env=env, timeout=150, encoding="utf-8")
        version = run(cli, "--version").strip()
        if version != expected_product:
            raise RuntimeError("Wrong CLI version " + version)
        commands = ["district 河北", "neighbors 卢沟桥", "step 4", "hospitals", "hour 17",
                    "tile 600", "journal 5 CHI", "news 3", "save releasecheck",
                    "step 8h", "load releasecheck", "check"]
        replies = [json.loads(line) for line in run(cli, "--country", "CHI", "--json",
                   *(word for command in commands for word in ("-c", command))).splitlines()]
        if len(replies) != len(commands) or not all(row["ok"] for row in replies) or replies[-1]["day"] != 4:
            raise RuntimeError("CLI scenario failed")
        if replies[-1]["timestamp"] != "1936-01-05 17:00" or replies[-3]["timestamp"] != "1936-01-06 01:00":
            raise RuntimeError("The packaged CLI lost the hour across save/reload")
        crossings = replies[5]["data"]["crossings"]
        if not any(c["name"] == "长江" and {c["a"], c["b"]} == {600, 727} for c in crossings):
            raise RuntimeError("The packaged CLI has no Nanjing to Pukou crossing")
        if any(c["a"] == 725 or c["b"] == 725 for c in crossings):
            raise RuntimeError("Spurious crossing on the same bank")
        if any(n["topic"] == "press" for n in replies[7]["data"]):
            raise RuntimeError("A filler article reached the newspaper")
        check_campaign(run, cli)
        if not (root / "Tools" / "agent.py").is_file():
            raise RuntimeError("Missing JSONL example client")
        # Windows has no interactive display in Actions. Exercise the export
        # without graphics there. Linux runs the actual GL renderer under Xvfb.
        args = ["--headless", "--quit-after", "45"] if win else ["--resolution", "1280x720"]
        for part in (["opening"] if win else ["home", "openings", "contactcards", "counters"]):
            log = Path(tmp) / f"engine-{part}.log"
            scenario = (["--opening", "poland", "--country", "GER"] if win else
                        ["--smoke", "--smoke-part", part])
            process = subprocess.run([gui, *args, "--log-file", log, "--audio-driver", "Dummy", "--",
                                      "--no-save", "--mute", *scenario], cwd=root, env=env, timeout=360,
                                     capture_output=True, encoding="utf-8", errors="replace")
            output = process.stdout + process.stderr
            if log.exists():
                output += log.read_text(encoding="utf-8", errors="replace")
            print(output[-2200:])
            if process.returncode or ("IronFront ·" if win else "UI_CHECK_OK") not in output:
                raise RuntimeError(f"Native {part} scenario failed with status {process.returncode}")
        print(version, rid, digest, "CLI, save, reload and client OK")


if __name__ == "__main__":
    check(*sys.argv[1:])
