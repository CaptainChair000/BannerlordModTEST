using System;

namespace Coop.Network
{
	public enum EDisconnectReason : byte
	{
		ClientLeft,
		ClientJoinedAnotherServer,
		ServerIsFull,
		ServerShutDown,
		WrongProtocolVersion,
		WorldDataTransferIssue,
		Unknown
	}
}
