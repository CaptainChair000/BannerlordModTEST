using System;

namespace Coop.Game.Persistence.Kingdom
{
	// Token: 0x020000AD RID: 173
	public class KingdomStanceState
	{
		// Token: 0x17000089 RID: 137
		// (get) Token: 0x06000348 RID: 840 RVA: 0x0000C1C1 File Offset: 0x0000A3C1
		// (set) Token: 0x06000349 RID: 841 RVA: 0x0000C1C9 File Offset: 0x0000A3C9
		public int StanceValue { get; set; } = 0;

		// Token: 0x1700008A RID: 138
		// (get) Token: 0x0600034A RID: 842 RVA: 0x0000C1D2 File Offset: 0x0000A3D2
		public bool IsAtWar
		{
			get
			{
				return this.StanceValue == 1;
			}
		}

		// Token: 0x0600034B RID: 843 RVA: 0x0000C1E0 File Offset: 0x0000A3E0
		public override bool Equals(object obj)
		{
			KingdomStanceState kingdomStanceState = obj as KingdomStanceState;
			bool flag = kingdomStanceState != null;
			return flag && this.StanceValue == kingdomStanceState.StanceValue;
		}

		// Token: 0x0600034C RID: 844 RVA: 0x0000C214 File Offset: 0x0000A414
		public override int GetHashCode()
		{
			return this.StanceValue.GetHashCode();
		}
	}
}
