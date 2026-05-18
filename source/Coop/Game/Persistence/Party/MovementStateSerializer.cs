using System;
using RailgunNet.System.Encoding;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game.Persistence.Party
{
	// Token: 0x020000D4 RID: 212
	public static class MovementStateSerializer
	{
		// Token: 0x170000DD RID: 221
		// (get) Token: 0x06000466 RID: 1126 RVA: 0x0000E4BC File Offset: 0x0000C6BC
		private static Compression.Coordinate2d CoordinateCompressor { get; } = new Compression.Coordinate2d();

		// Token: 0x06000467 RID: 1127 RVA: 0x0000E4C3 File Offset: 0x0000C6C3
		[Encoder]
		public static void WriteMovementState(this RailBitBuffer buffer, MovementState state)
		{
			buffer.WriteByte((byte)state.DefaultBehavior);
			MovementStateSerializer.CoordinateCompressor.Write(buffer, state.Position);
			buffer.WriteString(state.TargetSettlementStringId ?? string.Empty);
			buffer.WriteByte((byte)(state.IsTargetingPort ? 1 : 0));
			buffer.WriteString(state.TargetPartyStringId ?? string.Empty);
			buffer.WriteString(state.TargetPartyLeaderHeroStringId ?? string.Empty);
			buffer.WriteInt(state.TargetPartyIndex);
		}

		// Token: 0x06000468 RID: 1128 RVA: 0x0000E4F4 File Offset: 0x0000C6F4
		[Decoder]
		public static MovementState ReadMovementState(this RailBitBuffer buffer)
		{
			return new MovementState
			{
				DefaultBehavior = (AiBehavior)buffer.ReadByte(),
				Position = MovementStateSerializer.CoordinateCompressor.Read(buffer),
				TargetSettlementStringId = buffer.ReadString(),
				IsTargetingPort = buffer.ReadByte() != 0,
				TargetPartyStringId = buffer.ReadString(),
				TargetPartyLeaderHeroStringId = buffer.ReadString(),
				TargetPartyIndex = buffer.ReadInt()
			};
		}
	}
}
