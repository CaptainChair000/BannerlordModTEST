using System;

namespace Coop.Network
{
	public class MissingPacketHandlerAttributeException : Exception
	{
		public MissingPacketHandlerAttributeException(string msg)
			: base(msg)
		{
		}
	}
}
