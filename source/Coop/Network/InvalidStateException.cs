using System;

namespace Coop.Network
{
	public class InvalidStateException : Exception
	{
		public InvalidStateException(string msg)
			: base(msg)
		{
		}
	}
}
