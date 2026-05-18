using System;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Coop.Game.Persistence.Party
{
	// Token: 0x020000D3 RID: 211
	public class MovementState
	{
		public string TargetSettlementStringId { get; set; } = string.Empty;

		public bool IsTargetingPort { get; set; }

		public string TargetPartyStringId { get; set; } = string.Empty;

		public string TargetPartyLeaderHeroStringId { get; set; } = string.Empty;

		// Token: 0x170000DA RID: 218
		// (get) Token: 0x0600045D RID: 1117 RVA: 0x0000E3FD File Offset: 0x0000C5FD
		// (set) Token: 0x0600045E RID: 1118 RVA: 0x0000E405 File Offset: 0x0000C605
		public int TargetPartyIndex { get; set; } = -1;

		// Token: 0x170000DB RID: 219
		// (get) Token: 0x0600045F RID: 1119 RVA: 0x0000E40E File Offset: 0x0000C60E
		// (set) Token: 0x06000460 RID: 1120 RVA: 0x0000E416 File Offset: 0x0000C616
		public AiBehavior DefaultBehavior { get; set; }

		// Token: 0x170000DC RID: 220
		// (get) Token: 0x06000461 RID: 1121 RVA: 0x0000E41F File Offset: 0x0000C61F
		// (set) Token: 0x06000462 RID: 1122 RVA: 0x0000E427 File Offset: 0x0000C627
		public Vec2 Position { get; set; }

		// Token: 0x06000463 RID: 1123 RVA: 0x0000E430 File Offset: 0x0000C630
		public override bool Equals(object obj)
		{
			MovementState movementState = obj as MovementState;
			bool flag = movementState == null;
			bool flag2;
			if (flag)
			{
				flag2 = false;
			}
			else
			{
				bool flag3 = !Compare.CoordinatesEqual(this.Position, movementState.Position);
				flag2 = !flag3
					&& this.DefaultBehavior == movementState.DefaultBehavior
					&& string.Equals(this.TargetSettlementStringId ?? string.Empty, movementState.TargetSettlementStringId ?? string.Empty, StringComparison.Ordinal)
					&& this.IsTargetingPort == movementState.IsTargetingPort
					&& this.TargetPartyIndex == movementState.TargetPartyIndex
					&& string.Equals(this.TargetPartyStringId ?? string.Empty, movementState.TargetPartyStringId ?? string.Empty, StringComparison.Ordinal)
					&& string.Equals(this.TargetPartyLeaderHeroStringId ?? string.Empty, movementState.TargetPartyLeaderHeroStringId ?? string.Empty, StringComparison.Ordinal);
			}
			return flag2;
		}

		// Token: 0x06000464 RID: 1124 RVA: 0x0000E494 File Offset: 0x0000C694
		public override int GetHashCode()
		{
			return base.GetHashCode();
		}

		// Token: 0x0400023A RID: 570
		public const int InvalidPartyIndex = -1;
	}
}
