using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Coop.Game.Persistence.Settlement
{
	// Token: 0x0200009B RID: 155
	public class SettlementData : IEnumerable<object>, IEnumerable
	{
		// Token: 0x060002C6 RID: 710 RVA: 0x0000B0CA File Offset: 0x000092CA
		public SettlementData()
		{
			this.Values = new List<object> { 0f, 0f };
		}

		// Token: 0x060002C7 RID: 711 RVA: 0x0000B101 File Offset: 0x00009301
		public SettlementData(IEnumerable<object> collection)
		{
			this.Values = collection.ToList<object>();
		}

		// Token: 0x17000069 RID: 105
		// (get) Token: 0x060002C8 RID: 712 RVA: 0x0000B117 File Offset: 0x00009317
		// (set) Token: 0x060002C9 RID: 713 RVA: 0x0000B12A File Offset: 0x0000932A
		public float Prosperity
		{
			get
			{
				return (float)this.Values[0];
			}
			set
			{
				this.Values[0] = value;
			}
		}

		// Token: 0x1700006A RID: 106
		// (get) Token: 0x060002CA RID: 714 RVA: 0x0000B13F File Offset: 0x0000933F
		// (set) Token: 0x060002CB RID: 715 RVA: 0x0000B152 File Offset: 0x00009352
		public float Loyalty
		{
			get
			{
				return (float)this.Values[1];
			}
			set
			{
				this.Values[1] = value;
			}
		}

		// Token: 0x1700006B RID: 107
		// (get) Token: 0x060002CC RID: 716 RVA: 0x0000B167 File Offset: 0x00009367
		private List<object> Values { get; }

		// Token: 0x060002CD RID: 717 RVA: 0x0000B16F File Offset: 0x0000936F
		public IEnumerator<object> GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x060002CE RID: 718 RVA: 0x0000B16F File Offset: 0x0000936F
		IEnumerator IEnumerable.GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x0200009C RID: 156
		private enum Field
		{
			// Token: 0x0400017D RID: 381
			Prosperity,
			// Token: 0x0400017E RID: 382
			Loyalty
		}
	}
}
