using System;
using System.Diagnostics;
using Coop.Network;
using NLog;
using Stateless;

namespace Coop.Multiplayer
{
	public class ConnectionClient : ConnectionBase
	{
		public ConnectionClient(INetworkConnection network, IGameStatePersistence persistence, ISaveData worldData)
			: base(network, persistence)
		{
			this.worldData = worldData;
			this.stateMachine = new StateMachine<EConnectionState, ConnectionClient.ETrigger>(EConnectionState.Disconnected);
			this.stateMachine.Configure(EConnectionState.Disconnected).Permit(ConnectionClient.ETrigger.TryJoinServer, EConnectionState.ClientJoinRequesting);
			StateMachine<EConnectionState, ConnectionClient.ETrigger>.TriggerWithParameters<EDisconnectReason> triggerWithParameters = this.stateMachine.SetTriggerParameters<EDisconnectReason>(ConnectionClient.ETrigger.Disconnect);
			this.stateMachine.Configure(EConnectionState.Disconnecting).OnEntryFrom<EDisconnectReason>(triggerWithParameters, new Action<EDisconnectReason>(this.closeConnection), null).Permit(ConnectionClient.ETrigger.Disconnected, EConnectionState.Disconnected);
			this.stateMachine.Configure(EConnectionState.ClientJoinRequesting).OnEntry(new Action(this.sendClientHello), null).Permit(ConnectionClient.ETrigger.Disconnect, EConnectionState.Disconnecting)
				.Permit(ConnectionClient.ETrigger.ServerAcceptedJoinRequest, EConnectionState.ClientConnected);
			this.stateMachine.Configure(EConnectionState.ClientAwaitingWorldData).OnEntry(new Action(this.sendClientRequestInitialWorldData), null).Permit(ConnectionClient.ETrigger.Disconnect, EConnectionState.Disconnecting)
				.Permit(ConnectionClient.ETrigger.InitialWorldDataReceived, EConnectionState.ClientConnected);
			this.stateMachine.Configure(EConnectionState.ClientConnected).OnEntry(new Action(this.onConnected), null).Permit(ConnectionClient.ETrigger.Disconnect, EConnectionState.Disconnecting);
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
		public event Action<ConnectionClient> OnClientJoined;

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnDisconnect;

		~ConnectionClient()
		{
			this.Dispatcher.UnregisterPacketHandlers(this);
		}

		public void Connect()
		{
			this.stateMachine.Fire(ConnectionClient.ETrigger.TryJoinServer);
		}

		public override void Disconnect(EDisconnectReason eReason)
		{
			bool flag = !this.stateMachine.IsInState(EConnectionState.Disconnected);
			if (flag)
			{
				this.stateMachine.Fire<EDisconnectReason>(new StateMachine<EConnectionState, ConnectionClient.ETrigger>.TriggerWithParameters<EDisconnectReason>(ConnectionClient.ETrigger.Disconnect), eReason);
			}
		}

		private void closeConnection(EDisconnectReason eReason)
		{
			Action onDisconnect = this.OnDisconnect;
			if (onDisconnect != null)
			{
				onDisconnect();
			}
			base.Network.Close(eReason);
			this.stateMachine.Fire(ConnectionClient.ETrigger.Disconnected);
		}

		private void sendClientHello()
		{
			ConnectionClient.Logger.Info("[COOP] Client sending Client_Hello.");
			base.Send(new Packet(Protocol.EPacket.Client_Hello, new Protocol.Client_Hello(0).Serialize()));
		}

		[PacketHandler(EConnectionState.ClientJoinRequesting, Protocol.EPacket.Server_RequestClientInfo)]
		private void receiveClientInfoRequest(Packet packet)
		{
			ConnectionClient.Logger.Info("[COOP] Client received Server_RequestClientInfo — sending Client_Info.");
			Protocol.Server_RequestClientInfo server_RequestClientInfo = Protocol.Server_RequestClientInfo.Deserialize(new ByteReader(packet.Payload));
			this.sendClientInfo();
		}

		private void sendClientInfo()
		{
			base.Send(new Packet(Protocol.EPacket.Client_Info, new Protocol.Client_Info(new Player("Unknown")).Serialize()));
		}

		[PacketHandler(EConnectionState.ClientJoinRequesting, Protocol.EPacket.Server_JoinRequestAccepted)]
		private void receiveJoinRequestAccepted(Packet packet)
		{
			ConnectionClient.Logger.Info("[COOP] Client received Server_JoinRequestAccepted — firing ServerAcceptedJoinRequest.");
			Protocol.Server_JoinRequestAccepted server_JoinRequestAccepted = Protocol.Server_JoinRequestAccepted.Deserialize(new ByteReader(packet.Payload));
			this.stateMachine.Fire(ConnectionClient.ETrigger.ServerAcceptedJoinRequest);
		}

		private void sendClientRequestInitialWorldData()
		{
			base.Send(new Packet(Protocol.EPacket.Client_RequestWorldData, new Protocol.Client_RequestWorldData().Serialize()));
		}

		[PacketHandler(EConnectionState.ClientAwaitingWorldData, Protocol.EPacket.Server_WorldData)]
		private void receiveInitialWorldData(Packet packet)
		{
			bool flag = false;
			try
			{
				flag = this.worldData.Receive(packet.Payload);
			}
			catch (Exception ex)
			{
				ConnectionClient.Logger.Error(ex, "World data received from server could not be parsed . Disconnect {client}.", new object[] { this });
			}
			bool flag2 = flag;
			if (flag2)
			{
				this.stateMachine.Fire(ConnectionClient.ETrigger.InitialWorldDataReceived);
			}
			else
			{
				ConnectionClient.Logger.Error<ConnectionClient>("World data received from server could not be parsed. Disconnect {client}.", this);
				this.Disconnect(EDisconnectReason.WorldDataTransferIssue);
			}
		}

		private void onConnected()
		{
			ConnectionClient.Logger.Info("[COOP] Client onConnected — sending Client_Joined, firing OnClientJoined.");
			base.Send(new Packet(Protocol.EPacket.Client_Joined, new Protocol.Client_Joined().Serialize()));
			Action<ConnectionClient> onClientJoined = this.OnClientJoined;
			if (onClientJoined != null)
			{
				onClientJoined(this);
			}
			else
			{
				ConnectionClient.Logger.Warn("[COOP] OnClientJoined has no listeners!");
			}
		}

		[PacketHandler(EConnectionState.ClientConnected, Protocol.EPacket.Sync)]
		private void receiveSyncPacket(Packet packet)
		{
			try
			{
				this.worldData.Receive(packet.Payload);
			}
			catch (Exception ex)
			{
				ConnectionClient.Logger.Error(ex, "Sync data received from server could not be parsed. Ignored.");
			}
		}

		[PacketHandler(EConnectionState.ClientAwaitingWorldData, Protocol.EPacket.KeepAlive)]
		[PacketHandler(EConnectionState.ClientConnected, Protocol.EPacket.KeepAlive)]
		private void receiveServerKeepAlive(Packet packet)
		{
			Protocol.KeepAlive keepAlive = Protocol.KeepAlive.Deserialize(new ByteReader(packet.Payload));
			base.Send(new Packet(Protocol.EPacket.KeepAlive, new Protocol.KeepAlive(keepAlive.keepAliveId).Serialize()));
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly StateMachine<EConnectionState, ConnectionClient.ETrigger> stateMachine;

		private readonly ISaveData worldData;

		private enum ETrigger
		{
			TryJoinServer,
			ServerAcceptedJoinRequest,
			InitialWorldDataReceived,
			Disconnect,
			Disconnected
		}
	}
}
