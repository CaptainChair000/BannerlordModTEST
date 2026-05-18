using System;

namespace Coop.Network
{
	public enum EConnectionState
	{
		ClientJoinRequesting,
		ClientAwaitingWorldData,
		ClientConnected,
		ServerAwaitingClient,
		ServerJoining,
		ServerSendingWorldData,
		ServerConnected,
		Disconnecting,
		Disconnected
	}
}
