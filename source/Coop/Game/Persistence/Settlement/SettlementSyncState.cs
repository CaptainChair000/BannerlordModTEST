using System;

namespace Coop.Game.Persistence.Settlement
{
	// Token: 0x0200009E RID: 158
	public class SettlementSyncState
	{
		// Token: 0x1700006F RID: 111
		// (get) Token: 0x060002D8 RID: 728 RVA: 0x0000B2B0 File Offset: 0x000094B0
		// (set) Token: 0x060002D9 RID: 729 RVA: 0x0000B2B8 File Offset: 0x000094B8
		public float Prosperity { get; set; }

		// Token: 0x17000070 RID: 112
		// (get) Token: 0x060002DA RID: 730 RVA: 0x0000B2C1 File Offset: 0x000094C1
		// (set) Token: 0x060002DB RID: 731 RVA: 0x0000B2C9 File Offset: 0x000094C9
		public int GarrisonCount { get; set; }

		// Token: 0x17000071 RID: 113
		// (get) Token: 0x060002DC RID: 732 RVA: 0x0000B2D2 File Offset: 0x000094D2
		// (set) Token: 0x060002DD RID: 733 RVA: 0x0000B2DA File Offset: 0x000094DA
		public float Food { get; set; }

		// Token: 0x17000072 RID: 114
		// (get) Token: 0x060002DE RID: 734 RVA: 0x0000B2E3 File Offset: 0x000094E3
		// (set) Token: 0x060002DF RID: 735 RVA: 0x0000B2EB File Offset: 0x000094EB
		public float Loyalty { get; set; }

		// Token: 0x17000073 RID: 115
		// (get) Token: 0x060002E0 RID: 736 RVA: 0x0000B2F4 File Offset: 0x000094F4
		// (set) Token: 0x060002E1 RID: 737 RVA: 0x0000B2FC File Offset: 0x000094FC
		public float Hearth { get; set; }

		// Token: 0x060002E2 RID: 738 RVA: 0x0000B308 File Offset: 0x00009508
		public override bool Equals(object obj)
		{
			SettlementSyncState settlementSyncState = obj as SettlementSyncState;
			bool flag = settlementSyncState != null;
			return flag && (this.Prosperity == settlementSyncState.Prosperity && this.GarrisonCount == settlementSyncState.GarrisonCount && this.Food == settlementSyncState.Food && this.Loyalty == settlementSyncState.Loyalty) && this.Hearth == settlementSyncState.Hearth;
		}

		// Token: 0x060002E3 RID: 739 RVA: 0x0000B376 File Offset: 0x00009576
		public override int GetHashCode()
		{
			return base.GetHashCode();
		}
	}
}
