using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;

namespace OPLReplayRecorder
{
	public struct Pose
	{
		public float X, Y, Z, QX, QY, QZ, QW, VX, VY, VZ, WX, WY, WZ;
	}

	public struct ObjectState
	{
		public ulong Id;
		public Pose Pose;
	}

	public struct BodyState
	{
		public const int Sprinting = 1, Sliding = 2, Stopping = 4, ExtendedLeft = 8, ExtendedRight = 16, Fallen = 32;
		public ulong Id;
		public Pose Pose;
		public float Stamina, Speed;
		public int Flags;
	}

	public struct InputState
	{
		public ulong Id;
		public float LookX, LookY;
		public sbyte Blade;
		public bool Track, Look;
	}

	public struct GameInfo
	{
		public string Phase;
		public int Tick, Period, Blue, Red;
		public bool Overtime;
	}

	public sealed class PlayerInfo
	{
		public ulong Id;
		public string SteamId, Name, Phase, Team, Role, Handedness, Position;
		public int Number, Goals, Assists, SupporterLevel, AdminLevel;
		public bool Muted;
		public int[] Cosmetics; // the 23 customization ids in game order, or null
	}

	public sealed class GoalInfo
	{
		public string Team;
		public int Blue, Red;
		public PlayerInfo Scorer, Assist, SecondAssist;
		public ulong PuckId;
		public float PuckSpeed, ShotSpeed;
	}

	public sealed class Snapshot
	{
		public GameInfo Game;
		public List<PlayerInfo> Players = new List<PlayerInfo>();
		public List<BodyState> Bodies = new List<BodyState>();
		public List<ObjectState> Sticks = new List<ObjectState>();
		public List<ObjectState> Pucks = new List<ObjectState>();
		public List<InputState> Inputs = new List<InputState>();
	}

	/// <summary>
	/// Writes PuckReplayMod's .puckreplay container (PRB1 v7, deflated chunks of delta frames). No game or Unity types.
	/// The caller's thread only fills a memory buffer; compression and disk writes happen on a worker thread.
	/// Chunks go straight into the final layout, so a file cut short by a crash still holds every finished chunk.
	/// </summary>
	public sealed class ReplayWriter
	{
		private const int EventsPerChunk = 300;
		private const int MaxChunkBytes = 1 << 20;
		private static readonly Pose NoPose = new Pose { QW = 1 }; // despawns carry no position, only a valid rotation

		private struct ChunkEntry
		{
			public int First, Last, Events, Length, Stored, Raw;
			public long Offset;
			public uint Crc;
		}

		private readonly string path;
		private readonly FileStream file;
		private readonly BinaryWriter output;
		private readonly long endedTicksOffset;
		private readonly long totalsOffset;
		private readonly MemoryStream chunk = new MemoryStream(1 << 18);
		private readonly BinaryWriter w;
		private readonly MemoryStream keyframes = new MemoryStream();
		private readonly List<ChunkEntry> index = new List<ChunkEntry>();
		private readonly BlockingCollection<Action> work = new BlockingCollection<Action>();
		private readonly Thread worker;

		private readonly Dictionary<ulong, BodyState> lastBodies = new Dictionary<ulong, BodyState>();
		private readonly Dictionary<ulong, Pose> lastSticks = new Dictionary<ulong, Pose>();
		private readonly Dictionary<ulong, Pose> lastPucks = new Dictionary<ulong, Pose>();
		private readonly Dictionary<ulong, InputState> lastInputs = new Dictionary<ulong, InputState>();

		private int keyframeCount, chunkEvents, firstTick, lastTick, totalEvents;
		private volatile Exception error;
		private volatile bool finished;

		/// <summary>First disk or compression failure; the recording can't be completed after one.</summary>
		public Exception Error { get { return error; } }

		/// <summary>The worker has ended: the file was saved, discarded, or Error is set.</summary>
		public bool Finished { get { return finished; } }

		public ReplayWriter(string path, string modVersion, string gameVersion, string serverName, string recordedBy, DateTime startedUtc, int tickRate)
		{
			this.path = path;
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			file = File.Create(path);
			output = new BinaryWriter(file, Encoding.UTF8);
			w = new BinaryWriter(chunk, Encoding.UTF8);
			Magic("PRB1");
			output.Write(7);
			output.Write("PUCK_REPLAY_V2");
			output.Write(5);
			output.Write(modVersion);
			output.Write(gameVersion);
			output.Write(serverName ?? "");
			output.Write(recordedBy);
			output.Write(startedUtc.Ticks);
			output.Flush();
			endedTicksOffset = file.Position;
			output.Write(startedUtc.Ticks); // patched when the recording ends
			output.Write(tickRate);
			output.Flush();
			totalsOffset = file.Position;
			output.Write(0); // total ticks, patched
			output.Write(0); // event count, patched
			output.Write(true); // has scoreboard
			output.Write(false); // has chat
			output.Write(false); // has markers
			output.Flush();
			worker = new Thread(Work) { IsBackground = true, Name = "OPLReplayRecorder writer" };
			worker.Start();
		}

		private void Work()
		{
			foreach (Action action in work.GetConsumingEnumerable())
			{
				if (error != null) continue;
				try { action(); }
				catch (Exception e) { error = e; }
			}
			try { file.Dispose(); }
			catch (Exception e) { error = error ?? e; }
			finished = true;
		}

		private void Magic(string code) { output.Write(Encoding.ASCII.GetBytes(code)); }

		// --- events ------------------------------------------------------------------------------

		public void InitialSnapshot(int tick, Snapshot s)
		{
			Begin(tick, 1);
			Write(w, s);
			End();
		}

		public void Keyframe(int tick, Snapshot s)
		{
			BinaryWriter k = new BinaryWriter(keyframes, Encoding.UTF8);
			k.Write(tick);
			k.Write(true);
			Write(k, s);
			k.Flush();
			keyframeCount++;
		}

		public void PlayerSpawned(int tick, PlayerInfo p) { PlayerLifecycle(tick, 3, p); }
		public void PlayerDespawned(int tick, ulong id) { PlayerLifecycle(tick, 4, new PlayerInfo { Id = id }); }

		private void PlayerLifecycle(int tick, byte kind, PlayerInfo p)
		{
			Begin(tick, kind);
			WriteOptional(w, p);
			lastBodies.Remove(p.Id);
			lastSticks.Remove(p.Id);
			lastInputs.Remove(p.Id);
			End();
		}

		public void BodySpawned(int tick, BodyState b, PlayerInfo p) { Body(tick, 5, b, p); }
		public void BodyDespawned(int tick, ulong id) { Body(tick, 6, new BodyState { Id = id, Pose = NoPose }, null); }

		private void Body(int tick, byte kind, BodyState b, PlayerInfo p)
		{
			Begin(tick, kind);
			WriteBodyLifecycle(w, b, p);
			lastBodies.Remove(b.Id);
			End();
		}

		public void PuckSpawned(int tick, ObjectState o) { Lifecycle(tick, 7, o, lastPucks); }
		public void PuckDespawned(int tick, ulong id) { Lifecycle(tick, 8, new ObjectState { Id = id, Pose = NoPose }, lastPucks); }
		public void StickSpawned(int tick, ObjectState o) { Lifecycle(tick, 14, o, lastSticks); }
		public void StickDespawned(int tick, ulong id) { Lifecycle(tick, 15, new ObjectState { Id = id, Pose = NoPose }, lastSticks); }

		private void Lifecycle(int tick, byte kind, ObjectState o, Dictionary<ulong, Pose> last)
		{
			Begin(tick, kind);
			Write(w, o);
			last.Remove(o.Id);
			End();
		}

		public void GameState(int tick, GameInfo g)
		{
			Begin(tick, 10);
			Write(w, g);
			End();
		}

		public void Scoreboard(int tick, List<PlayerInfo> players)
		{
			Begin(tick, 11);
			w.Write(players.Count);
			foreach (PlayerInfo p in players) Write(w, p);
			End();
		}

		public void Goal(int tick, GoalInfo g)
		{
			Begin(tick, 16);
			w.Write(g.Team ?? "");
			w.Write(g.Blue);
			w.Write(g.Red);
			WriteOptional(w, g.Scorer);
			WriteOptional(w, g.Assist);
			WriteOptional(w, g.SecondAssist);
			w.Write(g.PuckId);
			w.Write(g.PuckSpeed);
			w.Write(g.ShotSpeed);
			End();
		}

		/// <summary>One transform frame. Only values that changed since the last frame in this chunk are written.</summary>
		public void Frame(int tick, List<BodyState> bodies, List<ObjectState> sticks, List<ObjectState> pucks, List<InputState> inputs)
		{
			Begin(tick, 2);
			w.Write(bodies.Count);
			foreach (BodyState b in bodies)
			{
				BodyState o;
				bool had = lastBodies.TryGetValue(b.Id, out o);
				int pose = PoseChanges(had, o.Pose, b.Pose);
				int flags = had ? b.Flags ^ o.Flags : 63;
				int mask = (pose & 3) | (pose & 12) << 7; // velocities are bits 9 and 10
				if (!had || b.Stamina != o.Stamina) mask |= 4;
				if (!had || b.Speed != o.Speed) mask |= 8;
				mask |= (flags & 31) << 4;
				if ((flags & BodyState.Fallen) != 0) mask |= 2048;
				w.Write(b.Id);
				w.Write((ushort)mask);
				WritePose(w, b.Pose, pose);
				if ((mask & 4) != 0) w.Write(b.Stamina);
				if ((mask & 8) != 0) w.Write(b.Speed);
				for (int bit = 0; bit < 6; bit++)
					if ((flags >> bit & 1) != 0) w.Write((b.Flags >> bit & 1) != 0);
				lastBodies[b.Id] = b;
			}
			FrameObjects(sticks, lastSticks);
			FrameObjects(pucks, lastPucks);
			w.Write(inputs.Count);
			foreach (InputState i in inputs)
			{
				InputState o;
				bool had = lastInputs.TryGetValue(i.Id, out o);
				int mask = 0;
				if (!had || i.LookX != o.LookX || i.LookY != o.LookY) mask |= 1;
				if (!had || i.Blade != o.Blade) mask |= 2;
				if (!had || i.Track != o.Track) mask |= 4;
				if (!had || i.Look != o.Look) mask |= 8;
				w.Write(i.Id);
				w.Write((byte)mask);
				if ((mask & 1) != 0) { w.Write(i.LookX); w.Write(i.LookY); }
				if ((mask & 2) != 0) w.Write(i.Blade);
				if ((mask & 4) != 0) w.Write(i.Track);
				if ((mask & 8) != 0) w.Write(i.Look);
				lastInputs[i.Id] = i;
			}
			End();
		}

		private void FrameObjects(List<ObjectState> items, Dictionary<ulong, Pose> last)
		{
			w.Write(items.Count);
			foreach (ObjectState s in items)
			{
				Pose o;
				bool had = last.TryGetValue(s.Id, out o);
				int mask = PoseChanges(had, o, s.Pose);
				w.Write(s.Id);
				w.Write((byte)mask);
				WritePose(w, s.Pose, mask);
				last[s.Id] = s.Pose;
			}
		}

		// --- finishing ---------------------------------------------------------------------------

		/// <summary>Completes the file and moves it to finalPath. Returns at once; poll Finished, or call Wait.</summary>
		public void Save(string finalPath, int totalTicks, DateTime endedUtc)
		{
			FlushChunk();
			int events = totalEvents;
			work.Add(delegate
			{
				long indexStart = file.Position;
				if (keyframeCount > 0)
				{
					Magic("RKF1");
					output.Write(keyframeCount);
					output.Write(keyframes.ToArray());
				}
				Magic("RIDX");
				output.Write(index.Count);
				foreach (ChunkEntry e in index)
				{
					output.Write(e.First);
					output.Write(e.Last);
					output.Write(e.Events);
					output.Write(e.Offset);
					output.Write(e.Length);
					output.Write(1); // deflate
					output.Write(1); // delta frames
					output.Write(e.Stored);
					output.Write(e.Raw);
					output.Write(e.Crc);
				}
				Magic("RFT1");
				output.Write(indexStart);
				output.Write(index.Count);
				output.Flush();
				file.Position = endedTicksOffset;
				output.Write(endedUtc.Ticks);
				output.Flush();
				file.Position = totalsOffset;
				output.Write(totalTicks);
				output.Write(events);
				output.Flush();
				file.Dispose();
				Directory.CreateDirectory(Path.GetDirectoryName(finalPath));
				File.Move(path, finalPath);
			});
			work.CompleteAdding();
		}

		public void Discard()
		{
			work.Add(delegate
			{
				file.Dispose();
				File.Delete(path);
			});
			work.CompleteAdding();
		}

		public bool Wait(int milliseconds) { return worker.Join(milliseconds); }

		// --- chunks ------------------------------------------------------------------------------

		private void Begin(int tick, byte kind)
		{
			if (chunkEvents == 0) firstTick = tick;
			lastTick = tick;
			w.Write(tick);
			w.Write(kind);
			w.Write(true); // has payload
		}

		private void End()
		{
			chunkEvents++;
			totalEvents++;
			if (chunkEvents >= EventsPerChunk || chunk.Length >= MaxChunkBytes) FlushChunk();
		}

		private void FlushChunk()
		{
			if (chunkEvents == 0) return;
			w.Flush();
			byte[] raw = chunk.ToArray();
			ChunkEntry e = new ChunkEntry { First = firstTick, Last = lastTick, Events = chunkEvents, Raw = raw.Length };
			chunk.SetLength(0);
			chunkEvents = 0;
			lastBodies.Clear(); // every chunk can be read on its own
			lastSticks.Clear();
			lastPucks.Clear();
			lastInputs.Clear();
			work.Add(delegate
			{
				MemoryStream packed = new MemoryStream(raw.Length);
				using (DeflateStream d = new DeflateStream(packed, CompressionLevel.Fastest, true)) d.Write(raw, 0, raw.Length);
				e.Crc = Crc32(raw);
				e.Stored = (int)packed.Length;
				e.Length = e.Stored + 36;
				e.Offset = file.Position;
				Magic("RCH1");
				output.Write(e.First);
				output.Write(e.Last);
				output.Write(e.Events);
				output.Write(1); // deflate
				output.Write(1); // delta frames
				output.Write(e.Stored);
				output.Write(e.Raw);
				output.Write(e.Crc);
				output.Write(packed.GetBuffer(), 0, e.Stored);
				output.Flush();
				index.Add(e);
			});
		}

		// --- values ------------------------------------------------------------------------------

		private static int PoseChanges(bool had, Pose a, Pose b)
		{
			if (!had) return 15;
			int m = 0;
			if (a.X != b.X || a.Y != b.Y || a.Z != b.Z) m |= 1;
			if (a.QX != b.QX || a.QY != b.QY || a.QZ != b.QZ || a.QW != b.QW) m |= 2;
			if (a.VX != b.VX || a.VY != b.VY || a.VZ != b.VZ) m |= 4;
			if (a.WX != b.WX || a.WY != b.WY || a.WZ != b.WZ) m |= 8;
			return m;
		}

		private static void WritePose(BinaryWriter w, Pose p, int mask)
		{
			if ((mask & 1) != 0) { w.Write(p.X); w.Write(p.Y); w.Write(p.Z); }
			if ((mask & 2) != 0) { w.Write(p.QX); w.Write(p.QY); w.Write(p.QZ); w.Write(p.QW); }
			if ((mask & 4) != 0) { w.Write(p.VX); w.Write(p.VY); w.Write(p.VZ); }
			if ((mask & 8) != 0) { w.Write(p.WX); w.Write(p.WY); w.Write(p.WZ); }
		}

		private static void Write(BinaryWriter w, ObjectState o)
		{
			w.Write(o.Id);
			WritePose(w, o.Pose, 15);
		}

		private static void WriteBodyLifecycle(BinaryWriter w, BodyState b, PlayerInfo p)
		{
			w.Write(b.Id);
			WritePose(w, b.Pose, 15);
			w.Write((b.Flags & BodyState.Fallen) != 0);
			WriteOptional(w, p);
		}

		private static void Write(BinaryWriter w, GameInfo g)
		{
			w.Write(g.Phase ?? "");
			w.Write(g.Tick);
			w.Write(g.Period);
			w.Write(g.Blue);
			w.Write(g.Red);
			w.Write(g.Overtime);
		}

		private static void WriteOptional(BinaryWriter w, PlayerInfo p)
		{
			w.Write(p != null);
			if (p != null) Write(w, p);
		}

		private static void Write(BinaryWriter w, PlayerInfo p)
		{
			w.Write(p.Id);
			w.Write(p.SteamId ?? "");
			w.Write(p.Name ?? "");
			w.Write(p.Number);
			w.Write(p.Goals);
			w.Write(p.Assists);
			w.Write(p.SupporterLevel);
			w.Write(p.AdminLevel);
			w.Write(p.Phase ?? "");
			w.Write(p.Team ?? "");
			w.Write(p.Role ?? "");
			w.Write(p.Handedness ?? "");
			w.Write(p.Position ?? "");
			w.Write(p.Muted);
			w.Write(p.Cosmetics != null);
			if (p.Cosmetics != null)
				for (int i = 0; i < 23; i++) w.Write(p.Cosmetics[i]);
		}

		private static void Write(BinaryWriter w, Snapshot s)
		{
			w.Write(true); // has game state
			Write(w, s.Game);
			w.Write(s.Players.Count);
			foreach (PlayerInfo p in s.Players) Write(w, p);
			w.Write(s.Bodies.Count);
			foreach (BodyState b in s.Bodies) WriteBodyLifecycle(w, b, s.Players.Find(p => p.Id == b.Id));
			w.Write(s.Pucks.Count);
			foreach (ObjectState o in s.Pucks) Write(w, o);
			w.Write(s.Sticks.Count);
			foreach (ObjectState o in s.Sticks) Write(w, o);
			w.Write(s.Inputs.Count);
			foreach (InputState i in s.Inputs)
			{
				w.Write(i.Id);
				w.Write(i.LookX);
				w.Write(i.LookY);
				w.Write(i.Blade);
				w.Write(i.Track);
				w.Write(i.Look);
			}
		}

		private static readonly uint[] CrcTable = MakeCrcTable();

		private static uint[] MakeCrcTable()
		{
			uint[] t = new uint[256];
			for (uint i = 0; i < 256; i++)
			{
				uint c = i;
				for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
				t[i] = c;
			}
			return t;
		}

		private static uint Crc32(byte[] data)
		{
			uint c = 0xFFFFFFFFu;
			foreach (byte b in data) c = CrcTable[(c ^ b) & 255] ^ (c >> 8);
			return c ^ 0xFFFFFFFFu;
		}
	}
}
