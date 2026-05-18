using System;
using System.Net;
using System.Net.Sockets;
using Coop.Network;
using LiteNetLib;
using NLog;

namespace Coop.Multiplayer.Network
{
	public class LiteNetListenerServer : INetEventListener
	{
		public LiteNetListenerServer(Server server, ISaveData worldData)
		{
			this.server = server;
			this.worldData = worldData;
		}

		public void OnConnectionRequest(ConnectionRequest request)
		{
			bool flag = !this.server.CanPlayerJoin();
			if (flag)
			{
				LiteNetListenerServer.Logger.Info("Connection request from {request} rejected: server is full.", request.ToFriendlyString());
				request.Reject(new byte[] { Convert.ToByte(EDisconnectReason.ServerIsFull) });
			}
			else
			{
				LiteNetListenerServer.Logger.Info("Connection request from {request}.", request.ToFriendlyString());
				request.Accept();
			}
		}

		public void OnPeerConnected(NetPeer peer)
		{
			LiteNetConnection liteNetConnection = new LiteNetConnection(peer);
			RailNetPeerWrapper railNetPeerWrapper = new RailNetPeerWrapper(liteNetConnection);
			ConnectionServer connectionServer = new ConnectionServer(liteNetConnection, railNetPeerWrapper, this.worldData);
			connectionServer.PrepareForClientConnection();
			peer.Tag = connectionServer;
			this.server.Connected(connectionServer);
		}

		public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
		{
			this.server.Disconnected((ConnectionServer)peer.GetConnection(), EDisconnectReason.ClientLeft);
		}

		public void OnNetworkLatencyUpdate(NetPeer peer, int latency)
		{
			peer.GetConnection().Latency = latency;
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
			LiteNetListenerServer.Logger.Error<IPEndPoint, SocketError>("OnNetworkError({endPoint}, {socketError}).", endPoint, socketError);
		}

		public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType)
		{
			LiteNetListenerServer.Logger.Info<IPEndPoint, NetPacketReader, UnconnectedMessageType>("OnNetworkReceiveUnconnected({remoteEndPoint}, {reader}, {messageType}).", remoteEndPoint, reader, messageType);
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly Server server;

		private readonly ISaveData worldData;
	}
}
