using System;

namespace Coop.Network
{
	public class DuplicatePacketHandlerRegistration : Exception
	{
		public DuplicatePacketHandlerRegistration(string msg)
			: base(msg)
		{
		}
	}
}
