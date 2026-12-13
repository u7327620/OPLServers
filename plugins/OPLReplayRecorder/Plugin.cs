using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OPLReplayRecorder
{
	/// <summary>Records every game on a dedicated server to PuckReplayMod/Replays/*.puckreplay. Does nothing on clients.</summary>
	public class Plugin : IPuckPlugin
	{
		public const string Version = "1.0.0";
		private static GameObject host;

		public bool OnEnable()
		{
			try
			{
				if (!ApplicationManager.IsDedicatedGameServer)
				{
					Log("Not a dedicated server, staying idle.");
					return true;
				}
				host = new GameObject("OPLReplayRecorder");
				Object.DontDestroyOnLoad(host);
				host.AddComponent<Recorder>();
				Log("Enabled " + Version + ".");
				return true;
			}
			catch (Exception e)
			{
				Debug.LogError("[OPLReplayRecorder] Failed to enable: " + e);
				return false;
			}
		}

		public bool OnDisable()
		{
			if (host != null)
			{
				Recorder r = host.GetComponent<Recorder>();
				if (r != null) r.Shutdown();
				Object.Destroy(host);
				host = null;
			}
			return true;
		}

		public static void Log(string message) { Debug.Log("[OPLReplayRecorder] " + message); }
		public static void Warn(string message) { Debug.LogWarning("[OPLReplayRecorder] " + message); }
	}

	/// <summary>Settings, read from PuckReplayMod's own config file so existing server settings carry over. Never written.</summary>
	public sealed class Settings
	{
		public int Rate = 30, StorageLimitMb = 10240, MinPlayers = 1, MinSeconds = 30;
		public bool Announce = true, AutoStart = true;

		public static Settings Load(string path)
		{
			Settings s = new Settings();
			try
			{
				if (!File.Exists(path))
				{
					Plugin.Log(path + " not found, using defaults.");
					return s;
				}
				JObject j = JObject.Parse(File.ReadAllText(path));
				s.Rate = Math.Max(1, Math.Min(60, (int?)j["recordingRate"] ?? s.Rate));
				s.StorageLimitMb = (int?)j["storageLimitMb"] ?? s.StorageLimitMb;
				s.Announce = (bool?)j["announceRecordingStatus"] ?? s.Announce;
				JObject start = j["startRecordingOnGameStart"] as JObject, end = j["endRecordingOnGameEnd"] as JObject;
				if (start != null)
				{
					s.AutoStart = (bool?)start["enabled"] ?? s.AutoStart;
					s.MinPlayers = (int?)start["minimumPlayersRequired"] ?? s.MinPlayers;
				}
				if (end != null) s.MinSeconds = (int?)end["minimumReplayTimeSeconds"] ?? s.MinSeconds;
				return s;
			}
			catch (Exception e)
			{
				Plugin.Warn("Could not read " + path + ", using defaults: " + e.Message);
				return new Settings();
			}
		}
	}
}
