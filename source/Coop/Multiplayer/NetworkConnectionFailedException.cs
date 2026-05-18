using System;

namespace Coop.Multiplayer
{
	// Token: 0x02000049 RID: 73
	public class NetworkConnectionFailedException : Exception
	{
		// Token: 0x060000F8 RID: 248 RVA: 0x00003762 File Offset: 0x00001962
		public NetworkConnectionFailedException(string msg)
			: base(msg)
		{
		}
	}
}
