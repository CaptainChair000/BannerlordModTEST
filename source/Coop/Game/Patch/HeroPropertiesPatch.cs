using System;
using System.Collections.Generic;
using Coop.Game.Persistence.Hero;
using Coop.Sync;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

namespace Coop.Game.Patch
{
	// Token: 0x020000DF RID: 223
	[Patch]
	public static class HeroPropertiesPatch
	{
		// Token: 0x170000E7 RID: 231
		// (get) Token: 0x0600048E RID: 1166 RVA: 0x0000EBD6 File Offset: 0x0000CDD6
		public static SyncFieldGroup<Hero, HeroData> HeroGroup { get; } = new SyncFieldGroup<Hero, HeroData>(new List<SyncField>
		{
			new SyncField<Hero, int>(Utils.TryField(typeof(Hero), "_gold", "Gold")),
			new SyncField<Hero, int>(Utils.TryField(typeof(Hero), "_health", "_hitPoints", "HitPoints")),
			new SyncField<Hero, Hero.CharacterStates>(Utils.TryField(typeof(Hero), "_heroState", "HeroState"))
		});

		// Token: 0x0600048F RID: 1167 RVA: 0x0000EBDD File Offset: 0x0000CDDD
		[SyncWatch(typeof(Hero), "Gold", MethodType.Setter)]
		[SyncWatch(typeof(Hero), "HitPoints", MethodType.Setter)]
		[SyncWatch(typeof(Hero), "HeroState", MethodType.Setter)]
		private static void Patch_HeroProperties(Hero __instance)
		{
			HeroPropertiesPatch.HeroGroup.Watch(__instance);
		}
	}
}
