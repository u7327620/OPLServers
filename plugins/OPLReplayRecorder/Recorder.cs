using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace OPLReplayRecorder
{
	/// <summary>Follows the game phase, samples every player, stick and puck, and hands them to a ReplayWriter.</summary>
	public sealed class Recorder : MonoBehaviour
	{
		private const string TempExtension = ".recording";
		private const int KeyframeSeconds = 30;

		private sealed class Saving
		{
			public ReplayWriter Writer;
			public string Path;
		}

		private Settings settings;
		private string replayDir, tempDir;
		private ReplayWriter writer; // null while not recording
		private string fileName;
		private int tick, nextKeyframe;
		private float accumulator;
		private bool failedThisGame, subscribed;
		private readonly List<Saving> saving = new List<Saving>();

		private readonly HashSet<ulong> knownPlayers = new HashSet<ulong>(), knownBodies = new HashSet<ulong>(),
			knownSticks = new HashSet<ulong>(), knownPucks = new HashSet<ulong>(), seen = new HashSet<ulong>();
		private readonly List<ulong> gone = new List<ulong>();
		private readonly List<Player> players = new List<Player>();
		private readonly List<Puck> pucks = new List<Puck>();
		private readonly List<BodyState> bodyStates = new List<BodyState>();
		private readonly List<ObjectState> stickStates = new List<ObjectState>(), puckStates = new List<ObjectState>();
		private readonly List<InputState> inputStates = new List<InputState>();

		private void Awake()
		{
			string root = Path.Combine(Path.GetFullPath("."), "PuckReplayMod");
			replayDir = Path.Combine(root, "Replays");
			tempDir = Path.Combine(root, "Temp");
			settings = Settings.Load(Path.Combine("config", "puck_replay_mod_config.json"));
			RescueUnfinished();
			EventManager.Subscribe<GameStateChanged>(OnGameStateChanged);
			EventManager.Subscribe<GoalScored>(OnGoalScored);
			subscribed = true;
			Plugin.Log(settings.AutoStart
				? "Recording every game at " + settings.Rate + " Hz, from " + settings.MinPlayers + " player(s), to " + replayDir + "."
				: "Recording is OFF (startRecordingOnGameStart.enabled is false in config/puck_replay_mod_config.json).");
		}

		/// <summary>Keep what a crash or kill left behind: every finished chunk in it is readable.</summary>
		private void RescueUnfinished()
		{
			try
			{
				if (!Directory.Exists(tempDir)) return;
				foreach (string f in Directory.GetFiles(tempDir, "*" + TempExtension))
				{
					Directory.CreateDirectory(replayDir);
					string to = Path.Combine(replayDir, Path.GetFileNameWithoutExtension(f) + "_partial.puckreplay");
					File.Move(f, to);
					Plugin.Warn("Kept an unfinished recording as " + to);
				}
			}
			catch (Exception e) { Plugin.Warn("Could not keep unfinished recordings: " + e.Message); }
		}

		// --- when to record ----------------------------------------------------------------------

		private void OnGameStateChanged(GameStateChanged message)
		{
			try
			{
				GamePhase from = message.OldGameState.Phase, to = message.NewGameState.Phase;
				if (from == to) return;
				if (writer != null && (to == GamePhase.GameOver || to == GamePhase.None || to == GamePhase.Warmup || to == GamePhase.PreGame))
				{
					if (to == GamePhase.GameOver) // otherwise scores and positions have already been reset
					{
						writer.GameState(tick, Convert(message.NewGameState));
						writer.Scoreboard(tick, PlayerInfos());
					}
					Stop(to == GamePhase.GameOver ? "game over" : "game ended early", to != GamePhase.GameOver);
				}
				if (to == GamePhase.PreGame) failedThisGame = false;
				// FaceOff covers games that skip PreGame, so a game is never missed entirely
				if (writer == null && !failedThisGame && (to == GamePhase.PreGame || to == GamePhase.FaceOff)) TryStart();
			}
			catch (Exception e) { Fail(e); }
		}

		private void TryStart()
		{
			if (!settings.AutoStart || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
			Collect();
			int humans = players.Count(p => !p.IsBot);
			if (humans < settings.MinPlayers)
			{
				Plugin.Log("Not recording: " + humans + " of " + settings.MinPlayers + " players.");
				return;
			}
			DateTime now = DateTime.UtcNow;
			fileName = "server_replay_" + now.ToString("yyyyMMdd_HHmmss");
			ServerManager server = FindAnyObjectByType<ServerManager>();
			string serverName = server != null && server.ServerConfig != null ? server.ServerConfig.name : "Puck server";
			writer = new ReplayWriter(Path.Combine(tempDir, fileName + TempExtension), "OPL " + Plugin.Version,
				ApplicationManager.Version.ToString(), serverName, "Puck Dedicated Server", now, settings.Rate);
			tick = 0;
			accumulator = 0f;
			nextKeyframe = KeyframeSeconds * settings.Rate;
			Snapshot s = TakeSnapshot();
			writer.InitialSnapshot(0, s);
			writer.Scoreboard(0, s.Players);
			writer.Keyframe(0, s);
			Reset(knownPlayers, s.Players.Select(p => p.Id));
			Reset(knownBodies, s.Bodies.Select(b => b.Id));
			Reset(knownSticks, s.Sticks.Select(o => o.Id));
			Reset(knownPucks, s.Pucks.Select(o => o.Id));
			Plugin.Log("Recording " + fileName + " (" + humans + " players).");
			Announce("Replay recording started automatically for this game.");
		}

		private void Stop(string reason, bool checkLength)
		{
			ReplayWriter done = writer;
			writer = null;
			float seconds = tick / (float)settings.Rate;
			if (checkLength && seconds < settings.MinSeconds)
			{
				done.Discard();
				Plugin.Log("Discarded a " + seconds.ToString("0") + " s recording (" + reason + ").");
				return;
			}
			string path = Path.Combine(replayDir, fileName + ".puckreplay");
			done.Save(path, tick, DateTime.UtcNow);
			saving.Add(new Saving { Writer = done, Path = path });
			Plugin.Log("Recording stopped after " + seconds.ToString("0") + " s (" + reason + "), saving.");
			Announce("Replay recording stopped, saving.");
		}

		/// <summary>Give up on this recording rather than ever disturb the game.</summary>
		private void Fail(Exception e)
		{
			Plugin.Warn("Recording stopped by an error: " + e);
			failedThisGame = true;
			ReplayWriter broken = writer;
			writer = null;
			if (broken == null) return;
			try
			{
				string path = Path.Combine(replayDir, fileName + "_partial.puckreplay");
				broken.Save(path, tick, DateTime.UtcNow);
				saving.Add(new Saving { Writer = broken, Path = path });
			}
			catch (Exception again) { Plugin.Warn("Could not save the partial recording: " + again.Message); }
		}

		public void Shutdown()
		{
			if (!subscribed) return;
			subscribed = false;
			EventManager.Unsubscribe<GameStateChanged>(OnGameStateChanged);
			EventManager.Unsubscribe<GoalScored>(OnGoalScored);
			if (writer != null)
			{
				try { Stop("server stopping", true); }
				catch (Exception e) { Fail(e); }
			}
			foreach (Saving s in saving) s.Writer.Wait(10000);
			ReportSaved();
		}

		private void OnApplicationQuit() { Shutdown(); }

		private void ReportSaved()
		{
			for (int i = saving.Count - 1; i >= 0; i--)
			{
				Saving s = saving[i];
				if (!s.Writer.Finished) continue;
				saving.RemoveAt(i);
				if (s.Writer.Error != null)
				{
					Plugin.Warn("Could not save " + s.Path + ": " + s.Writer.Error);
					continue;
				}
				Plugin.Log("Saved " + s.Path + " (" + (new FileInfo(s.Path).Length / 1048576f).ToString("0.0") + " MB).");
				Prune();
			}
		}

		/// <summary>Oldest replays go first once the folder passes storageLimitMb, as PuckReplayMod did.</summary>
		private void Prune()
		{
			if (settings.StorageLimitMb <= 0) return;
			try
			{
				long limit = settings.StorageLimitMb * 1048576L, total = 0;
				foreach (FileInfo f in new DirectoryInfo(replayDir).GetFiles("server_replay_*.puckreplay").OrderByDescending(f => f.LastWriteTimeUtc))
				{
					total += f.Length;
					if (total <= limit) continue;
					f.Delete();
					Plugin.Log("Deleted " + f.Name + " to stay under " + settings.StorageLimitMb + " MB.");
				}
			}
			catch (Exception e) { Plugin.Warn("Could not check replay storage: " + e.Message); }
		}

		private void Announce(string text)
		{
			if (!settings.Announce) return;
			try
			{
				ChatManager chat = FindAnyObjectByType<ChatManager>();
				if (chat != null) chat.Server_BroadcastChatMessage(text, "#2ecc71");
			}
			catch (Exception e) { Plugin.Warn("Could not announce: " + e.Message); }
		}

		// --- sampling ----------------------------------------------------------------------------

		private void Update()
		{
			try
			{
				if (saving.Count > 0) ReportSaved();
				if (writer == null) return;
				if (writer.Error != null) throw writer.Error;
				float step = 1f / settings.Rate;
				accumulator += Time.unscaledDeltaTime;
				// after a server hitch, repeat samples so the timeline stays in step with real time (up to 1 s)
				for (int i = 0; i < settings.Rate && accumulator >= step; i++)
				{
					accumulator -= step;
					Sample();
				}
				if (accumulator >= step) accumulator = 0f;
			}
			catch (Exception e) { Fail(e); }
		}

		private void Sample()
		{
			tick++;
			Collect();
			RecordSpawns();
			writer.GameState(tick, Convert(GlobalStateManager.GameState));
			FillStates();
			writer.Frame(tick, bodyStates, stickStates, puckStates, inputStates);
			if (tick < nextKeyframe) return;
			writer.Keyframe(tick, TakeSnapshot());
			nextKeyframe += KeyframeSeconds * settings.Rate;
		}

		private void OnGoalScored(GoalScored m)
		{
			if (writer == null) return;
			try
			{
				GameState g = GlobalStateManager.GameState;
				// the score goes up with the phase change, which may come just before or just after this event
				writer.Goal(tick, new GoalInfo
				{
					Team = m.ByTeam.ToString(),
					Blue = g.BlueScore + (m.ByTeam == PlayerTeam.Blue && g.Phase != GamePhase.BlueScore ? 1 : 0),
					Red = g.RedScore + (m.ByTeam == PlayerTeam.Red && g.Phase != GamePhase.RedScore ? 1 : 0),
					Scorer = Describe(m.GoalPlayer),
					Assist = Describe(m.AssistPlayer),
					SecondAssist = Describe(m.SecondAssistPlayer),
					PuckId = m.Puck != null ? m.Puck.NetworkObjectId : 0UL,
					PuckSpeed = m.Puck != null ? m.Puck.Speed : 0f,
					ShotSpeed = m.Puck != null ? m.Puck.ShotSpeed : 0f
				});
				writer.Scoreboard(tick, PlayerInfos());
			}
			catch (Exception e) { Fail(e); }
		}

		private void Collect()
		{
			players.Clear();
			pucks.Clear();
			foreach (Player p in PlayerRegistry.GetPlayers(false))
				if (p != null && p.IsSpawned && !p.IsReplay) players.Add(p);
			foreach (Puck p in PuckRegistry.GetPucks(false))
				if (p != null && p.IsSpawned && !p.IsReplay) pucks.Add(p);
		}

		private void RecordSpawns()
		{
			seen.Clear();
			foreach (Player p in players)
				if (seen.Add(p.OwnerClientId) && !knownPlayers.Contains(p.OwnerClientId)) writer.PlayerSpawned(tick, Describe(p));
			Departed(knownPlayers, writer.PlayerDespawned);
			seen.Clear();
			foreach (Player p in players)
				if (p.PlayerBody != null && seen.Add(p.OwnerClientId) && !knownBodies.Contains(p.OwnerClientId))
					writer.BodySpawned(tick, State(p.OwnerClientId, p.PlayerBody), Describe(p));
			Departed(knownBodies, writer.BodyDespawned);
			seen.Clear();
			foreach (Player p in players)
				if (p.Stick != null && seen.Add(p.OwnerClientId) && !knownSticks.Contains(p.OwnerClientId))
					writer.StickSpawned(tick, State(p.OwnerClientId, p.Stick.SynchronizedObject));
			Departed(knownSticks, writer.StickDespawned);
			seen.Clear();
			foreach (Puck p in pucks)
				if (seen.Add(p.NetworkObjectId) && !knownPucks.Contains(p.NetworkObjectId))
					writer.PuckSpawned(tick, State(p.NetworkObjectId, p.SynchronizedObject));
			Departed(knownPucks, writer.PuckDespawned);
		}

		/// <summary>Reports ids in known that are no longer in seen, then makes known equal to seen.</summary>
		private void Departed(HashSet<ulong> known, Action<int, ulong> report)
		{
			gone.Clear();
			foreach (ulong id in known)
				if (!seen.Contains(id)) gone.Add(id);
			foreach (ulong id in gone)
			{
				report(tick, id);
				known.Remove(id);
			}
			known.UnionWith(seen);
		}

		private static void Reset(HashSet<ulong> set, IEnumerable<ulong> ids)
		{
			set.Clear();
			set.UnionWith(ids);
		}

		private void FillStates()
		{
			bodyStates.Clear();
			stickStates.Clear();
			puckStates.Clear();
			inputStates.Clear();
			foreach (Player p in players)
			{
				ulong id = p.OwnerClientId;
				if (p.PlayerBody != null) bodyStates.Add(State(id, p.PlayerBody));
				if (p.Stick != null) stickStates.Add(State(id, p.Stick.SynchronizedObject));
				PlayerInput i = p.PlayerInput;
				if (i == null) continue;
				Vector2 look = i.LookAngleInput.ServerValue;
				inputStates.Add(new InputState
				{
					Id = id, LookX = look.x, LookY = look.y, Blade = i.BladeAngleInput.ServerValue,
					Track = i.TrackInput.ServerValue, Look = i.LookInput.ServerValue
				});
			}
			foreach (Puck p in pucks) puckStates.Add(State(p.NetworkObjectId, p.SynchronizedObject));
		}

		private Snapshot TakeSnapshot()
		{
			Collect();
			FillStates();
			Snapshot s = new Snapshot { Game = Convert(GlobalStateManager.GameState), Players = players.Select(Describe).ToList() };
			s.Bodies.AddRange(bodyStates);
			s.Sticks.AddRange(stickStates);
			s.Pucks.AddRange(puckStates);
			s.Inputs.AddRange(inputStates);
			return s;
		}

		private List<PlayerInfo> PlayerInfos()
		{
			Collect();
			return players.Select(Describe).ToList();
		}

		private static GameInfo Convert(GameState g)
		{
			return new GameInfo
			{
				Phase = g.Phase.ToString(), Tick = g.Tick, Period = g.Period, Blue = g.BlueScore, Red = g.RedScore, Overtime = g.IsOvertime
			};
		}

		private static ObjectState State(ulong id, SynchronizedObject o)
		{
			SynchronizedObjectPose p = o.GetPose();
			return new ObjectState
			{
				Id = id,
				Pose = new Pose
				{
					X = p.Position.x, Y = p.Position.y, Z = p.Position.z,
					QX = p.Rotation.x, QY = p.Rotation.y, QZ = p.Rotation.z, QW = p.Rotation.w,
					VX = p.LinearVelocity.x, VY = p.LinearVelocity.y, VZ = p.LinearVelocity.z,
					WX = p.AngularVelocity.x, WY = p.AngularVelocity.y, WZ = p.AngularVelocity.z
				}
			};
		}

		private static BodyState State(ulong id, PlayerBody b)
		{
			return new BodyState
			{
				Id = id,
				Pose = State(id, b.SynchronizedObject).Pose,
				Stamina = b.Stamina,
				Speed = b.Speed,
				Flags = (b.IsSprinting ? BodyState.Sprinting : 0) | (b.IsSliding ? BodyState.Sliding : 0)
					| (b.IsStopping ? BodyState.Stopping : 0) | (b.IsExtendedLeft ? BodyState.ExtendedLeft : 0)
					| (b.IsExtendedRight ? BodyState.ExtendedRight : 0) | (b.HasFallen ? BodyState.Fallen : 0)
			};
		}

		private static PlayerInfo Describe(Player p)
		{
			if (p == null) return null;
			PlayerCustomizationState c = p.CustomizationState;
			return new PlayerInfo
			{
				Id = p.OwnerClientId,
				SteamId = p.SteamId,
				Name = p.Username,
				Number = p.Number,
				Goals = p.Goals,
				Assists = p.Assists,
				SupporterLevel = p.SupporterLevel,
				AdminLevel = p.AdminLevel,
				Phase = p.Phase.ToString(),
				Team = p.Team.ToString(),
				Role = p.Role.ToString(),
				Handedness = p.Handedness.ToString(),
				Position = p.PlayerPosition != null ? p.PlayerPosition.Name : "",
				Muted = p.IsMuted,
				Cosmetics = new[]
				{
					c.FlagID, c.HeadgearIDBlueAttacker, c.HeadgearIDRedAttacker, c.HeadgearIDBlueGoalie, c.HeadgearIDRedGoalie,
					c.MustacheID, c.BeardID, c.JerseyIDBlueAttacker, c.JerseyIDRedAttacker, c.JerseyIDBlueGoalie, c.JerseyIDRedGoalie,
					c.StickSkinIDBlueAttacker, c.StickSkinIDRedAttacker, c.StickSkinIDBlueGoalie, c.StickSkinIDRedGoalie,
					c.StickShaftTapeIDBlueAttacker, c.StickShaftTapeIDRedAttacker, c.StickShaftTapeIDBlueGoalie, c.StickShaftTapeIDRedGoalie,
					c.StickBladeTapeIDBlueAttacker, c.StickBladeTapeIDRedAttacker, c.StickBladeTapeIDBlueGoalie, c.StickBladeTapeIDRedGoalie
				}
			};
		}
	}
}
