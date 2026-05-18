using System;
using System.Net;
using Coop.Common;
using Coop.Network;
using LiteNetLib;
using NLog;

namespace Coop.Multiplayer.Network
{
	public class LiteNetManagerClient : IUpdateable
	{
		public LiteNetManagerClient(GameSession session)
		{
			if (session == null)
			{
				throw new ArgumentNullException("session");
			}
			this.session = session;
		}

		public bool Connected
		{
			get
			{
				return this.peer != null && this.peer.ConnectionState.HasFlag(ConnectionState.Connected);
			}
		}

		public void Update(TimeSpan frameTime)
		{
			bool connected = this.Connected;
			if (connected)
			{
				this.netManager.PollEvents();
			}
		}

		public void Connect(IPAddress address, int iPort)
		{
			IPEndPoint ipendPoint = new IPEndPoint(address, iPort);
			Logger.Info("[COOP-NET] LiteNetManagerClient.Connect() → {ep}", ipendPoint);

			bool connected = this.Connected;
			if (connected)
			{
				bool flag = this.peer.EndPoint.Equals(ipendPoint);
				if (flag)
				{
					Logger.Info("[COOP-NET] Zaten bu endpoint'e bağlı, istek yoksayıldı: {ep}", ipendPoint);
					return;
				}
				Logger.Info("[COOP-NET] Sunucu değiştiriliyor. Eski: {old} → Yeni: {ep}", this.peer.EndPoint, ipendPoint);
				this.Disconnect(EDisconnectReason.ClientJoinedAnotherServer);
			}

			Logger.Info("[COOP-NET] NetManager başlatılıyor (ReconnectDelay=500ms, MaxConnectAttempts=30)...");
			this.netManager = new NetManager(new LiteNetListenerClient(this.session), null)
			{
				ReconnectDelay = 500,
				MaxConnectAttempts = 30,
				DisconnectTimeout = 5000
			};
			bool started = this.netManager.Start();
			if (!started)
			{
				Logger.Error("[COOP-NET] NetManager.Start() BAŞARISIZ — bağlantı kurulamadı: {ep}", ipendPoint);
				throw new NetworkConnectionFailedException(string.Format("Could not connect to {0}:{1}.", address, iPort));
			}
			Logger.Info("[COOP-NET] NetManager.Start() başarılı. NetManager.Connect() çağrılıyor → {ep}", ipendPoint);
			this.peer = this.netManager.Connect(address.ToString(), iPort, "");
			Logger.Info("[COOP-NET] NetPeer oluşturuldu: id={id} state={s}", this.peer?.Id, this.peer?.ConnectionState);
		}

		public void Disconnect(EDisconnectReason eReason)
		{
			bool connected = this.Connected;
			if (connected)
			{
				Logger.Info("[COOP-NET] LiteNetManagerClient.Disconnect() reason={r} endpoint={ep}", eReason, this.peer?.EndPoint);
				this.netManager.DisconnectPeer(this.peer, new byte[] { Convert.ToByte(eReason) });
				this.netManager.Stop();
				this.session.Disconnect(eReason);
				this.netManager = null;
			}
			else
			{
				Logger.Debug("[COOP-NET] LiteNetManagerClient.Disconnect() çağrıldı ama bağlı değil, atlandı.");
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly GameSession session;

		private NetManager netManager;

		private NetPeer peer;
	}
}
