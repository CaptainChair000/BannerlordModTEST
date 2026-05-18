using System;
using RailgunNet.System.Encoding;

namespace Coop.Game.Persistence.Kingdom
{
	// Token: 0x020000AE RID: 174
	public static class KingdomStanceStateSerializer
	{
		// Token: 0x0600034E RID: 846 RVA: 0x0000C23F File Offset: 0x0000A43F
		[Encoder]
		public static void WriteKingdomStanceState(this RailBitBuffer buffer, KingdomStanceState state)
		{
			buffer.WriteInt(state.StanceValue);
		}

		// Token: 0x0600034F RID: 847 RVA: 0x0000C250 File Offset: 0x0000A450
		[Decoder]
		public static KingdomStanceState ReadKingdomStanceState(this RailBitBuffer buffer)
		{
			return new KingdomStanceState
			{
				StanceValue = buffer.ReadInt()
			};
		}
	}
}
