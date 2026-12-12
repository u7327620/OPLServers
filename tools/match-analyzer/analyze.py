"""Turns one replay into possession, events and team-shape samples.

Every position is mirrored so the team being measured always attacks +z.
Which end a team defends is read from where its goalie stands (ends never switch mid-game).
"""
import math
from collections import namedtuple

import puckreplay

BLUE_LINE = 13.0        # |z| of the blue lines, from the stats mod's zone column
GOAL_Z = 40.0           # |z| of the goal lines
BLADE = (0.0, 0.1, 1.2)  # blade centre in the stick's local frame (fitted on carried pucks)
REACH = 0.9             # blade-to-puck distance that counts as a touch
CARRY = 2.2             # still carrying while the puck is this close to the last toucher's blade
MAX_HEIGHT = 1.8
HOLD = 6                # ticks an opponent must keep touching before possession flips

Touch = namedtuple("Touch", "tick client team x z")


def _rotate(q, v):
    x, y, z, w = q
    tx, ty, tz = 2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])
    return (v[0] + w * tx + y * tz - z * ty, v[1] + w * ty + z * tx - x * tz, v[2] + w * tz + x * ty - y * tx)


def other(team):
    return "Red" if team == "Blue" else "Blue"


class Game:
    def __init__(self, path, name=None):
        self.path, self.name = path, name or path
        r = self.replay = puckreplay.load(path)
        self.rate = r.header["tick_rate"]
        self.who, self.roles = {}, {}
        self._timeline()
        self._ends()
        self._touches()
        self._possession()
        self._events()

    # --- game clock -------------------------------------------------------------------------
    def _timeline(self):
        """Keep only live-play frames, and give each one elapsed game seconds and who was where."""
        ev = sorted((e for e in self.replay.events if e[1] in
                     ("GameState", "GoalScored", "PlayerState", "ScoreboardSnapshot", "PlayerBodySpawned", "InitialSnapshot")),
                    key=lambda e: e[0])
        state, i, self.frames, self.goals = None, 0, [], []
        who, clock_tick, stint = {}, 0, 0

        def note(p):
            if p and p["team"] in ("Blue", "Red") and p["position"] not in ("None", ""):
                who[p["client_id"]] = (p["name"], p["team"], p["position"], p["role"] == "Goalie")

        for f in self.replay.frames:
            while i < len(ev) and ev[i][0] <= f.tick:
                t, kind, d = ev[i]
                i += 1
                if d is None:
                    continue
                if kind == "GameState":
                    if state is None or d["clock"] != state["clock"] or d["phase"] != state["phase"]:
                        clock_tick = t
                        if d["phase"] == "Play" and (state is None or state["phase"] != "Play"):
                            stint += 1
                    state = d
                elif kind == "GoalScored":
                    self.goals.append(dict(tick=t, team=d["team"], blue=d["blue"], red=d["red"],
                                           scorer=d["scorer"] and d["scorer"]["name"],
                                           assist=d["assist"] and d["assist"]["name"], speed=d["shot_speed"],
                                           clock=self._elapsed(state, 0)))
                elif kind == "PlayerState":
                    note(d)
                elif kind == "PlayerBodySpawned":
                    note(d["player"])
                elif kind == "ScoreboardSnapshot":
                    for p in d:
                        note(p)
                else:
                    state = d["game"] or state
                    for p in d["players"]:
                        note(p)
            if not state or state["phase"] != "Play" or len(f.pucks) != 1 or not f.bodies:
                continue
            puck = next(iter(f.pucks.values()))
            on_ice = {c: who[c] for c in f.bodies if c in who}
            secs = self._elapsed(state, min(0.97, (f.tick - clock_tick) / self.rate))
            self.frames.append((f.tick, secs, stint, puck, f.bodies, f.sticks, on_ice))
            for c, (n, team, pos, goalie) in on_ice.items():
                self.who[c] = (n, team)
                self.roles.setdefault(n, {}).setdefault((team, pos), 0)
                self.roles[n][(team, pos)] += 1
        self.seconds = len(self.frames) / self.rate

    def _ends(self):
        total = {"Blue": 0.0, "Red": 0.0}
        for _, _, _, _, bodies, _, on_ice in self.frames[::30]:
            for c, (_, team, _, goalie) in on_ice.items():
                if goalie:
                    total[team] += bodies[c][2]
        if total["Blue"] == total["Red"]:
            raise ValueError("no goalies found, can't tell which end each team defends")
        blue = 1 if total["Blue"] < total["Red"] else -1
        self._sign = {"Blue": blue, "Red": -blue}

    def sign(self, team):
        """+1 if the team attacks towards +z."""
        return self._sign[team]

    @staticmethod
    def _elapsed(s, extra):
        return (s["period"] - 1) * 300 + (300 - s["clock"]) + extra if s else 0

    # --- puck control -----------------------------------------------------------------------
    def _touches(self):
        """Nearest blade to the puck on every frame -> self.near[i] = (client, distance, opponent distance)."""
        self.near = []
        for tick, secs, stint, puck, bodies, sticks, on_ice in self.frames:
            best = {}
            for c, s in sticks.items():
                if c not in on_ice:
                    continue
                dx, dy, dz = puck[0] - s[0], puck[1] - s[1], puck[2] - s[2]
                if dx * dx + dz * dz > 25:
                    continue
                o = _rotate(s[6:10], BLADE)
                d = math.sqrt((dx - o[0]) ** 2 + (dy - o[1]) ** 2 + (dz - o[2]) ** 2)
                team = on_ice[c][1]
                if team not in best or d < best[team][1]:
                    best[team] = (c, d)
            if best:
                team, (c, d) = min(best.items(), key=lambda kv: kv[1][1])
                rival = best.get(other(team), (None, 99))[1]
                self.near.append((c, team, d, rival))
            else:
                self.near.append((None, None, 99, 99))

    def _possession(self):
        """Team in possession and carrier (None while the puck is loose) on every frame."""
        n, self.team, self.carrier, self.touches = len(self.frames), [], [], []
        cur, cand, cand_since, last_stint, last_client = None, None, 0, None, None
        for i in range(n):
            tick, _, stint, puck, *_ = self.frames[i]
            c, team, d, rival = self.near[i]
            if stint != last_stint:
                cur = cand = last_client = None
                last_stint = stint
            touching = c is not None and d < REACH and puck[1] < MAX_HEIGHT
            if touching and team != cur:
                if cand != team:
                    cand, cand_since = team, i
                if cur is None or i - cand_since >= HOLD:
                    for j in range(max(cand_since, 0), i):   # back-date to the first touch
                        if self.frames[j][2] == stint:
                            self.team[j] = team
                    cur, cand = team, None
            elif touching:
                cand = None
            if touching and c != last_client:
                self.touches.append(Touch(i, c, team, puck[0], puck[2]))
                last_client = c
            self.team.append(cur)
            self.carrier.append(c if c is not None and d < CARRY and team == cur and d <= rival else None)

    # --- events -----------------------------------------------------------------------------
    def _events(self):
        self.passes, self.entries, self.exits, self.shots, self.turnovers = [], [], [], [], []
        f, team = self.frames, self.team
        for a, b in zip(self.touches, self.touches[1:]):
            if f[a.tick][2] != f[b.tick][2] or a.team != b.team or (b.tick - a.tick) > 4 * self.rate:
                continue
            # last moment the passer still had it
            j = b.tick
            while j > a.tick and self.near[j][0] != a.client:
                j -= 1
            p0, p1 = f[j][3], f[b.tick][3]
            if team[b.tick] == a.team and math.hypot(p1[0] - p0[0], p1[2] - p0[2]) >= 4:
                s = self.sign(a.team)
                self.passes.append(dict(i=b.tick, team=a.team, src=self.who[a.client][0], dst=self.who[b.client][0],
                                        x0=p0[0] * s, z0=p0[2] * s, x1=p1[0] * s, z1=p1[2] * s,
                                        secs=f[b.tick][1]))
        for i in range(1, len(f)):
            if f[i][2] != f[i - 1][2]:
                continue
            z0, z1 = f[i - 1][3][2], f[i][3][2]
            t = team[i]
            if t and team[i - 1] and t != team[i - 1]:
                s = self.sign(t)
                self.turnovers.append(dict(i=i, won_by=t, x=f[i][3][0] * s, z=f[i][3][2] * s, secs=f[i][1]))
            if not t:
                continue
            s = self.sign(t)
            if z0 * s < BLUE_LINE <= z1 * s:
                self._line(self.entries, i, t)
            if z0 * s < -BLUE_LINE <= z1 * s:
                self._line(self.exits, i, t)
        self._shots()

    def _line(self, out, i, t):
        """Classify a blue-line crossing: carried, passed or dumped; kept = same team still has it 3 s later."""
        if out and i - out[-1]["i"] < 2 * self.rate and out[-1]["team"] == t:
            return
        f, look = self.frames, int(3 * self.rate)
        near = self.near[i]
        if near[1] == t and near[2] < CARRY:
            how = "carry"
        else:
            how = "dump"
            for tch in self.touches:
                if tch.tick > i:
                    if f[tch.tick][2] == f[i][2] and tch.tick - i < 2 * self.rate and tch.team == t:
                        how = "pass"
                    break
        j = min(i + look, len(f) - 1)
        kept = f[j][2] == f[i][2] and self.team[j] == t
        s = self.sign(t)
        carrier = next((x.client for x in reversed(self.touches) if x.tick <= i), None)
        out.append(dict(i=i, team=t, how=how, kept=kept, x=f[i][3][0] * s, secs=f[i][1],
                        who=self.who[carrier][0] if carrier in self.who else None))

    def _shots(self):
        """A release: the puck leaves a blade at 9+ m/s on a line that meets the goal mouth (+/- 2.5 m)."""
        f, last = self.frames, {}
        for i in range(3, len(f) - 1):
            if f[i][2] != f[i - 3][2]:
                continue
            p, q = f[i][3], f[i - 3][3]
            v = math.hypot(p[3], p[5])
            if v < 9 or v - math.hypot(q[3], q[5]) < 4:
                continue
            c, t, d, _ = min((self.near[k] for k in range(i - 3, i + 1)), key=lambda n: n[2])
            if c is None or d > 1.3:
                continue
            s = self.sign(t)
            x, z, vx, vz = p[0] * s, p[2] * s, p[3] * s, p[5] * s
            if vz <= 2 or z < -BLUE_LINE or z > GOAL_Z or i - last.get(t, -99) < 0.7 * self.rate:
                continue
            hit = x + vx * (GOAL_Z - z) / vz
            if abs(hit) > 2.5:
                continue
            last[t] = i
            dist = math.hypot(x, GOAL_Z - z)
            self.shots.append(dict(i=i, team=t, who=self.who[c][0], x=x, z=z, dist=dist, speed=v, secs=f[i][1], goal=False,
                                   slot=dist < 18 and abs(x) < 11))

        for g in self.goals:    # the last shot before each goal is the one that scored
            hits = [x for x in self.shots if x["team"] == g["team"] and 0 <= g["tick"] - f[x["i"]][0] < 3 * self.rate]
            if hits:
                hits[-1]["goal"] = True

    # --- shape ------------------------------------------------------------------------------
    def samples(self, team, step=3):
        """One row per `step` frames with the team's shape, in attacking coordinates."""
        s = self.sign(team)
        for i in range(0, len(self.frames), step):
            _, secs, stint, puck, bodies, _, on_ice = self.frames[i]
            t = self.team[i]
            if t is None:
                continue
            ours, theirs = {}, {}
            for c, (n, tm, pos, goalie) in on_ice.items():
                if not goalie:
                    (ours if tm == team else theirs)[(pos, n)] = (bodies[c][0] * s, bodies[c][2] * s)
            if len(ours) < 3 or len(theirs) < 3:
                continue
            c = self.carrier[i]
            yield dict(i=i, secs=secs, stint=stint, have=t == team, px=puck[0] * s, pz=puck[2] * s, ours=ours, theirs=theirs,
                       carrier=(bodies[c][0] * s, bodies[c][2] * s) if c in bodies else None)
