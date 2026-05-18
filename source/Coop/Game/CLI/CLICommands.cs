using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Coop.Game.Behaviour;
using Coop.Game.SaveTransfer;
using Coop.Network;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Coop.Game.CLI
{
	// Token: 0x020000E2 RID: 226
	public static class CLICommands
	{
		// Token: 0x06000499 RID: 1177 RVA: 0x0000ED9C File Offset: 0x0000CF9C
		[CommandLineFunctionality.CommandLineArgumentFunction("info", "coop")]
		public static string DumpInfo(List<string> parameters)
		{
			string text4;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.info called.");
				string text = "";
				string text2 = text;
				CoopServer instance = CoopServer.Instance;
				text = text2 + ((instance != null) ? instance.ToString() : null) + Environment.NewLine;
				text = text + Environment.NewLine + "*** Client ***" + Environment.NewLine;
				string text3 = text;
				CoopClient instance2 = CoopClient.Instance;
				text = text3 + ((instance2 != null) ? instance2.ToString() : null) + Environment.NewLine;
				text = text + Environment.NewLine + "Campaign.Current=" + ((Campaign.Current != null) ? "loaded" : "null");
				CLICommands.Logger.Info("[COOP] coop.info:\n{info}", text);
				text4 = text;
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] coop.info failed.");
				text4 = "[COOP] ERROR in coop.info: " + ex.Message;
			}
			return text4;
		}

		// Token: 0x0600049A RID: 1178 RVA: 0x0000EE84 File Offset: 0x0000D084
		[CommandLineFunctionality.CommandLineArgumentFunction("start_local_server", "coop")]
		public static string StartServer(List<string> parameters)
		{
			string text2;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.start_local_server called.");
				CLICommands.Logger.Info("[COOP] Campaign.Current={camp}", (Campaign.Current != null) ? "loaded" : "null");
				bool flag = Campaign.Current == null;
				if (flag)
				{
					string text = "[COOP] ERROR: No campaign loaded.\nLoad a Campaign save or start Sandbox Campaign, wait for the map, then run this command.";
					CLICommands.Logger.Warn(text);
					text2 = text;
				}
				else
				{
					CLICommands.Logger.Info("[COOP] Calling CoopServer.Instance.StartServer()...");
					string serverResult = CoopServer.Instance.StartServer();
					CLICommands.Logger.Info("[COOP] StartServer result: {result}", serverResult ?? "null");

					// Oyunu pause et — client save yüklerken zaman akmasın
					try
					{
						if (Campaign.Current != null)
						{
							Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
							CLICommands.Logger.Info("[COOP] Time paused via Campaign.TimeControlMode.");
							InformationManager.DisplayMessage(new InformationMessage(
								"[COOP] Time paused — waiting for client to connect and load save."));
						}
						else
						{
							CLICommands.Logger.Warn("[COOP] Campaign.Current is null — cannot pause time.");
							InformationManager.DisplayMessage(new InformationMessage(
								"[COOP] WARNING: Cannot pause time — Campaign not available.",
								Color.FromUint(0xFF8800u)));
						}
					}
					catch (Exception ex)
					{
						CLICommands.Logger.Warn(ex, "[COOP] Failed to pause time — client may load save while time is running.");
						InformationManager.DisplayMessage(new InformationMessage(
							"[COOP] WARNING: Failed to pause time — see logs.",
							Color.FromUint(0xFF4444u)));
					}
					// Server'ın initialize olmasını bekle — state machine async çalışıyor
					Server server = CoopServer.Instance.Current;
					ServerConfiguration serverConfiguration = null;
					int retryCount = 0;
					const int maxRetries = 10;
					while (retryCount < maxRetries)
					{
						server = CoopServer.Instance.Current;
						serverConfiguration = ((server != null) ? server.ActiveConfig : null);
						if (serverConfiguration != null)
						{
							CLICommands.Logger.Info("[COOP] Server ActiveConfig ready after {retry} retries.", retryCount);
							break;
						}
						CLICommands.Logger.Debug("[COOP] Waiting for server ActiveConfig... retry {r}/{m}", retryCount, maxRetries);
						System.Threading.Thread.Sleep(100);
						retryCount++;
					}
					bool flag2 = serverConfiguration == null;
					if (flag2)
					{
						string text4 = "[COOP] ERROR: Server started but ActiveConfig is null — server initialization may have failed. Check logs.";
						CLICommands.Logger.Error(text4);
						text2 = text4;
					}
					else
					{
						string text5 = CoopServer.Instance.IsSaveTransferRunning
							? string.Format("  Save transfer (TCP {0}): active", 4202)
							: string.Format("  Save transfer (TCP {0}): NOT started", 4202);
						string text6 = string.Concat(new string[]
						{
							"[COOP] Server started!\n",
							string.Format("  Game sync (UDP): {0}\n", serverConfiguration.LanPort),
							string.Format("  Save transfer (TCP): {0}\n", 4202),
							text5, "\n\n",
							string.Format("  Client connect: coop.connect_to <IP> {0}\n", serverConfiguration.LanPort),
						});
						CLICommands.Logger.Info(text6);
						text2 = text6;
					}
				}
			}
			catch (Exception ex)
			{
				string text7 = "[COOP] EXCEPTION in start_local_server: " + ex.Message + "\n" + ex.StackTrace;
				CLICommands.Logger.Error(ex, "[COOP] start_local_server failed.");
				text2 = text7;
			}
			return text2;
		}

		// Token: 0x0600049B RID: 1179 RVA: 0x0000F070 File Offset: 0x0000D270
		[CommandLineFunctionality.CommandLineArgumentFunction("set_p2_party", "coop")]
		public static string SetP2Party(List<string> args)
		{
			string text;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.set_p2_party called with args: [{args}]", string.Join(", ", args));
				bool flag = args.Count == 0;
				if (flag)
				{
					text = "Usage: coop.set_p2_party <partyLeaderStringId>";
				}
				else
				{
					CoopClient instance = CoopClient.Instance;
					bool flag2 = ((instance != null) ? instance.GameState : null) == null;
					if (flag2)
					{
						string text2 = "[COOP] ERROR: CoopClient.Instance.GameState is null.";
						CLICommands.Logger.Error(text2);
						text = text2;
					}
					else
					{
						MobileParty mobileParty = MobileParty.All.FirstOrDefault(delegate(MobileParty p)
						{
							Hero leaderHero2 = p.LeaderHero;
							return ((leaderHero2 != null) ? leaderHero2.StringId : null) == args[0];
						});
						bool flag3 = mobileParty == null;
						if (flag3)
						{
							string text3 = "[COOP] Party with leader StringId '" + args[0] + "' not found.";
							CLICommands.Logger.Warn(text3);
							text = text3;
						}
						else
						{
							CoopClient.Instance.GameState.SetSecondPlayerParty(mobileParty);
							Hero leaderHero = mobileParty.LeaderHero;
							if (leaderHero != null)
							{
								CoopClient.Instance.GameState.SetSecondPlayerHero(leaderHero);
								if (CoopClient.Instance.IsClientRole)
								{
									LocalPlayerContext.ApplyClientHeroAndParty(leaderHero, mobileParty, true);
								}
							}
							string text4 = string.Format("[COOP] P2 party set to: {0} ", mobileParty.Name);
							string text5 = "(leader: ";
							string text6 = text4 + text5 + ((leaderHero != null) ? leaderHero.StringId : null) + ")";
							CLICommands.Logger.Info(text6);
							text = text6;
						}
					}
				}
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] set_p2_party failed.");
				text = "[COOP] ERROR in set_p2_party: " + ex.Message;
			}
			return text;
		}

		// Token: 0x0600049C RID: 1180 RVA: 0x0000F1F0 File Offset: 0x0000D3F0
		[CommandLineFunctionality.CommandLineArgumentFunction("connect_to", "coop")]
		public static string ConnectTo(List<string> parameters)
		{
			string text;
			try
			{
				CLICommands.Logger.Debug("[COOP] coop.connect_to called with args: [{args}]", string.Join(", ", parameters));
				IPAddress ipaddress = null;
				int num = 0;
				bool flag = parameters.Count != 2 || !IPAddress.TryParse(parameters[0], out ipaddress) || !int.TryParse(parameters[1], out num);
				if (flag)
				{
					text = "Usage: \"coop.connect_to [IP] [Port]\"." + Environment.NewLine + "\tExample: \"coop.connect_to 192.168.1.10 4201\".";
				}
				else
				{
					CLICommands.Logger.Debug<IPAddress, int>("[COOP] Connecting UDP game session to {ip}:{port}.", ipaddress, num);
					CoopClient.Instance.Connect(ipaddress, num);
					text = string.Format("[COOP] Connecting to {0}:{1}...", ipaddress, num);
				}
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] connect_to failed.");
				text = "[COOP] ERROR in connect_to: " + ex.Message;
			}
			return text;
		}

		// Token: 0x0600049D RID: 1181 RVA: 0x0000F384 File Offset: 0x0000D584
		[CommandLineFunctionality.CommandLineArgumentFunction("load_save", "coop")]
		public static string LoadSave(List<string> parameters)
		{
			string text;
			try
			{
				string receivedSavePath = SaveTransferClient.GetReceivedSavePath();
				bool flag = !File.Exists(receivedSavePath);
				if (flag)
				{
					text = "[COOP] Save not found at:\n  " + receivedSavePath + "\nCopy the host's .sav there and run this command again.";
				}
				else
				{
					CoopClient.Instance.ResetLoadState();
					CoopClient.Instance.Events.OnSaveReceived.Invoke(receivedSavePath);
					text = "[COOP] Load kuyruğa alındı: " + receivedSavePath;
				}
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] load_save failed.");
				text = "[COOP] ERROR: " + ex.Message;
			}
			return text;
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("focus_cc", "coop")]
		public static string FocusCharacterCreation(List<string> parameters)
		{
			string text;
			try
			{
				text = CoopCharacterCreationBehavior.FocusActiveCharacterCreationScreenForDebug();
				CLICommands.Logger.Info("[COOP] coop.focus_cc result: {result}", text);
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] focus_cc failed.");
				text = "[COOP] ERROR in focus_cc: " + ex.Message;
			}
			return text;
		}

		// Token: 0x0600049E RID: 1182 RVA: 0x0000F418 File Offset: 0x0000D618
		[CommandLineFunctionality.CommandLineArgumentFunction("pending", "coop")]
		public static string ListPending(List<string> parameters)
		{
			try
			{
				return CoopServer.Instance.ListPendingConnections();
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] coop.pending failed.");
				return "[COOP] HATA: " + ex.Message;
			}
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("list", "coop")]
		public static string ListPlayers(List<string> parameters)
		{
			// list, pending için alias
			return ListPending(parameters);
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("accept", "coop")]
		public static string AcceptClient(List<string> parameters)
		{
			try
			{
				int index = 0;
				if (parameters.Count > 0 && !int.TryParse(parameters[0], out index))
					return "Kullanım: coop.accept [index] (index yoksa 0 kullanılır)";
				return CoopServer.Instance.AcceptPendingConnection(index);
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] coop.accept failed.");
				return "[COOP] HATA: " + ex.Message;
			}
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("decline", "coop")]
		public static string DeclineClient(List<string> parameters)
		{
			try
			{
				int index = 0;
				if (parameters.Count > 0 && !int.TryParse(parameters[0], out index))
					return "Kullanım: coop.decline [index] (index yoksa 0 kullanılır)";
				return CoopServer.Instance.DeclinePendingConnection(index);
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] coop.decline failed.");
				return "[COOP] HATA: " + ex.Message;
			}
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("reject", "coop")]
		public static string RejectClient(List<string> parameters)
		{
			// reject, decline için alias
			return DeclineClient(parameters);
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("stop_server", "coop")]
		public static string StopServer(List<string> parameters)
		{
			string text;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.stop_server called.");
				CoopServer.Instance.ShutDownServer();
				text = "[COOP] Server stopped.";
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] stop_server failed.");
				text = "[COOP] ERROR in stop_server: " + ex.Message;
			}
			return text;
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("disconnect", "coop")]
		public static string Disconnect(List<string> parameters)
		{
			string text;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.disconnect called.");
				CoopClient.Instance.Disconnect();
				text = "[COOP] Disconnected from server.";
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] disconnect failed.");
				text = "[COOP] ERROR in disconnect: " + ex.Message;
			}
			return text;
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("kick", "coop")]
		public static string KickPlayer(List<string> parameters)
		{
			string text;
			try
			{
				if (parameters.Count == 0)
				{
					text = "Usage: coop.kick [player_name]";
				}
				else
				{
					CLICommands.Logger.Info("[COOP] coop.kick called for player: {player}", parameters[0]);
					// CoopServer.Instance.KickPlayer(parameters[0]) - implementasyon gerekli
					text = "[COOP] Kick functionality not yet implemented.";
				}
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] kick failed.");
				text = "[COOP] ERROR in kick: " + ex.Message;
			}
			return text;
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("status", "coop")]
		public static string Status(List<string> parameters)
		{
			string text;
			try
			{
				CLICommands.Logger.Info("[COOP] coop.status called.");
				var serverStatus = CoopServer.Instance.Current != null ? "Running" : "Stopped";
				var clientStatus = CoopClient.Instance != null ? "Connected" : "Disconnected";
				text = $"[COOP] Server: {serverStatus}\n[COOP] Client: {clientStatus}";
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] status failed.");
				text = "[COOP] ERROR in status: " + ex.Message;
			}
			return text;
		}

		[CommandLineFunctionality.CommandLineArgumentFunction("say", "coop")]
		public static string Say(List<string> parameters)
		{
			string text;
			try
			{
				if (parameters.Count == 0)
				{
					text = "Usage: coop.say [message]";
				}
				else
				{
					string message = string.Join(" ", parameters);
					CLICommands.Logger.Info("[COOP] coop.say: {message}", message);
					
					// Chat mesajını gönder
					Chat.ChatManager.Instance.SendMessage("You", message);
					
					// Network üzerinden gönder (client ise)
					if (CoopClient.Instance != null)
					{
						// CoopClient.Instance.SendChatMessage(message);
					}
					
					text = "[COOP] Message sent.";
				}
			}
			catch (Exception ex)
			{
				CLICommands.Logger.Error(ex, "[COOP] say failed.");
				text = "[COOP] ERROR in say: " + ex.Message;
			}
			return text;
		}

		// Token: 0x0400024F RID: 591
		private const string sGroupName = "coop";

		// Token: 0x04000250 RID: 592
		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
