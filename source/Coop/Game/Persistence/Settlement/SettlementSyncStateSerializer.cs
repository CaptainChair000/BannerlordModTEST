using System;
using System.Runtime.InteropServices;
using RailgunNet.System.Encoding;

namespace Coop.Game.Persistence.Settlement
{
	// Token: 0x0200009F RID: 159
	public static class SettlementSyncStateSerializer
	{
		// Token: 0x060002E5 RID: 741 RVA: 0x0000B380 File Offset: 0x00009580
		private static uint FloatToUInt(float f)
		{
			return new SettlementSyncStateSerializer.FloatUnion
			{
				FloatValue = f
			}.UIntValue;
		}

		// Token: 0x060002E6 RID: 742 RVA: 0x0000B3A8 File Offset: 0x000095A8
		private static float UIntToFloat(uint u)
		{
			return new SettlementSyncStateSerializer.FloatUnion
			{
				UIntValue = u
			}.FloatValue;
		}

		// Token: 0x060002E7 RID: 743 RVA: 0x0000B3D0 File Offset: 0x000095D0
		[Encoder]
		public static void WriteSettlementSyncState(this RailBitBuffer buffer, SettlementSyncState state)
		{
			buffer.WriteUInt(SettlementSyncStateSerializer.FloatToUInt(state.Prosperity));
			buffer.WriteInt(state.GarrisonCount);
			buffer.WriteUInt(SettlementSyncStateSerializer.FloatToUInt(state.Food));
			buffer.WriteUInt(SettlementSyncStateSerializer.FloatToUInt(state.Loyalty));
			buffer.WriteUInt(SettlementSyncStateSerializer.FloatToUInt(state.Hearth));
		}

		// Token: 0x060002E8 RID: 744 RVA: 0x0000B434 File Offset: 0x00009634
		[Decoder]
		public static SettlementSyncState ReadSettlementSyncState(this RailBitBuffer buffer)
		{
			return new SettlementSyncState
			{
				Prosperity = SettlementSyncStateSerializer.UIntToFloat(buffer.ReadUInt()),
				GarrisonCount = buffer.ReadInt(),
				Food = SettlementSyncStateSerializer.UIntToFloat(buffer.ReadUInt()),
				Loyalty = SettlementSyncStateSerializer.UIntToFloat(buffer.ReadUInt()),
				Hearth = SettlementSyncStateSerializer.UIntToFloat(buffer.ReadUInt())
			};
		}

		// Token: 0x020000A0 RID: 160
		[StructLayout(LayoutKind.Explicit)]
		private struct FloatUnion
		{
			// Token: 0x04000188 RID: 392
			[FieldOffset(0)]
			public float FloatValue;

			// Token: 0x04000189 RID: 393
			[FieldOffset(0)]
			public uint UIntValue;
		}
	}
}
