using System;

namespace Coop.Network
{
	public class PacketSerializingException : Exception
	{
		public PacketSerializingException(string msg)
			: base(msg)
		{
		}
	}
}
