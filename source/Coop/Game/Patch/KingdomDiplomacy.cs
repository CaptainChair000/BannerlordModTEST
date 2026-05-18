using System;
using Coop.Sync;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace Coop.Game.Patch
{
	// Token: 0x020000E0 RID: 224
	[Patch]
	public static class KingdomDiplomacy
	{
		// Token: 0x170000E8 RID: 232
		// (get) Token: 0x06000491 RID: 1169 RVA: 0x0000EC6A File Offset: 0x0000CE6A
		public static SyncField<StanceLink, int> StanceTypeField { get; } = new SyncField<StanceLink, int>(Utils.TryField(typeof(StanceLink), "_stanceType", "StanceType"));

		// Token: 0x06000492 RID: 1170 RVA: 0x0000EC71 File Offset: 0x0000CE71
		[HarmonyPatch(typeof(DeclareWarAction), "ApplyInternal")]
		[HarmonyPostfix]
		private static void Postfix_DeclareWar(IFaction faction1, IFaction faction2)
		{
			KingdomDiplomacy.WatchStance(faction1, faction2);
		}

		// Token: 0x06000493 RID: 1171 RVA: 0x0000EC71 File Offset: 0x0000CE71
		[HarmonyPatch(typeof(MakePeaceAction), "Apply", new Type[]
		{
			typeof(IFaction),
			typeof(IFaction)
		})]
		[HarmonyPostfix]
		private static void Postfix_MakePeace(IFaction faction1, IFaction faction2)
		{
			KingdomDiplomacy.WatchStance(faction1, faction2);
		}

		// Token: 0x06000494 RID: 1172 RVA: 0x0000EC7C File Offset: 0x0000CE7C
		private static void WatchStance(IFaction faction1, IFaction faction2)
		{
			foreach (StanceLink stanceLink in FactionHelper.GetStances(faction1))
			{
				bool flag = (stanceLink.Faction1 == faction1 && stanceLink.Faction2 == faction2) || (stanceLink.Faction1 == faction2 && stanceLink.Faction2 == faction1);
				if (flag)
				{
					KingdomDiplomacy.StanceTypeField.Watch(stanceLink);
					break;
				}
			}
		}
	}
}
