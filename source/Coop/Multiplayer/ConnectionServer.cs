using System;
using System.Diagnostics;
using Coop.Network;
using NLog;
using Stateless;

namespace Coop.Multiplayer
{
	public class ConnectionServer : ConnectionBase
	{
		public ConnectionServer(INetworkConnection network, IGameStatePersistence persistence, ISaveData worldData)
			: base(network, persistence)
		{
			this.worldData = worldData;
			this.stateMachine = new StateMachine<EConnectionState, ConnectionServer.ETrigger>(EConnectionState.Disconnected);
			this.stateMachine.Configure(EConnectionState.Disconnected).Permit(ConnectionServer.ETrigger.WaitForClient, EConnectionState.ServerAwaitingClient);
			StateMachine<EConnectionState, ConnectionServer.ETrigger>.TriggerWithParameters<EDisconnectReason> triggerWithParameters = this.stateMachine.SetTriggerParameters<EDisconnectReason>(ConnectionServer.ETrigger.Disconnect);
			this.stateMachine.Configure(EConnectionState.Disconnecting).OnEntryFrom<EDisconnectReason>(triggerWithParameters, new Action<EDisconnectReason>(this.closeConnection), null).Permit(ConnectionServer.ETrigger.Disconnected, EConnectionState.Disconnected);
			this.stateMachine.Configure(EConnectionState.ServerAwaitingClient).Permit(ConnectionServer.ETrigger.Disconnect, EConnectionState.Disconnecting).Permit(ConnectionServer.ETrigger.ClientInfoVerified, EConnectionState.ServerJoining);
			this.stateMachine.Configure(EConnectionState.ServerJoining).OnEntry(new Action(this.SendJoinRequestAccepted), null).Permit(ConnectionServer.ETrigger.Disconnect, EConnectionState.Disconnecting)
				.Permit(ConnectionServer.ETrigger.ClientRequestedWorldData, EConnectionState.ServerSendingWorldData)
				.Permit(ConnectionServer.ETrigger.ClientJoined, EConnectionState.ServerConnected);
			this.stateMachine.Configure(EConnectionState.ServerSendingWorldData).OnEntry(new Action(this.SendInitialWorldData), null).Permit(ConnectionServer.ETrigger.Disconnect, EConnectionState.Disconnecting)
				.Permit(ConnectionServer.ETrigger.ClientJoined, EConnectionState.ServerConnected);
			this.stateMachine.Configure(EConnectionState.ServerConnected).OnEntry(new Action(this.onConnected), null).Permit(ConnectionServer.ETrigger.Disconnect, EConnectionState.Disconnecting);
			this.Dispatcher.RegisterPacketHandlers(this);
		}

		public override EConnectionState State
		{
			get
			{
				return this.stateMachine.State;
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action<ConnectionServer> OnClientJoined;

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action<ConnectionServer> OnDisconnected;

		~ConnectionServer()
		{
			this.Dispatcher.UnregisterPacketHandlers(this);
		}

		public void PrepareForClientConnection()
		{
			this.stateMachine.Fire(ConnectionServer.ETrigger.WaitForClient);
		}

		public void AcceptClient()
		{
			if (this.stateMachine.IsInState(EConnectionState.ServerAwaitingClient))
			{
				this.stateMachine.Fire(ConnectionServer.ETrigger.ClientInfoVerified);
			}
		}

		public override void Disconnect(EDisconnectReason eReason)
		{
			bool flag = !this.stateMachine.IsInState(EConnectionState.Disconnected);
			if (flag)
			{
				this.stateMachine.Fire<EDisconnectReason>(new StateMachine<EConnectionState, ConnectionServer.ETrigger>.TriggerWithParameters<EDisconnectReason>(ConnectionServer.ETrigger.Disconnect), eReason);
			}
		}

		private void closeConnection(EDisconnectReason reason)
		{
			Action<ConnectionServer> onDisconnected = this.OnDisconnected;
			if (onDisconnected != null)
			{
				onDisconnected(this);
			}
			base.Network.Close(reason);
			this.stateMachine.Fire(ConnectionServer.ETrigger.Disconnected);
		}

		private void onConnected()
		{
			Action<ConnectionServer> onClientJoined = this.OnClientJoined;
			if (onClientJoined != null)
			{
				onClientJoined(this);
			}
		}

		[PacketHandler(EConnectionState.ServerAwaitingClient, Protocol.EPacket.Client_Hello)]
		private void ReceiveClientHello(Packet packet)
		{
			Protocol.Client_Hello client_Hello = Protocol.Client_Hello.Deserialize(new ByteReader(packet.Payload));
			bool flag = client_Hello.version == 0;
			if (flag)
			{
				this.SendRequestClientInfo();
			}
			else
			{
				ConnectionServer.Logger.Error<Protocol.EPacket, Protocol.Client_Hello, int>("Join request denied - version mismatch. {packetType}: {payload}. server version: {protocolVersion}.", packet.Type, client_Hello, 0);
				this.Disconnect(EDisconnectReason.WrongProtocolVersion);
			}
		}

		private void SendRequestClientInfo()
		{
			ConnectionServer.Logger.Info("[COOP] Server sending Server_RequestClientInfo.");
			base.Send(new Packet(Protocol.EPacket.Server_RequestClientInfo, new Protocol.Server_RequestClientInfo().Serialize()));
		}

		[PacketHandler(EConnectionState.ServerAwaitingClient, Protocol.EPacket.Client_Info)]
		private void ReceiveClientInfo(Packet packet)
		{
			Protocol.Client_Info client_Info = Protocol.Client_Info.Deserialize(new ByteReader(packet.Payload));
			ConnectionServer.Logger.Info("Received client join request from {playerName}. Waiting for host approval.", client_Info.player.Name);
			// Host coop.accept yapana kadar bekliyoruz — AcceptClient() çağrısı ilerletir.
		}

		private void SendJoinRequestAccepted()
		{
			ConnectionServer.Logger.Info("[COOP] Server sending Server_JoinRequestAccepted.");
			base.Send(new Packet(Protocol.EPacket.Server_JoinRequestAccepted, new Protocol.Server_JoinRequestAccepted().Serialize()));
		}

		[PacketHandler(EConnectionState.ServerJoining, Protocol.EPacket.Client_RequestWorldData)]
		private void ReceiveClientRequestWorldData(Packet packet)
		{
			Protocol.Client_RequestWorldData client_RequestWorldData = Protocol.Client_RequestWorldData.Deserialize(new ByteReader(packet.Payload));
			ConnectionServer.Logger.Info("Client requested world data.");
			this.stateMachine.Fire(ConnectionServer.ETrigger.ClientRequestedWorldData);
		}

		private void SendInitialWorldData()
		{
			base.Send(new Packet(Protocol.EPacket.Server_WorldData, this.worldData.SerializeInitialWorldState()));
		}

		[PacketHandler(EConnectionState.ServerJoining, Protocol.EPacket.Client_Joined)]
		[PacketHandler(EConnectionState.ServerSendingWorldData, Protocol.EPacket.Client_Joined)]
		private void receiveClientJoined(Packet packet)
		{
			Protocol.Client_Joined client_Joined = Protocol.Client_Joined.Deserialize(new ByteReader(packet.Payload));
			this.stateMachine.Fire(ConnectionServer.ETrigger.ClientJoined);
		}

		[PacketHandler(EConnectionState.ServerConnected, Protocol.EPacket.Sync)]
		private void receiveSyncPacket(Packet packet)
		{
			try
			{
				this.worldData.Receive(packet.Payload);
			}
			catch (Exception ex)
			{
				ConnectionServer.Logger.Error(ex, "Sync data received from {client} could not be parsed. Ignored.", new object[] { this });
			}
		}

		[PacketHandler(EConnectionState.ServerSendingWorldData, Protocol.EPacket.KeepAlive)]
		[PacketHandler(EConnectionState.ServerConnected, Protocol.EPacket.KeepAlive)]
		private void receiveClientKeepAlive(Packet packet)
		{
			Protocol.KeepAlive keepAlive = Protocol.KeepAlive.Deserialize(new ByteReader(packet.Payload));
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly StateMachine<EConnectionState, ConnectionServer.ETrigger> stateMachine;

		private readonly ISaveData worldData;

		private enum ETrigger
		{
			WaitForClient,
			ClientInfoVerified,
			ClientRequestedWorldData,
			ClientJoined,
			Disconnect,
			Disconnected
		}
	}
}
