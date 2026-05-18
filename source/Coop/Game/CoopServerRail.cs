using System;
using System.Collections.Generic;
using Coop.Common;
using Coop.Game.Persistence;
using Coop.Multiplayer;
using Coop.Multiplayer.Network;
using Coop.Network;
using RailgunNet.Connection.Server;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Coop.Game
{
	public class CoopServerRail : IUpdateable
	{
		public CoopServerRail(Server server, IEnvironmentServer environment)
		{
			this.server = server;
			this.instance = new RailServer(Registry.Server(environment));
			this.entityManager = new EntityManager(this.instance);
			GameEnvironmentServer gameEnvironmentServer = environment as GameEnvironmentServer;
			bool flag = gameEnvironmentServer != null;
			if (flag)
			{
				gameEnvironmentServer.ConnectedPlayerCountProvider = new Func<int>(this.entityManager.GetConnectedPlayerCount);
				gameEnvironmentServer.EntityManager = this.entityManager;
			}
		}

		public void Update(TimeSpan frameTime)
		{
			this.entityManager.ProcessRailThreadActions();
			this.instance.Update();
		}

		~CoopServerRail()
		{
			this.server.Updateables.Remove(this);
		}

		public void ClientJoined(ConnectionServer connection)
		{
			RailNetPeerWrapper railNetPeerWrapper = connection.GameStatePersistence as RailNetPeerWrapper;
			this.railConnections.Add(connection, railNetPeerWrapper);
			this.instance.AddClient(railNetPeerWrapper, "");
			
			// Host'a bildirim gönder ve zaman kontrolü ayarla
			GameLoopRunner.RunOnMainThread(delegate
			{
				try
				{
					string ip = connection?.ToString() ?? "?";
					InformationManager.DisplayMessage(
						new InformationMessage(
							string.Format("[COOP] Client {0} connected and joined the game.", ip),
							Color.FromUint(0x00FF88u)));
					CoopServer.Logger.Info("[COOP] Client {0} joined the game - notification sent to host.", ip);
					
					// Zaman kontrolünü host'a ver
					if (Campaign.Current != null)
					{
						Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
						CoopServer.Logger.Info("[COOP] Time control mode set to Stop after client joined.");
					}
				}
				catch (Exception ex)
				{
					CoopServer.Logger.Error(ex, "[COOP] Failed to send client joined notification.");
				}
			}, false);
		}

		public void Disconnected(ConnectionServer connection)
		{
			bool flag = this.railConnections.ContainsKey(connection);
			if (flag)
			{
				this.instance.RemoveClient(this.railConnections[connection]);
			}
		}

		public readonly EntityManager entityManager;

		private readonly RailServer instance;

		private readonly Dictionary<ConnectionServer, RailNetPeerWrapper> railConnections = new Dictionary<ConnectionServer, RailNetPeerWrapper>();

		private readonly Server server;
	}
}
