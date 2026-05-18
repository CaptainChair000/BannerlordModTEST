using System;
using System.Net;
using System.Net.Sockets;
using Coop.Common;
using Coop.Network;
using LiteNetLib;
using NLog;

namespace Coop.Multiplayer.Network
{
	public class LiteNetListenerClient : INetEventListener
	{
		public LiteNetListenerClient(GameSession session)
		{
			this.session = session;
		}

		public void OnPeerConnected(NetPeer peer)
		{
			Logger.Info("[COOP-NET] OnPeerConnected: endpoint={ep} id={id} state={s}",
				peer.EndPoint, peer.Id, peer.ConnectionState);

			LiteNetConnection liteNetConnection = new LiteNetConnection(peer);
			RailNetPeerWrapper railNetPeerWrapper = new RailNetPeerWrapper(liteNetConnection);
			ConnectionClient connectionClient = new ConnectionClient(liteNetConnection, railNetPeerWrapper, this.session.World);
			this.session.ConnectionCreated(connectionClient);
			peer.Tag = connectionClient;

			Logger.Info("[COOP-NET] OnPeerConnected: ConnectionClient oluşturuldu, state machine başlatıldı.");
			// Başarılı bağlantı — hata sayacını sıfırla
			LogThrottle.Reset("NetworkError");
		}

		public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
		{
			EDisconnectReason edisconnectReason = EDisconnectReason.Unknown;
			bool hasReason = disconnectInfo.AdditionalData.AvailableBytes == 1;
			if (hasReason)
			{
				edisconnectReason = (EDisconnectReason)disconnectInfo.AdditionalData.GetByte();
			}

			Logger.Info("[COOP-NET] OnPeerDisconnected: endpoint={ep} reason={r} coopReason={cr} socketError={se}",
				peer.EndPoint,
				disconnectInfo.Reason,
				edisconnectReason,
				disconnectInfo.SocketErrorCode);

			bool flag2 = this.session.Connection != null;
			if (flag2)
			{
				this.session.Disconnect(edisconnectReason);
			}
			else
			{
				Logger.Warn("[COOP-NET] OnPeerDisconnected: session.Connection zaten null — Disconnect atlandı.");
			}
		}

		public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, DeliveryMethod deliveryMethod)
		{
			bool isNull = reader.IsNull;
			if (isNull)
			{
				throw new InvalidNetworkPackageException(string.Format("Received empty package from ${0}.", peer));
			}
			peer.GetConnection().Receive(reader.GetRemainingBytesSegment());
		}

		public void OnNetworkError(IPEndPoint endPoint, SocketError socketError)
		{
			string throttleKey = "NetworkError:" + socketError;
			int count = LogThrottle.GetCount(throttleKey);

			if (LogThrottle.Allow(throttleKey))
			{
				// max+1'de özet mesaj ver
				if (count > 3)
					Logger.Error("[COOP-NET] OnNetworkError (tekrar #{n}): endpoint={ep} socketError={se} — spam bastırıldı.", count, endPoint, socketError);
				else
					Logger.Error("[COOP-NET] OnNetworkError: endpoint={ep} socketError={se}", endPoint, socketError);
			}

			bool flag = this.session.Connection != null;
			if (flag)
			{
				this.session.Disconnect(EDisconnectReason.Unknown);
			}
		}

		public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType)
		{
			Logger.Debug("[COOP-NET] OnNetworkReceiveUnconnected: endpoint={ep} type={t}", remoteEndPoint, messageType);
			bool flag = this.session.Connection != null;
			if (flag)
			{
				this.session.Disconnect(EDisconnectReason.Unknown);
			}
		}

		public void OnConnectionRequest(ConnectionRequest request)
		{
		}

		public void OnNetworkLatencyUpdate(NetPeer peer, int latency)
		{
			// Her 30 saniyede bir latency logla (spam değil)
			if (LogThrottle.Allow("LatencyUpdate:" + peer.Id, max: 1, windowSec: 30.0))
			{
				Logger.Debug("[COOP-NET] Latency: peer={id} {ms}ms", peer.Id, latency);
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly GameSession session;
	}
}
