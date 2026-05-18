using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Coop.Game.SaveTransfer;
using Coop.Multiplayer;
using Coop.Multiplayer.Network;
using Coop.Network;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Coop.Game
{
	public class CoopServer
	{
		private CoopServer()
		{
		}

		public static CoopServer Instance
		{
			get
			{
				return CoopServer.instance.Value;
			}
		}

		public Server Current { get; private set; }

		public string StartServer()
		{
			CoopServer.Logger.Info("[COOP] CoopServer.StartServer() called. Campaign.Current={camp}", (Campaign.Current != null) ? "loaded" : "null");
			bool flag = Campaign.Current == null;
			string text;
			if (flag)
			{
				CoopServer.Logger.Warn("[COOP] Cannot start server: no Campaign loaded. Load a Campaign save (or Sandbox Campaign) first, then run coop.start_local_server from the console after the map appears.");
				text = "[COOP] Cannot start server: no Campaign loaded. Load a Campaign save (or Sandbox Campaign) first, then run coop.start_local_server from the console after the map appears.";
			}
			else
			{
				try
				{
					text = this.StartInternal();
				}
				catch (Exception ex)
				{
					CoopServer.Logger.Error(ex, "[COOP] CoopServer.StartServer() failed.");
					text = "[COOP] ERROR in StartServer: " + ex.Message + "\n" + ex.StackTrace;
				}
			}
			return text;
		}

		public string StartServerSandbox()
		{
			CoopServer.Logger.Info("[COOP] CoopServer.StartServerSandbox() — Campaign.Current={c}", Campaign.Current != null ? "loaded" : "null");
			// Sandbox modunda Campaign.Current null olabilir — entity kayıt EntityManager.InitRoom'da zaten null check yapar
			string text;
			try
			{
				text = this.StartInternal();
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] CoopServer.StartServerSandbox() failed.");
				text = "[COOP] ERROR in StartServerSandbox: " + ex.Message + "\n" + ex.StackTrace;
			}
			return text;
		}

		private string StartInternal()
		{
			CoopServer.Logger.Info<string, string, string>("[COOP] StartInternal() — Current={cur} State={state} netManager={nm}", 
				(this.Current == null) ? "null" : "exists",
				(this.Current == null) ? "N/A" : this.Current.State.ToString(),
				(this.netManager == null) ? "null" : "exists");
			lock (this.gameplayReadyLock)
			{
				this.gameplayReadyClientCount = 0;
			}
			lock (this.timeBroadcastLock)
			{
				this.hasLastHostTimeBroadcast = false;
			}
			this.PauseCampaignForServerStart();
			this.RequestFreshSaveForTransfer();
			
			// Eğer server var ama Running state'inde değilse, kapatıp yeniden başlat
			if (this.Current != null && this.Current.State != Server.EState.Running)
			{
				CoopServer.Logger.Warn("[COOP] Server exists but not in Running state ({state}) — shutting down and recreating.", this.Current.State);
				try
				{
					this.Current.Stop();
					this.Current = null;
				}
				catch (Exception ex)
				{
					CoopServer.Logger.Warn(ex, "[COOP] Error stopping existing server — forcing null.");
					this.Current = null;
				}
			}
			
			bool flag = this.Current == null;
			if (flag)
			{
				Server.EType etype = Server.EType.Threaded;
				CoopServer.Logger.Info<Server.EType>("[COOP] Creating Server (eType={t})...", etype);
				this.Current = new Server(etype);
				bool flag2 = this.Current == null;
				if (flag2)
				{
					throw new InvalidOperationException("[COOP] new Server() returned null.");
				}
				CoopServer.Logger.Info("[COOP] Server created OK.");
				
				// Log dosyasını host olarak rename et
				try
				{
					Common.Logging.RenameLogBasedOnRole(isClient: false);
				}
				catch (Exception ex)
				{
					CoopServer.Logger.Warn(ex, "[COOP] Failed to rename log file for host role");
				}
				
				CoopServer.Logger.Info("[COOP] Creating CoopServerRail + GameEnvironmentServer...");
				this.railServer = new CoopServerRail(this.Current, new GameEnvironmentServer());
				CoopServer.Logger.Info("[COOP] CoopServerRail created OK.");
				this.Current.Updateables.Add(this.railServer);
				this.Current.OnClientConnected += this.OnClientConnected;
				bool flag3 = etype == Server.EType.Direct;
				if (flag3)
				{
					bool flag4 = Main.Instance == null;
					if (flag4)
					{
						CoopServer.Logger.Warn("[COOP] StartInternal: Main.Instance is null — cannot add to Updateables.");
					}
					else
					{
						Main.Instance.Updateables.Add(this.Current);
					}
				}
				CoopServer.Logger.Info("[COOP] Starting server with ServerConfiguration...");
				this.Current.Start(new ServerConfiguration());
				CoopServer.Logger.Info("[COOP] Server.Start() OK.");
				
				// CRITICAL: ActiveConfig'in set edilmesini bekle — State machine async davranış gösterebilir
				int configRetry = 0;
				while (this.Current.ActiveConfig == null && configRetry < 20)
				{
					CoopServer.Logger.Debug("[COOP] Waiting for ActiveConfig to be set... retry {r}", configRetry);
					System.Threading.Thread.Sleep(50);
					configRetry++;
				}
				if (this.Current.ActiveConfig == null)
				{
					CoopServer.Logger.Error("[COOP] CRITICAL: ActiveConfig is still null after server start!");
					throw new InvalidOperationException("Server ActiveConfig failed to initialize");
				}
				CoopServer.Logger.Info("[COOP] ActiveConfig verified: LanPort={port}", this.Current.ActiveConfig.LanPort);
			}
			else
			{
				CoopServer.Logger.Info("[COOP] Server already running — skipping creation.");
			}
			bool flag5 = this.netManager == null;
			if (flag5)
			{
				CoopServer.Logger.Info("[COOP] Creating LiteNetManagerServer...");
				this.netManager = new LiteNetManagerServer(this.Current, new SaveData());
				bool flag6 = this.netManager == null;
				if (flag6)
				{
					throw new InvalidOperationException("[COOP] new LiteNetManagerServer() returned null.");
				}
				this.netManager.StartListening();
				NLog.Logger logger = CoopServer.Logger;
				string text = "[COOP] Network listener started on port {port}.";
				ServerConfiguration activeConfig = this.Current.ActiveConfig;
				logger.Info<int?>(text, (activeConfig != null) ? new int?(activeConfig.LanPort) : null);
			}
			else
			{
				CoopServer.Logger.Info("[COOP] LiteNetManagerServer already exists — skipping.");
			}
			bool flag7 = this.saveTransferServer == null;
			if (flag7)
			{
				string text2 = CoopServer.ResolveSaveFilePath();
				this.saveTransferServer = new SaveTransferServer();
				this.saveTransferServer.Start(CoopServer.ResolveSaveFilePath);
				CoopServer.Logger.Info<int, string>("[COOP] SaveTransferServer started on TCP {port} — resolving current save on each client request. Initial file='{file}'.", 4202, text2 != null ? Path.GetFileName(text2) : "pending");
			}
			string text3 = this.ToString();
			CoopServer.Logger.Info("[COOP] StartInternal() complete. State: {s}", text3);
			return text3;
		}

		public bool IsSaveTransferRunning
		{
			get
			{
				return this.saveTransferServer != null;
			}
		}

		public bool HasPendingOrUnreadyConnections
		{
			get
			{
				if (this.Current == null)
				{
					return false;
				}
				int pendingCount;
				lock (this.pendingConnections)
				{
					pendingCount = this.pendingConnections.Count;
				}
				if (pendingCount > 0)
				{
					return true;
				}

				int readyPlayers = 0;
				try
				{
					readyPlayers = this.railServer?.entityManager?.GetConnectedPlayerCount() ?? 0;
				}
				catch
				{
					readyPlayers = 0;
				}
				lock (this.gameplayReadyLock)
				{
					readyPlayers = Math.Max(readyPlayers, this.gameplayReadyClientCount);
				}
				if (readyPlayers <= 0)
				{
					return true;
				}
				return false;
			}
		}

		public void MarkClientGameplayReady()
		{
			lock (this.gameplayReadyLock)
			{
				this.gameplayReadyClientCount = Math.Max(this.gameplayReadyClientCount, 1);
			}
			CoopServer.Logger.Info("[COOP] Gameplay client marked ready.");
			GameLoopRunner.RunOnMainThread(delegate
			{
				try
				{
					if (Campaign.Current == null)
					{
						return;
					}

					Campaign.Current.TimeControlMode = CampaignTimeControlMode.UnstoppablePlay;
					CoopRuntimeGuards.ForceNoPause(Campaign.Current);
					this.BroadcastHostTimeControl(Campaign.Current.TimeControlMode);
					CoopServer.Logger.Info("[COOP] Host time unlocked after client gameplay ready.");
				}
				catch (Exception ex)
				{
					CoopServer.Logger.Warn(ex, "[COOP] Failed to unlock host time after gameplay ready.");
				}
			}, false);
		}

		public void BroadcastHostTimeControl(CampaignTimeControlMode mode)
		{
			if (this.Current == null || this.railServer == null)
			{
				return;
			}

			lock (this.timeBroadcastLock)
			{
				if (this.hasLastHostTimeBroadcast && this.lastHostTimeBroadcast == mode)
				{
					return;
				}
				this.lastHostTimeBroadcast = mode;
				this.hasLastHostTimeBroadcast = true;
			}

			try
			{
				this.railServer.entityManager.QueueBroadcastTimeControlToClients(mode);
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Warn(ex, "[COOP] Failed to queue host time control broadcast.");
			}
		}

		public void ShutDownServer()
		{
			CoopServer.Logger.Info("[COOP] CoopServer.ShutDownServer() called.");
			try
			{
				// Bekleyen bağlantıları reddet
				lock (this.pendingConnections)
				{
					foreach (var conn in this.pendingConnections)
					{
						try { conn.Disconnect(EDisconnectReason.ServerShutDown); } catch { }
					}
				this.pendingConnections.Clear();
				}
				lock (this.gameplayReadyLock)
				{
					this.gameplayReadyClientCount = 0;
				}
				lock (this.timeBroadcastLock)
				{
					this.hasLastHostTimeBroadcast = false;
				}

				Server server = this.Current;
				if (server != null)
				{
					server.Stop();
				}
				LiteNetManagerServer netManager = this.netManager;
				if (netManager != null)
				{
					netManager.Stop();
				}
				SaveTransferServer saveTransferServer = this.saveTransferServer;
				if (saveTransferServer != null)
				{
					saveTransferServer.Stop();
				}
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] ShutDownServer() threw during stop.");
			}
			this.netManager = null;
			this.Current = null;
			this.saveTransferServer = null;
			CoopServer.Logger.Info("[COOP] Server shut down.");
		}

		public override string ToString()
		{
			bool flag = this.Current == null;
			string text;
			if (flag)
			{
				text = "Server not running.";
			}
			else
			{
				text = this.Current.ToString();
			}
			return text;
		}

		private void OnClientConnected(ConnectionServer connection)
		{
			try
			{
				string ip = connection?.ToString() ?? "?";
				CoopServer.Logger.Info("[COOP] Bağlantı isteği geldi: {ip}", ip);

				lock (this.pendingConnections)
				{
					this.pendingConnections.Add(connection);
				}

				// In-game bildirim (sarı renk ile)
				GameLoopRunner.RunOnMainThread(delegate
				{
					int index;
					lock (this.pendingConnections)
					{
						index = this.pendingConnections.IndexOf(connection);
					}
					InformationManager.DisplayMessage(new InformationMessage(
						string.Format("[COOP] {0} wants to join (#{1}) — accept: coop.accept {1} | decline: coop.decline {1}", ip, index),
						Color.FromUint(0xFFFF00u)));
				}, false);
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] OnClientConnected threw an exception.");
			}
		}

		/// <summary>
		/// Bekleyen bağlantıyı kabul eder ve oyuna dahil eder.
		/// </summary>
		public string AcceptPendingConnection(int index)
		{
			ConnectionServer connection;
			lock (this.pendingConnections)
			{
				if (index < 0 || index >= this.pendingConnections.Count)
					return string.Format("[COOP] Invalid index. Pending connections: {0}", this.pendingConnections.Count);
				connection = this.pendingConnections[index];
				this.pendingConnections.RemoveAt(index);
			}
			try
			{
				connection.OnClientJoined += this.railServer.ClientJoined;
				connection.OnDisconnected += this.railServer.Disconnected;
				connection.AcceptClient();
				CoopServer.Logger.Info("[COOP] Connection accepted: {conn}", connection);
				return "[COOP] Connection accepted.";
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] AcceptPendingConnection failed.");
				return "[COOP] ERROR: " + ex.Message;
			}
		}

		/// <summary>
		/// Bekleyen bağlantıyı reddeder ve bağlantıyı keser.
		/// </summary>
		public string DeclinePendingConnection(int index)
		{
			ConnectionServer connection;
			lock (this.pendingConnections)
			{
				if (index < 0 || index >= this.pendingConnections.Count)
					return string.Format("[COOP] Invalid index. Pending connections: {0}", this.pendingConnections.Count);
				connection = this.pendingConnections[index];
				this.pendingConnections.RemoveAt(index);
			}
			try
			{
				connection.Disconnect(EDisconnectReason.ClientLeft);
				CoopServer.Logger.Info("[COOP] Connection declined: {conn}", connection);
				return "[COOP] Connection declined.";
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] DeclinePendingConnection failed.");
				return "[COOP] ERROR: " + ex.Message;
			}
		}

		/// <summary>
		/// Bekleyen bağlantıları listeler.
		/// </summary>
		public string ListPendingConnections()
		{
			lock (this.pendingConnections)
			{
				if (this.pendingConnections.Count == 0)
					return "[COOP] No pending connections.";
				var lines = new System.Text.StringBuilder("[COOP] Pending connections:\n");
				for (int i = 0; i < this.pendingConnections.Count; i++)
					lines.AppendFormat("  [{0}] {1}\n", i, this.pendingConnections[i].Network?.ToString() ?? "?");
				return lines.ToString();
			}
		}

		private static string ResolveSaveFilePath()
		{
			string text2;
			try
			{
				string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Game Saves");
				bool flag = !Directory.Exists(text);
				if (flag)
				{
					CoopServer.Logger.Warn("[COOP] Save directory not found: '{dir}'", text);
					text2 = null;
				}
				else
				{
					string activeSavePath = CoopServer.ResolveActiveSaveSlotPath(text);
					if (activeSavePath != null)
					{
						return activeSavePath;
					}

					string[] files = Directory.GetFiles(text, "*.sav");
					// Client save dosyasını (coop_received.sav) hariç tut
					files = files.Where(f => !Path.GetFileName(f).Equals("coop_received.sav", StringComparison.OrdinalIgnoreCase)).ToArray();
					bool flag2 = files.Length == 0;
					if (flag2)
					{
						CoopServer.Logger.Warn("[COOP] No .sav files found in '{dir}' (excluding coop_received.sav)", text);
						text2 = null;
					}
					else
					{
						string text3 = files.OrderByDescending(new Func<string, DateTime>(File.GetLastWriteTime)).First<string>();
						CoopServer.Logger.Info("[COOP] Resolved active save: '{path}'", text3);
						text2 = text3;
					}
				}
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Error(ex, "[COOP] ResolveSaveFilePath failed.");
				text2 = null;
			}
			return text2;
		}

		private void PauseCampaignForServerStart()
		{
			try
			{
				if (Campaign.Current == null)
				{
					return;
				}
				if (TaleWorlds.CampaignSystem.Party.MobileParty.MainParty != null)
				{
					Persistence.World.ClientHeroData.ApplyStartingResources(
						TaleWorlds.CampaignSystem.Party.MobileParty.MainParty.LeaderHero ?? Hero.MainHero,
						TaleWorlds.CampaignSystem.Party.MobileParty.MainParty);
				}
				Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
				InformationManager.DisplayMessage(new InformationMessage("[COOP] Server starting. Time paused until client is ready.", Color.FromUint(0xFFFF00u)));
				CoopServer.Logger.Info("[COOP] Campaign time paused for server start.");
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Warn(ex, "[COOP] Failed to pause campaign for server start.");
			}
		}

		private void RequestFreshSaveForTransfer()
		{
			try
			{
				if (Campaign.Current == null || Campaign.Current.SaveHandler == null)
				{
					return;
				}
				if (Campaign.Current.SaveHandler.IsSaving)
				{
					CoopServer.Logger.Info("[COOP] Fresh transfer save request skipped because a save is already in progress.");
					return;
				}

				Campaign.Current.SaveHandler.QuickSaveCurrentGame();
				InformationManager.DisplayMessage(new InformationMessage("[COOP] Fresh save queued for client transfer.", Color.FromUint(0xFFFF00u)));
				CoopServer.Logger.Info("[COOP] Fresh save queued before starting SaveTransferServer.");
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Warn(ex, "[COOP] Failed to queue fresh save for transfer; SaveTransferServer will serve the latest available save.");
			}
		}

		private static string ResolveActiveSaveSlotPath(string saveDirectory)
		{
			try
			{
				string activeSlotName = MBSaveLoad.ActiveSaveSlotName;
				if (string.IsNullOrWhiteSpace(activeSlotName))
				{
					return null;
				}

				string fileName = Path.HasExtension(activeSlotName)
					? activeSlotName
					: activeSlotName + ".sav";
				string candidate = Path.Combine(saveDirectory, fileName);
				if (File.Exists(candidate))
				{
					CoopServer.Logger.Info("[COOP] Resolved active save from MBSaveLoad.ActiveSaveSlotName: '{path}'", candidate);
					return candidate;
				}

				CoopServer.Logger.Warn("[COOP] Active save slot '{slot}' was set but file was not found at '{path}'. Falling back to newest .sav.", activeSlotName, candidate);
			}
			catch (Exception ex)
			{
				CoopServer.Logger.Warn(ex, "[COOP] ResolveActiveSaveSlotPath failed. Falling back to newest .sav.");
			}
			return null;
		}

		public static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		private static readonly Lazy<CoopServer> instance = new Lazy<CoopServer>(() => new CoopServer());

		private LiteNetManagerServer netManager;

		public CoopServerRail railServer;

		private SaveTransferServer saveTransferServer;

		private readonly List<ConnectionServer> pendingConnections = new List<ConnectionServer>();

		private readonly object gameplayReadyLock = new object();

		private int gameplayReadyClientCount;

		private readonly object timeBroadcastLock = new object();

		private CampaignTimeControlMode lastHostTimeBroadcast;

		private bool hasLastHostTimeBroadcast;
	}
}
