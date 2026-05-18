using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Coop.Game.Persistence.Kingdom
{
	// Token: 0x020000A8 RID: 168
	public class KingdomDiplomacyData : IEnumerable<object>, IEnumerable
	{
		// Token: 0x06000328 RID: 808 RVA: 0x0000BCEA File Offset: 0x00009EEA
		public KingdomDiplomacyData()
		{
			this.Values = new List<object> { 0 };
		}

		// Token: 0x06000329 RID: 809 RVA: 0x0000BD0C File Offset: 0x00009F0C
		public KingdomDiplomacyData(IEnumerable<object> collection)
		{
			this.Values = collection.ToList<object>();
		}

		// Token: 0x17000083 RID: 131
		// (get) Token: 0x0600032A RID: 810 RVA: 0x0000BD22 File Offset: 0x00009F22
		// (set) Token: 0x0600032B RID: 811 RVA: 0x0000BD35 File Offset: 0x00009F35
		public int StanceValue
		{
			get
			{
				return (int)this.Values[0];
			}
			set
			{
				this.Values[0] = value;
			}
		}

		// Token: 0x17000084 RID: 132
		// (get) Token: 0x0600032C RID: 812 RVA: 0x0000BD4A File Offset: 0x00009F4A
		public bool IsAtWar
		{
			get
			{
				return this.StanceValue == 1;
			}
		}

		// Token: 0x17000085 RID: 133
		// (get) Token: 0x0600032D RID: 813 RVA: 0x0000BD55 File Offset: 0x00009F55
		private List<object> Values { get; }

		// Token: 0x0600032E RID: 814 RVA: 0x0000BD5D File Offset: 0x00009F5D
		public IEnumerator<object> GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x0600032F RID: 815 RVA: 0x0000BD5D File Offset: 0x00009F5D
		IEnumerator IEnumerable.GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}
	}
}
