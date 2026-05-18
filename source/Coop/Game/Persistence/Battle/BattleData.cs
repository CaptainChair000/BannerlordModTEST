using System;

namespace Coop.Game.Persistence.Battle
{
	// Token: 0x020000B9 RID: 185
	public class BattleData
	{
		// Token: 0x170000A0 RID: 160
		// (get) Token: 0x06000398 RID: 920 RVA: 0x0000CA5C File Offset: 0x0000AC5C
		// (set) Token: 0x06000399 RID: 921 RVA: 0x0000CA64 File Offset: 0x0000AC64
		public int MapEventId { get; set; }

		// Token: 0x170000A1 RID: 161
		// (get) Token: 0x0600039A RID: 922 RVA: 0x0000CA6D File Offset: 0x0000AC6D
		// (set) Token: 0x0600039B RID: 923 RVA: 0x0000CA75 File Offset: 0x0000AC75
		public CoopBattlePhase Phase { get; set; }

		// Token: 0x170000A2 RID: 162
		// (get) Token: 0x0600039C RID: 924 RVA: 0x0000CA7E File Offset: 0x0000AC7E
		// (set) Token: 0x0600039D RID: 925 RVA: 0x0000CA86 File Offset: 0x0000AC86
		public int InitiatorHeroId { get; set; }
	}
}
