using System;

namespace Coop.Network
{
	public class InvalidServerConfiguration : Exception
	{
		public InvalidServerConfiguration(string msg)
			: base(msg)
		{
		}
	}
}
