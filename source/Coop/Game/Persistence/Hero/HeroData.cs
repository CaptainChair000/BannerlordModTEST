using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace Coop.Game.Persistence.Hero
{
	// Token: 0x020000B0 RID: 176
	public class HeroData : IEnumerable<object>, IEnumerable
	{
		// Token: 0x06000357 RID: 855 RVA: 0x0000C300 File Offset: 0x0000A500
		public HeroData()
		{
			this.Values = new List<object>();
			this.Values.Add(0); // Gold
			this.Values.Add(100); // Health
			this.Values.Add(1); // HeroState
			this.Values.Add(0); // XP
			this.Values.Add(1); // Level
			this.Values.Add(0); // Skills (placeholder)
		}

		// Token: 0x06000358 RID: 856 RVA: 0x0000C357 File Offset: 0x0000A557
		public HeroData(IEnumerable<object> collection)
		{
			this.Values = collection.ToList<object>();
		}

		// Token: 0x1700008D RID: 141
		// (get) Token: 0x06000359 RID: 857 RVA: 0x0000C36D File Offset: 0x0000A56D
		// (set) Token: 0x0600035A RID: 858 RVA: 0x0000C380 File Offset: 0x0000A580
		public int Gold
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

		// Token: 0x1700008E RID: 142
		// (get) Token: 0x0600035B RID: 859 RVA: 0x0000C395 File Offset: 0x0000A595
		// (set) Token: 0x0600035C RID: 860 RVA: 0x0000C3A8 File Offset: 0x0000A5A8
		public int Health
		{
			get
			{
				return (int)this.Values[1];
			}
			set
			{
				this.Values[1] = value;
			}
		}

		// Token: 0x1700008F RID: 143
		// (get) Token: 0x0600035D RID: 861 RVA: 0x0000C3BD File Offset: 0x0000A5BD
		// (set) Token: 0x0600035E RID: 862 RVA: 0x0000C3D0 File Offset: 0x0000A5D0
		public TaleWorlds.CampaignSystem.Hero.CharacterStates HeroState
		{
			get
			{
				return (TaleWorlds.CampaignSystem.Hero.CharacterStates)this.Values[2];
			}
			set
			{
				this.Values[2] = value;
			}
		}

		public int XP
		{
			get
			{
				return (int)this.Values[3];
			}
			set
			{
				this.Values[3] = value;
			}
		}

		public int Level
		{
			get
			{
				return (int)this.Values[4];
			}
			set
			{
				this.Values[4] = value;
			}
		}

		public int Skills
		{
			get
			{
				return (int)this.Values[5];
			}
			set
			{
				this.Values[5] = value;
			}
		}

		// Token: 0x17000090 RID: 144
		// (get) Token: 0x0600035F RID: 863 RVA: 0x0000C3E5 File Offset: 0x0000A5E5
		private List<object> Values { get; }

		// Token: 0x06000360 RID: 864 RVA: 0x0000C3ED File Offset: 0x0000A5ED
		public IEnumerator<object> GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x06000361 RID: 865 RVA: 0x0000C3ED File Offset: 0x0000A5ED
		IEnumerator IEnumerable.GetEnumerator()
		{
			return this.Values.GetEnumerator();
		}

		// Token: 0x020000B1 RID: 177
		private enum Field
		{
			// Token: 0x040001BC RID: 444
			Gold,
			// Token: 0x040001BD RID: 445
			Health,
			// Token: 0x040001BE RID: 446
			HeroState,
			XP,
			Level,
			Skills
		}
	}
}
