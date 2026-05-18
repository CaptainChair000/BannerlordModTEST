using System;
using RailgunNet.System.Encoding;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game.Persistence.Hero
{
	// Token: 0x020000B7 RID: 183
	public static class HeroSyncStateSerializer
	{
		// Token: 0x06000381 RID: 897 RVA: 0x0000C947 File Offset: 0x0000AB47
		[Encoder]
		public static void WriteHeroSyncState(this RailBitBuffer buffer, HeroSyncState state)
		{
			buffer.WriteInt(state.Gold);
			buffer.WriteInt(state.Health);
			buffer.WriteByte((byte)state.CharacterState);
		}

		// Token: 0x06000382 RID: 898 RVA: 0x0000C974 File Offset: 0x0000AB74
		[Decoder]
		public static HeroSyncState ReadHeroSyncState(this RailBitBuffer buffer)
		{
			return new HeroSyncState
			{
				Gold = buffer.ReadInt(),
				Health = buffer.ReadInt(),
				CharacterState = (TaleWorlds.CampaignSystem.Hero.CharacterStates)buffer.ReadByte()
			};
		}
	}
}
