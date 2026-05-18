using System;
using System.Net;
using Coop.Common;
using Coop.Network;
using LiteNetLib;

namespace Coop.Multiplayer.Network
{
	public class LiteNetManagerServer : IUpdateable
	{
		public LiteNetManagerServer(Server server, ISaveData worldData)
		{
			bool flag = ((server != null) ? server.ActiveConfig : null) == null || worldData == null;
			if (flag)
			{
				throw new ArgumentNullException();
			}
			this.config = server.ActiveConfig;
			bool flag2 = this.config.WanAddress == null && this.config.LanAddress == null;
			if (flag2)
			{
				throw new InvalidServerConfiguration(string.Format("Invalid server configuration {0}. Unable to attach NetAdapter.", this.server));
			}
			this.server = server;
			bool flag3 = this.config.WanAddress != null;
			if (flag3)
			{
				this.wanManager = new NetManager(new LiteNetListenerServer(this.server, worldData), null);
			}
			bool flag4 = this.config.LanAddress != null;
			if (flag4)
			{
				this.lanManager = new NetManager(new LiteNetListenerServer(this.server, worldData), null);
			}
			this.sinceLastDiscovery = TimeSpan.Zero;
			this.sinceLastKeepAlive = TimeSpan.Zero;
		}

		public void Update(TimeSpan frameTime)
		{
			this.sinceLastDiscovery += frameTime;
			this.sinceLastKeepAlive += frameTime;
			NetManager lanManager = this.lanManager;
			if (lanManager != null)
			{
				lanManager.PollEvents();
			}
			NetManager wanManager = this.wanManager;
			if (wanManager != null)
			{
				wanManager.PollEvents();
			}
			bool flag = this.lanManager != null && this.sinceLastDiscovery > this.config.LanDiscoveryInterval;
			if (flag)
			{
				this.sinceLastDiscovery = TimeSpan.Zero;
			}
			bool flag2 = this.sinceLastKeepAlive > this.config.KeepAliveInterval;
			if (flag2)
			{
				Server server = this.server;
				Protocol.EPacket epacket = Protocol.EPacket.KeepAlive;
				int num = this.keepAliveId + 1;
				this.keepAliveId = num;
				server.SendToAll(new Packet(epacket, new Protocol.KeepAlive(num).Serialize()));
				this.sinceLastKeepAlive = TimeSpan.Zero;
			}
		}

		public void StartListening()
		{
			NetManager wanManager = this.wanManager;
			if (wanManager != null)
			{
				wanManager.Start(this.config.WanAddress, IPAddress.IPv6Any, this.config.WanPort);
			}
			NetManager lanManager = this.lanManager;
			if (lanManager != null)
			{
				lanManager.Start(this.config.LanAddress, IPAddress.IPv6Any, this.config.LanPort);
			}
			this.server.Updateables.Add(this);
		}

		public void Stop()
		{
			NetManager wanManager = this.wanManager;
			if (wanManager != null)
			{
				wanManager.Stop();
			}
			NetManager lanManager = this.lanManager;
			if (lanManager != null)
			{
				lanManager.Stop();
			}
			this.server.Updateables.Remove(this);
		}

		private readonly ServerConfiguration config;

		private readonly NetManager lanManager;

		private readonly Server server;

		private readonly NetManager wanManager;

		private int keepAliveId;

		private TimeSpan sinceLastDiscovery;

		private TimeSpan sinceLastKeepAlive;
	}
}
