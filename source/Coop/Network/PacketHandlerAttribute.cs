using System;

namespace Coop.Network
{
	[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
	public class PacketHandlerAttribute : Attribute
	{
		public PacketHandlerAttribute(EConnectionState state, Protocol.EPacket eType)
		{
			this.State = state;
			this.Type = eType;
		}

		public readonly EConnectionState State;

		public readonly Protocol.EPacket Type;
	}
}
