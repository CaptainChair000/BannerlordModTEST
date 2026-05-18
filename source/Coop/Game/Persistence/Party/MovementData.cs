using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Coop.Game.Persistence.Party
{
	// Token: 0x020000D5 RID: 213
	public class MovementData : IEnumerable<object>, IEnumerable
	{
		// Token: 0x0600046A RID: 1130 RVA: 0x0000E544 File Offset: 0x0000C744
		public MovementData()
		{
			this.Values = new List<object>();
			this.Values.Add(1);
			this.Values.Add(null);
			this.Values.Add(null);
			this.Values.Add(new CampaignVec2(Vec2.Invalid, false));
			this.Values.Add(false);
		}

		// Token: 0x0600046B RID: 1131 RVA: 0x0000E5AC File Offset: 0x0000C7AC
		public MovementData(IEnumerable<object> collection)
		{
			this.Values = collection.ToList<object>();
			while (this.Values.Count < 5)
			{
				this.Values.Add(false);
			}
		}

		// Token: 0x170000DE RID: 222
		// (get) Token: 0x0600046C RID: 1132 RVA: 0x0000E5C2 File Offset: 0x0000C7C2
		// (set) Token: 0x0600046D RID: 1133 RVA: 0x0000E5D5 File Offset: 0x0000C7D5
		public AiBehavior DefaultBehaviour
		{
			get
			{
				return (AiBehavior)this.Values[0];
			}
			set
			{
				this.Values[0] = value;
			}
		}

		// Token: 0x170000DF RID: 223
		// (get) Token: 0x0600046E RID: 1134 RVA: 0x0000E5EA File Offset: 0x0000C7EA
		// (set) Token: 0x0600046F RID: 1135 RVA: 0x0000E5FD File Offset: 0x0000C7FD
		public TaleWorlds.CampaignSystem.Settlements.Settlement TargetSettlement
		{
			get
			{
				return (TaleWorlds.CampaignSystem.Settlements.Settlement)this.Values[1];
			}
			set
			{
				this.Values[1] = value;
			}
		}

		// Token: 0x170000E0 RID: 224
		// (get) Token: 0x06000470 RID: 1136 RVA: 0x0000E60D File Offset: 0x0000C80D
		// (set) Token: 0x06000471 RID: 1137 RVA: 0x0000E620 File Offset: 0x0000C820
		public MobileParty TargetParty
		{
			get
			{
				return (MobileParty)this.Values[2];
			}
			set
			{
				this.Values[2] = value;
			}
		}

		// Token: 0x170000E1 RID: 225
		// (get) Token: 0x06000472 RID: 1138 RVA: 0x0000E630 File Offset: 0x0000C830
		// (set) Token: 0x06000473 RID: 1139 RVA: 0x0000E643 File Offset: 0x0000C843
		public CampaignVec2 TargetPosition
		{
			get
			{
				return (CampaignVec2)this.Values[3];
			}
			set
			{
				this.Values[3] = value;
			}
		}

		public bool IsTargetingPort
		{
			get
			{
				return (bool)this.Values[4];
			}
			set
			{
				this.Values[4] = value;
			}
		}

		// Token: 0x170000E2 RID: 226
		// (get) Token: 0x06000474 RID: 1140 RVA: 0x0000E658 File Offset: 0x0000C858
		private List<object> Values { get; }

		// Token: 0x06000475 RID: 1141 RVA: 0x0000E660 File Offset: 0x0000C860
		public IEnumerator<object> GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x06000476 RID: 1142 RVA: 0x0000E684 File Offset: 0x0000C884
		IEnumerator IEnumerable.GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x020000D6 RID: 214
		private enum Field
		{
			// Token: 0x04000241 RID: 577
			DefaultBehavior,
			// Token: 0x04000242 RID: 578
			TargetSettlement,
			// Token: 0x04000243 RID: 579
			TargetParty,
			// Token: 0x04000244 RID: 580
			TargetPosition,
			IsTargetingPort
		}
	}
}
