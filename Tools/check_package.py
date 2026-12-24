"""Check the distribution on a native runner without a local Godot editor."""
import hashlib
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import tempfile
import zipfile


def check(rid, tag, commit):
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
        for file in (gui, cli, root / "IronFront.pck", root / "LICENSE.txt",
                     next(root.glob("data_IronFront_*/IronFront.dll"))):
            if not file.is_file() or file.stat().st_size == 0:
                raise RuntimeError(f"Missing {file}")
        if commit not in (root / "开始游戏.txt").read_text(encoding="utf-8-sig"):
            raise RuntimeError("Source link does not match the release")
        env = {**os.environ, "IRONFRONT_SAVE_DIR": str(Path(tmp) / "saves")}
        def run(*args):
            return subprocess.check_output(args, cwd=root, env=env, timeout=150, encoding="utf-8")
        version = run(cli, "--version").strip()
        if version != "IronFront " + tag:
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
        # Windows has no interactive display in Actions. Exercise the export
        # without graphics there. Linux runs the actual GL renderer under Xvfb.
        log = Path(tmp) / "engine.log"
        args = ["--headless", "--quit-after", "45"] if win else ["--resolution", "1280x720"]
        scenario = ["--country", "CHI"] if win else ["--smoke", "--smoke-part", "home"]
        process = subprocess.run([gui, *args, "--log-file", log, "--audio-driver", "Dummy", "--",
                                  "--no-save", "--mute", *scenario], cwd=root, env=env, timeout=360,
                                 capture_output=True, encoding="utf-8", errors="replace")
        output = process.stdout + process.stderr
        if log.exists():
            output += log.read_text(encoding="utf-8", errors="replace")
        print(output[-2200:])
        if process.returncode or ("IronFront ·" if win else "UI_CHECK_OK") not in output:
            raise RuntimeError(f"Native client failed with status {process.returncode}")
        print(version, rid, digest, "CLI, save, reload and client OK")


if __name__ == "__main__":
    check(*sys.argv[1:])
