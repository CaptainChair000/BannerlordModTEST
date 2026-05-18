using System;

namespace Coop.Multiplayer
{
	// Token: 0x0200004D RID: 77
	public interface ISaveData
	{
		// Token: 0x17000025 RID: 37
		// (get) Token: 0x0600010F RID: 271
		bool RequiresInitialWorldData { get; }

		// Token: 0x06000110 RID: 272
		bool Receive(ArraySegment<byte> rawData);

		// Token: 0x06000111 RID: 273
		byte[] SerializeInitialWorldState();
	}
}
