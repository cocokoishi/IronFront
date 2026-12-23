"""An offline cabinet policy using only the documented IronFront JSONL protocol."""
import argparse
import json
from pathlib import Path
from subprocess import PIPE, Popen

ROOT = Path(__file__).resolve().parents[1]


class Session:
    def __init__(self, args):
        command = [str(ROOT / "ironfront"), "--tag", args.tag, "--seed", str(args.seed), "--jsonl"]
        if args.load:
            command.extend(["--load", str(args.load)])
        if args.save:
            command.extend(["--save", str(args.save)])
        self.child = Popen(command, stdin=PIPE, stdout=PIPE, text=True, encoding="utf-8")
        self.counter = self.day = 0
        self.date = ""
        self.verbose = args.verbose

    def act(self, command):
        self.counter += 1
        self.child.stdin.write(json.dumps({"id": self.counter, "command": command}) + "\n")
        self.child.stdin.flush()
        line = self.child.stdout.readline()
        if not line:
            raise RuntimeError(f"CLI closed during {command}")
        packet = json.loads(line)
        if packet["id"] != self.counter:
            raise RuntimeError("Reply addressed to a different command")
        if self.verbose:
            print(packet["date"], command, packet["message"].split("\n", 1)[0])
        self.day, self.date = packet["day"], packet["date"]
        if not packet["ok"]:
            raise RuntimeError(f"{command} — {packet['message']}")
        return packet["data"]

    def close(self):
        self.child.stdin.close()
        if self.child.wait() != 0:
            raise RuntimeError("IronFront terminated with an error")


def decide(sim):
    for issue in sim.act("agenda"):
        status = sim.act("status")
        key = issue["key"]
        first = {
            "call": not status["rivals"] and status["readiness"] > 0.64,
            "officers": status["stock"]["fuel"] > 1200,
            "strike": status["stability"] < 60,
            "refit": status["stock"]["trucks"] < status["divisions"] * 30,
            "university": bool(status["studies"]) and status["pp"] >= 30,
            "grain": status["stability"] < 67,
            "election": bool(status["building"]),
            "shelter": status["stock"]["fuel"] > 500,
            "ration": status["stock"]["fuel"] < 900,
            "relocate": status["pp"] >= 20 and any(city["at"] == issue["at"] for city in sim.act("refuges")["cities"]) if key == "relocate" else False,
            "joint": status["pp"] >= 25,
            "joinfront": not status["rivals"] and status["stability"] >= 25,
            "ultimatum": True,
        }.get(key, issue["decision"]["default"] == "a")
        sim.act(f"decide {issue['id']} {'a' if first else 'b'}")


def ranked(options, order):
    available = {item["id"] for item in options if item["available"]}
    return list(dict.fromkeys([key for key in order if key in available] + sorted(available)))


def imports(sim, status):
    left = int(status["factories"] * .48 - sim.act("industry")["tradeSlots"])
    if left <= 0:
        return
    for resource in sim.act("resources"):
        code = resource["id"]
        need = resource["need"] - resource["supply"]
        if need < 1 or resource["stock"] > 65 * need:
            continue
        sellers = sim.act("suppliers " + code)
        if any(p["existing"] for p in sellers):
            continue
        for seller in sellers:
            count = min(4 if code == "rubber" else 8, int(seller["offered"]), int(need + .9))
            if count < 1 or seller["efficiency"] < .55:
                continue
            sim.act(f"trade {seller['tag']} {code} {count}")
            left -= 1
            break
        if left == 0:
            break


def cabinet(sim):
    status = sim.act("status")
    wartime = bool(status["rivals"])
    if not status["focus"] and status["pp"] >= 10:
        aims = ["arsenal", "standard", "staff", "depots", "rails", "service"] if wartime else [
            "works", "electrify", "heavy", "institute", "university", "arsenal"]
        if status["stability"] < 42:
            aims.insert(0, "housing")
        options = ranked(sim.act("focus"), aims)
        if options:
            sim.act("focus " + options[0])
    busy = {p["id"] for p in status["studies"]}
    order = (["infantry", "artillery", "logistics", "medic"] if wartime
             else ["machine", "construction", "assembly", "radio"])
    order.extend(["logistics", "fighter", "refining", "automatic", "motorpool", "engineer"])
    tech = [x for x in ranked(sim.act("tech"), order) if x not in busy]
    for item in tech[:max(0, status["researchSlots"] - len(busy))]:
        sim.act("research " + item)
    imports(sim, status)
    suggestions = sim.act("actions")
    if len(status["building"]) < 2:
        targets = ["arms", "rail", "fort"] if wartime else ["civil", "arms", "rail"]
        jobs = [a["command"] for a in suggestions if a["command"].startswith("build ")]
        next_job = next((cmd for k in targets for cmd in jobs if cmd.startswith("build " + k + " ")), None)
        if next_job:
            sim.act(next_job)
    if status["manpower"] > 28000 and status["stock"]["guns"] > 5400:
        if any(s["command"] == "train infantry 1" for s in suggestions):
            sim.act("train infantry 1")
    if wartime:
        orders = {s["command"] for s in suggestions if s["topic"] == "指挥"}
        leaders = sim.act("leaders")["officers"]
        for officer in leaders:
            key = f"promote {officer['id']}"
            if key in orders:
                sim.act(key)
                return
        # One issue per council, saving command power for a future emergency.
        for unit in sim.act("armies"):
            if unit["org"] < .42:
                key = f"ability {unit['leader']} rally"
                if key in orders:
                    sim.act(key)
                    return


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="CHI")
    parser.add_argument("--months", type=int, default=24, help="Number of 30-day turns")
    parser.add_argument("--seed", type=int, default=1936)
    parser.add_argument("--save", type=Path)
    parser.add_argument("--load", type=Path)
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()
    if not 0 <= args.months <= 1200:
        parser.error("months must be between 0 and 1200")
    sim = Session(args)
    try:
        sim.act("delegate on")
        for _ in range(args.months):
            nation = sim.act("status")
            if not nation["active"]:
                break
            end = sim.day + 30
            decide(sim)
            cabinet(sim)
            stopped = False
            while sim.day < end:
                turn = sim.act(f"rununtil decision {end - sim.day}")
                if turn["stopped"] in ("defeat", "end"):
                    stopped = True
                    break
                if turn["agenda"]:
                    decide(sim)
                elif not turn["elapsed"]:
                    raise RuntimeError("Unresolved turn boundary")
            nation = sim.act("status")
            print(sim.date, args.tag, "divisions", nation["divisions"], "fronts", len(nation["rivals"]),
                  "fuel", nation["stock"]["fuel"], "tech", len(nation["technologies"]))
            if stopped:
                break
        sim.act("check")
    finally:
        sim.close()


if __name__ == "__main__":
    main()
