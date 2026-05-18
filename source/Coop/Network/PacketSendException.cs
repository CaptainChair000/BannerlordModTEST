using System;

namespace Coop.Network
{
	public class PacketSendException : Exception
	{
		public PacketSendException(string msg)
			: base(msg)
		{
		}
	}
}
