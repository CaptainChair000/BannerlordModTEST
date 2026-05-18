using System;
using System.Net;
using Coop.Network;
using LiteNetLib;

namespace Coop.Multiplayer.Network
{
	// Token: 0x02000051 RID: 81
	public static class Extensions
	{
		// Token: 0x06000125 RID: 293 RVA: 0x0000593C File Offset: 0x00003B3C
		public static ConnectionBase GetConnection(this NetPeer peer)
		{
			return (ConnectionBase)peer.Tag;
		}

		// Token: 0x06000126 RID: 294 RVA: 0x0000595C File Offset: 0x00003B5C
		public static string ToFriendlyString(this IPEndPoint endPoint)
		{
			return string.Format("{0}:{1}", endPoint.Address, endPoint.Port);
		}

		// Token: 0x06000127 RID: 295 RVA: 0x0000598C File Offset: 0x00003B8C
		public static string ToFriendlyString(this ConnectionRequest request)
		{
			return request.RemoteEndPoint.ToFriendlyString() ?? "";
		}
	}
}
