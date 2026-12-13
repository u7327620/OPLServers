"""Reader for .puckreplay files (PuckReplayMod, container PRB1 v5-v7). Standard library only.

    r = load(path)
    r.header    dict (server, start/end ticks, tick_rate, ...)
    r.players   {client_id: latest player snapshot}
    r.events    [(tick, kind_name, payload)]  everything except transform frames
    r.frames    [Frame(tick, bodies, sticks, pucks)]

Coordinates are metres: x across the rink, z goal to goal, y up.
Bodies are (x, y, z, vx, vy, vz, stamina, flags, qx, qy, qz, qw).
"""
import struct
import sys
import zlib
from collections import namedtuple

Frame = namedtuple("Frame", "tick bodies sticks pucks")
Replay = namedtuple("Replay", "header players events frames")
SPRINT, SLIDE, STOP, EXT_LEFT, EXT_RIGHT, FALLEN = 1, 2, 4, 8, 16, 32

KINDS = {1: "InitialSnapshot", 2: "TransformFrame", 3: "PlayerSpawned", 4: "PlayerDespawned",
         5: "PlayerBodySpawned", 6: "PlayerBodyDespawned", 7: "PuckSpawned", 8: "PuckDespawned",
         9: "PlayerState", 10: "GameState", 11: "ScoreboardSnapshot", 12: "ChatMessage", 13: "Marker",
         14: "StickSpawned", 15: "StickDespawned", 16: "GoalScored"}


class _Reader:
    def __init__(self, buf, version=7, pos=0):
        self.b, self.p, self.v = buf, pos, version

    def get(self, fmt):
        out = struct.unpack_from("<" + fmt, self.b, self.p)
        self.p += struct.calcsize("<" + fmt)
        return out if len(out) > 1 else out[0]

    def string(self):
        n = shift = 0
        while True:
            c = self.b[self.p]
            self.p += 1
            n |= (c & 127) << shift
            if c < 128:
                break
            shift += 7
        s = self.b[self.p:self.p + n].decode("utf-8", "replace")
        self.p += n
        return s

    def items(self, fn):
        n = self.get("i")
        if n < 0:
            raise ValueError("invalid collection count")
        return [fn() for _ in range(n)]

    # --- payloads -------------------------------------------------------------------------
    def pose(self):
        """position, rotation, velocities -> (x, y, z, vx, vy, vz, qx, qy, qz, qw)"""
        p, q = self.get("3f"), self.get("4f")
        v = self.get("6f")[:3] if self.v >= 7 else (0.0, 0.0, 0.0)
        return p + v + q

    def player(self):
        d = dict(client_id=self.get("Q"), steam_id=self.string(), name=self.string())
        d["number"], d["goals"], d["assists"], _, _ = self.get("5i")
        d["phase"], d["team"], d["role"], d["hand"], d["position"] = (self.string() for _ in range(5))
        self.get("?")  # muted
        if self.get("?"):
            self.p += 23 * 4  # cosmetics
        return d

    def maybe_player(self):
        return self.player() if self.get("?") else None

    def game_state(self):
        d = dict(phase=self.string())
        d["clock"], d["period"], d["blue"], d["red"] = self.get("4i")
        d["overtime"] = self.get("?")
        return d

    def body_lifecycle(self):
        d = dict(client_id=self.get("Q"), pose=self.pose())
        if self.v >= 7:
            self.get("?")
        d["player"] = self.maybe_player() if self.v >= 3 else None
        return d

    def object_pose(self):
        return dict(id=self.get("Q"), pose=self.pose())

    def input(self):
        return self.get("Q2fb??")

    def snapshot(self):
        d = dict(game=self.game_state() if self.get("?") else None)
        d["players"] = self.items(self.player)
        d["bodies"] = self.items(self.body_lifecycle)
        d["pucks"] = self.items(self.object_pose)
        d["sticks"] = self.items(self.object_pose)
        if self.v >= 2:
            self.items(self.input)
        return d

    def goal(self):
        d = dict(team=self.string())
        d["blue"], d["red"] = self.get("2i")
        d["scorer"], d["assist"], d["assist2"] = (self.maybe_player() for _ in range(3))
        d["puck_id"], d["puck_speed"], d["shot_speed"] = self.get("Q2f")
        return d

    def chat(self):
        d = dict(steam_id=self.string(), name=self.string(), team=self.string(), text=self.string())
        d["quick"], d["team_only"], d["system"] = self.get("3?")
        return d

    def payload(self, kind):
        if kind == 1: return self.snapshot()
        if kind in (3, 4): return self.maybe_player()
        if kind in (5, 6): return self.body_lifecycle()
        if kind in (7, 8, 14, 15): return self.object_pose()
        if kind == 9: return self.player()
        if kind == 10: return self.game_state()
        if kind == 11: return self.items(self.player)
        if kind == 12: return self.chat()
        if kind == 13: return self.get("q")
        if kind == 16: return self.goal()
        raise ValueError("unknown event kind %d" % kind)

    # --- transform frames -------------------------------------------------------------------
    def raw_frame(self):
        bodies, v7 = {}, self.v >= 7
        for _ in range(self.get("i")):
            cid, p, q = self.get("Q"), self.get("3f"), self.get("4f")
            v = self.get("6f")[:3] if v7 else (0.0,) * 3
            st = self.get("2f")[0]
            fl = self.get("6?" if v7 else "5?")
            bodies[cid] = p + v + (st, sum(1 << i for i, f in enumerate(fl) if f)) + q
        sticks = dict(self.items(lambda: (self.get("Q"), self.pose())))
        pucks = dict(self.items(lambda: (self.get("Q"), self.pose())))
        if self.v >= 2:
            self.items(self.input)
        return bodies, sticks, pucks

    def delta_frame(self, state):
        v7, full = self.v >= 7, 4095 if self.v >= 7 else 511
        bodies = {}
        for _ in range(self.get("i")):
            cid, m = self.get("QH")
            prev = state["b"].get(cid)
            if prev is None:
                if m & full != full:
                    raise ValueError("missing body baseline")
                prev = [(0.0,) * 3, (0.0,) * 3, 0.0, 0, (0.0,) * 4]
            pos, vel, st, fl, rot = prev
            if m & 1: pos = self.get("3f")
            if m & 2: rot = self.get("4f")
            if v7 and m & 512: vel = self.get("3f")
            if v7 and m & 1024: self.p += 12
            if m & 4: st = self.get("f")
            if m & 8: self.p += 4
            for bit, flag in ((16, SPRINT), (32, SLIDE), (64, STOP), (128, EXT_LEFT), (256, EXT_RIGHT), (2048, FALLEN)):
                if m & bit and (bit != 2048 or v7):
                    fl = fl | flag if self.get("?") else fl & ~flag
            state["b"][cid] = [pos, vel, st, fl, rot]
            bodies[cid] = pos + vel + (st, fl) + rot
        out = []
        for key in ("s", "p"):
            objs, full = {}, 15 if v7 else 3
            for _ in range(self.get("i")):
                oid, m = self.get("QB")
                prev = state[key].get(oid)
                if prev is None and m & full != full:
                    raise ValueError("missing object baseline")
                pos, vel, rot = prev or ((0.0,) * 3, (0.0,) * 3, (0.0,) * 4)
                if m & 1: pos = self.get("3f")
                if m & 2: rot = self.get("4f")
                if v7 and m & 4: vel = self.get("3f")
                if v7 and m & 8: self.p += 12
                state[key][oid] = (pos, vel, rot)
                objs[oid] = pos + vel + rot
            out.append(objs)
        for _ in range(self.get("i")):
            _, m = self.get("QB")
            self.p += (8 if m & 1 else 0) + sum(1 for bit in (2, 4, 8) if m & bit)
        return bodies, out[0], out[1]


def _header(r):
    h = dict(magic=r.string(), format=r.get("i"), mod=r.string(), game=r.string(), server=r.string(),
             recorded_by=r.string())
    h["started"], h["ended"] = r.get("2q")
    h["tick_rate"], h["total_ticks"], h["event_count"] = r.get("3i")
    h["has_scoreboard"], h["has_chat"], h["has_markers"] = r.get("3?")
    if h["magic"] != "PUCK_REPLAY_V2":
        raise ValueError("unsupported replay magic %r" % h["magic"])
    return h


def load(path):
    with open(path, "rb") as f:
        buf = f.read()
    if buf[:4] != b"PRB1":
        raise ValueError("not a PRB1 replay")
    version = struct.unpack_from("<i", buf, 4)[0]
    if version not in (5, 6, 7):
        raise ValueError("unsupported container version %d" % version)
    r = _Reader(buf, version, 8)
    header = _header(r)
    header["container"] = version
    players, events, frames = {}, [], []

    def seen(p):
        if p:
            players[p["client_id"]] = p

    while buf[r.p:r.p + 4] == b"RCH1" and len(buf) - r.p >= 40:
        r.p += 4
        _, _, count = r.get("3i")
        comp = enc = crc = 0
        if version >= 6:
            comp, enc, stored, size, crc = r.get("4iI")
        else:
            stored = size = r.get("i")
        if r.p + stored > len(buf):  # recording cut short by a crash: keep the whole chunks
            break
        data = buf[r.p:r.p + stored]
        r.p += stored
        if comp:
            data = zlib.decompress(data, -15)
        if len(data) != size:
            raise ValueError("chunk size mismatch")
        c, state = _Reader(data, version), {"b": {}, "s": {}, "p": {}}
        for _ in range(count):
            tick, kind, has = c.get("iB?")
            if kind == 2:
                if has:
                    frames.append(Frame(tick, *(c.delta_frame(state) if enc else c.raw_frame())))
                continue
            pl = c.payload(kind) if has else None
            events.append((tick, KINDS[kind], pl))
            if pl is None:
                continue
            if kind in (3, 4):
                seen(pl)
                for k in "bs":
                    state[k].pop(pl["client_id"], None)
            elif kind in (5, 6):
                seen(pl["player"])
                state["b"].pop(pl["client_id"], None)
            elif kind in (7, 8):
                state["p"].pop(pl["id"], None)
            elif kind in (14, 15):
                state["s"].pop(pl["id"], None)
            elif kind == 9:
                seen(pl)
            elif kind == 11:
                for p in pl:
                    seen(p)
            elif kind == 1:
                for p in pl["players"]:
                    seen(p)
        if c.p != len(data):
            raise ValueError("trailing bytes in chunk")
    return Replay(header, players, events, frames)


if __name__ == "__main__":
    from collections import Counter
    for path in sys.argv[1:]:
        rep = load(path)
        print(path, {k: v for k, v in rep.header.items() if k != "magic"})
        print(len(rep.frames), "frames;", dict(Counter(e[1] for e in rep.events)))
