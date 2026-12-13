"""Compare how a matchup was played before and after (game to game, or losses vs wins).

    python compare.py --before G1.puckreplay --after G2.puckreplay -o report.html

--before and --after each take one or more replays. Teams are matched by roster, so colours may swap between games.
"""
import argparse
import json
import math
import os
import random
from collections import Counter, defaultdict

from analyze import BLUE_LINE, GOAL_Z, Game, other

BLOCK = 45  # seconds of play per resampling block
SITUATIONS = [("breakout", "Breakout", "we have it, our zone"),
              ("nz_attack", "Neutral zone attack", "we have it, middle"),
              ("oz_attack", "Zone attack", "we have it, their zone"),
              ("forecheck", "Forecheck", "they have it, their zone"),
              ("nz_defence", "Neutral zone defence", "they have it, middle"),
              ("dz_defence", "Zone defence", "they have it, our zone")]

# key: (group, label, unit, decimals)
METRICS = {
    "possession": ("Puck control", "Possession share", "%", 0),
    "oz_share": ("Puck control", "Play in their zone", "%", 0),
    "dz_share": ("Puck control", "Play in our zone", "%", 0),
    "spell": ("Puck control", "Average possession length", "s", 1),
    "passes": ("Puck control", "Passes per minute of possession", "", 1),
    "pass_len": ("Puck control", "Average pass length", "m", 1),
    "pass_fwd": ("Puck control", "Share of passes that go 15 m+ forward", "%", 0),
    "exits_clean": ("Breakout", "Zone exits with control (carried or passed)", "%", 0),
    "exits_kept": ("Breakout", "Zone exits that kept the puck", "%", 0),
    "dz_lost": ("Breakout", "Pucks lost in our own zone", "per 10 min", 1),
    "entries": ("Entries", "Zone entries", "per 10 min", 1),
    "entries_clean": ("Entries", "Entries with control (carried or passed)", "%", 0),
    "entries_kept": ("Entries", "Entries that kept the puck 3 s later", "%", 0),
    "shots": ("Chances", "Shots on target line", "per 10 min", 1),
    "slot": ("Chances", "Shots from the slot", "%", 0),
    "shot_dist": ("Chances", "Average shot distance", "m", 1),
    "d_depth": ("Attack shape", "Defenders' distance from the net they're attacking", "m", 1),
    "width_att": ("Attack shape", "Team width in zone attack", "m", 1),
    "support": ("Attack shape", "Nearest teammate to the puck carrier", "m", 1),
    "fc_men": ("Defence shape", "Skaters in their zone on the forecheck", "of 4", 2),
    "fc_press": ("Defence shape", "Forecheck distance to the puck carrier", "m", 1),
    "oz_won": ("Defence shape", "Pucks won in their zone", "per 10 min", 1),
    "nz_last": ("Defence shape", "Last skater's distance from our net, neutral zone defence", "m", 1),
    "nz_gap": ("Defence shape", "Closest skater to the carrier, neutral zone defence", "m", 1),
    "dz_press": ("Defence shape", "Closest skater to the carrier, zone defence", "m", 1),
    "dz_net": ("Defence shape", "Skaters within 12 m of our net, zone defence", "of 4", 2),
    "speed": ("Skating", "Average skating speed", "m/s", 1),
}


def situation(row):
    zone = "oz" if row["pz"] > BLUE_LINE else "dz" if row["pz"] < -BLUE_LINE else "nz"
    return {"dz": "breakout", "nz": "nz_attack", "oz": "oz_attack"}[zone] if row["have"] else \
           {"dz": "dz_defence", "nz": "nz_defence", "oz": "forecheck"}[zone]


def measure(g, team):
    """Per-block (numerator, denominator) sums for every metric, plus average positions per situation."""
    blocks = defaultdict(lambda: defaultdict(lambda: [0.0, 0.0]))
    blk = lambda i: int(i / (BLOCK * g.rate))
    pos = defaultdict(lambda: defaultdict(lambda: [0.0, 0.0, 0, Counter()]))
    time_in = Counter()

    def add(i, key, num, den=1.0):
        c = blocks[blk(i)][key]
        c[0] += num
        c[1] += den

    per10 = ("dz_lost", "entries", "shots", "oz_won")
    for i in range(0, len(g.frames), g.rate):
        for k in per10:
            add(i, k, 0, 1 / 600)
    prev = None
    for r in g.samples(team):
        i, sit = r["i"], situation(r)
        time_in[sit] += 1
        ours, carrier = list(r["ours"].values()), r["carrier"]
        add(i, "possession", 100 * r["have"])
        add(i, "oz_share", 100 * (r["pz"] > BLUE_LINE))
        add(i, "dz_share", 100 * (r["pz"] < -BLUE_LINE))
        if r["have"]:
            add(i, "spell", 3 / g.rate, float(prev != (True, r["stint"])))
            add(i, "passes", 0, 3 / g.rate / 60)
        prev = (r["have"], r["stint"])
        near = sorted(math.dist(p, carrier) for p in ours) if carrier else None
        if sit == "oz_attack":
            d = [p[1] for (k, _), p in r["ours"].items() if k in ("LD", "RD")]
            if d:
                add(i, "d_depth", GOAL_Z - sum(d) / len(d))
            add(i, "width_att", max(p[0] for p in ours) - min(p[0] for p in ours))
        if r["have"] and near and near[0] < 0.01:
            add(i, "support", near[1])
        if sit == "forecheck":
            add(i, "fc_men", sum(p[1] > BLUE_LINE for p in ours))
            if near:
                add(i, "fc_press", near[0])
        if sit == "nz_defence":
            add(i, "nz_last", min(p[1] for p in ours) + GOAL_Z)
            if near:
                add(i, "nz_gap", near[0])
        if sit == "dz_defence":
            add(i, "dz_net", sum(math.hypot(p[0], p[1] + GOAL_Z) < 12 for p in ours))
            if near:
                add(i, "dz_press", near[0])
        for (slot, name), p in r["ours"].items():
            c = pos[sit][slot]
            # flip so the puck is always on the same side: shows puck side / far side instead of an average of both
            c[0] += p[0] if r["px"] >= 0 else -p[0]
            c[1] += p[1]
            c[2] += 1
            c[3][name] += 1
    for i in range(0, len(g.frames), 5):
        bodies, on_ice = g.frames[i][4], g.frames[i][6]
        for c, (_, t, _, goalie) in on_ice.items():
            if t == team and not goalie:
                add(i, "speed", math.hypot(bodies[c][3], bodies[c][5]))
    for e in g.passes:
        if e["team"] == team:
            add(e["i"], "passes", 1, 0)
            add(e["i"], "pass_len", math.hypot(e["x1"] - e["x0"], e["z1"] - e["z0"]))
            add(e["i"], "pass_fwd", 100 * (e["z1"] - e["z0"] >= 15))
    for e in g.exits:
        if e["team"] == team:
            add(e["i"], "exits_clean", 100 * (e["how"] != "dump"))
            add(e["i"], "exits_kept", 100 * e["kept"])
    for e in g.entries:
        if e["team"] == team:
            add(e["i"], "entries", 1, 0)
            add(e["i"], "entries_clean", 100 * (e["how"] != "dump"))
            add(e["i"], "entries_kept", 100 * e["kept"])
    for e in g.turnovers:
        if e["won_by"] == team and e["z"] > BLUE_LINE:
            add(e["i"], "oz_won", 1, 0)
        if e["won_by"] != team and -e["z"] < -BLUE_LINE:
            add(e["i"], "dz_lost", 1, 0)
    for e in g.shots:
        if e["team"] == team:
            add(e["i"], "shots", 1, 0)
            add(e["i"], "slot", 100 * e["slot"])
            add(e["i"], "shot_dist", e["dist"])
    return [dict(b) for b in blocks.values()], pos, time_in


def total(blocks, key):
    num = sum(b[key][0] for b in blocks if key in b)
    den = sum(b[key][1] for b in blocks if key in b)
    return num / den if den else None


def compare_metric(a, b, key, rng, n=600):
    """Difference and how many standard errors it is, resampling 45 s blocks of play."""
    va, vb = total(a, key), total(b, key)
    if va is None or vb is None:
        return va, vb, None
    diffs = []
    for _ in range(n):
        x, y = total(rng.choices(a, k=len(a)), key), total(rng.choices(b, k=len(b)), key)
        if x is not None and y is not None:
            diffs.append(y - x)
    if len(diffs) < n / 2:
        return va, vb, None
    m = sum(diffs) / len(diffs)
    se = math.sqrt(sum((d - m) ** 2 for d in diffs) / (len(diffs) - 1))
    return va, vb, (vb - va) / se if se else 0.0


def goal_story(g, goal):
    """How the scoring possession started and got there."""
    t = goal["team"]
    i = max((k for k, f in enumerate(g.frames) if f[0] <= goal["tick"]), default=0)
    while i > 0 and g.team[i] != t:    # the puck may be off every blade as it goes in
        i -= 1
    j = i
    while j > 0 and g.team[j - 1] == t and g.frames[j - 1][2] == g.frames[i][2]:
        j -= 1
    s = g.sign(t)
    z = g.frames[j][3][2] * s
    start = j == 0 or g.frames[j - 1][2] != g.frames[j][2] or g.team[j - 1] is None
    entry = [e for e in g.entries if e["team"] == t and j <= e["i"] <= i]
    shot = [e for e in g.shots if e["team"] == t and j <= e["i"] <= i + 5]
    return dict(period=int(min(goal["clock"], 1e9) // 300) + 1 if goal["clock"] % 300 or not goal["clock"] else goal["clock"] // 300,
                clock=goal["clock"], team=t, scorer=goal["scorer"], assist=goal["assist"],
                won="off the faceoff" if start else "won it in " + (
                    "their zone" if z > BLUE_LINE else "our zone" if z < -BLUE_LINE else "the neutral zone"),
                secs=(i - j) / g.rate, passes=sum(j <= p["i"] <= i and p["team"] == t for p in g.passes),
                entry=entry[-1]["how"] if entry else None, dist=shot[-1]["dist"] if shot else None)


def roster(g, team):
    out = []
    for name, roles in g.roles.items():
        for (t, p), n in Counter(roles).most_common():
            if t == team and n > 0.05 * len(g.frames):
                out.append((p, name, round(n / g.rate / 60, 1)))
    order = ["C", "LW", "RW", "LD", "RD", "G"]
    return sorted(out, key=lambda x: order.index(x[0]) if x[0] in order else 9)


def build(before, after, names):
    rng = random.Random(7)
    groups = [before, after]
    anchor = {n for _, n, _ in roster(before[0], "Blue")}
    side = {}
    for g in before + after:
        hit = {t: len(anchor & {n for _, n, _ in roster(g, t)}) for t in ("Blue", "Red")}
        side[g.path] = "Blue" if hit["Blue"] >= hit["Red"] else "Red"
    teams = []
    for k, name in enumerate(names):
        sides = {p: (s if k == 0 else other(s)) for p, s in side.items()}
        data = []
        for grp in groups:
            blocks, pos, time_in = [], defaultdict(dict), Counter()
            for g in grp:
                b, p, t = measure(g, sides[g.path])
                blocks += b
                time_in.update(t)
                for sit, slots in p.items():
                    for slot, v in slots.items():
                        c = pos[sit].setdefault(slot, [0.0, 0.0, 0, Counter()])
                        for q in range(3):
                            c[q] += v[q]
                        c[3].update(v[3])
            data.append((blocks, pos, time_in))
        rows = []
        for key, (grp, label, unit, dec) in METRICS.items():
            a, b, z = compare_metric(data[0][0], data[1][0], key, rng)
            if a is not None or b is not None:
                rows.append(dict(key=key, group=grp, label=label, unit=unit, dec=dec, a=a, b=b, z=z))
        maps = {}
        for sit, _, _ in SITUATIONS:
            slots = {}
            for w, (_, pos, time_in) in zip("ab", data):
                enough = sum(time_in.values()) * 0.02
                for slot, (x, z, n, who) in pos.get(sit, {}).items():
                    if n > 0.2 * time_in[sit] and n > enough * 0.2:
                        slots.setdefault(slot, {})[w] = dict(x=x / n, z=z / n, who=who.most_common(1)[0][0])
            maps[sit] = dict(slots=slots, secs=[d[2][sit] * 3 / before[0].rate for d in data])
        pairs = []
        for w, grp in zip("ab", groups):
            c = Counter((p["src"], p["dst"]) for g in grp for p in g.passes if p["team"] == sides[g.path])
            pairs.append(c)
        top = sorted(set(pairs[0]) | set(pairs[1]), key=lambda k: (-(pairs[0][k] + pairs[1][k]), k))[:8]
        teams.append(dict(name=name, rosters=[[roster(g, sides[g.path]) for g in grp] for grp in groups], rows=rows, maps=maps,
                          shots=[[dict(x=s["x"], z=s["z"], who=s["who"], goal=s["goal"], speed=s["speed"]) for g in grp
                                  for s in g.shots if s["team"] == sides[g.path]] for grp in groups],
                          passes=[dict(src=s, dst=d, a=pairs[0][s, d], b=pairs[1][s, d]) for s, d in top]))
    games = []
    for w, grp in zip("ab", groups):
        for g in grp:
            final = Counter(x["team"] for x in g.goals)
            s = side[g.path]
            stories = []
            for goal in g.goals:
                st = goal_story(g, goal)
                st["team"] = names[0] if goal["team"] == s else names[1]
                stories.append(st)
            games.append(dict(name=g.name, group=w, score=[final[s], final[other(s)]], minutes=g.seconds / 60, goals=stories,
                              colours=[s, other(s)]))
    return dict(teams=teams, games=games, situations=SITUATIONS, line=BLUE_LINE, goal=GOAL_Z)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--before", nargs="+", required=True)
    ap.add_argument("--after", nargs="+", required=True)
    ap.add_argument("--teams", nargs=2, metavar=("A", "B"),
                    help="team names; A is the team that played Blue in the first --before replay")
    ap.add_argument("--labels", nargs=2, default=["Game 1", "Game 2"])
    ap.add_argument("-o", "--out", default="report.html")
    a = ap.parse_args()
    load = lambda p: Game(p, os.path.basename(p).rsplit(".", 1)[0])
    before, after = [load(p) for p in a.before], [load(p) for p in a.after]
    data = build(before, after, a.teams or ["Blue in %s" % before[0].name, "Red in %s" % before[0].name])
    data["labels"] = a.labels
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "report.html.tmpl"), encoding="utf-8") as f:
        page = f.read()
    with open(a.out, "w", encoding="utf-8") as f:
        f.write(page.replace("/*DATA*/null", json.dumps(data).replace("</", "<\\/")))
    for t in data["teams"]:
        print("==", t["name"])
        for r in sorted(t["rows"], key=lambda r: -abs(r["z"] or 0)):
            fmt = lambda v: "-" if v is None else "%.*f" % (r["dec"], v)
            print("  %+5.1f  %-58s %7s -> %7s %s" % (r["z"] or 0, r["label"], fmt(r["a"]), fmt(r["b"]), r["unit"]))
    for g in data["games"]:
        print(g["name"], g["score"], "%.1f min" % g["minutes"])
        for s in g["goals"]:
            print("   ", s)
    print("wrote", a.out)


if __name__ == "__main__":
    main()
