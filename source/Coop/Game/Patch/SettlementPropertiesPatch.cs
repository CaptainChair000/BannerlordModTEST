using System;
using System.Collections.Generic;
using Coop.Game.Persistence.Settlement;
using Coop.Sync;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Patch
{
	// Token: 0x020000E1 RID: 225
	[Patch]
	public static class SettlementPropertiesPatch
	{
		// Token: 0x170000E9 RID: 233
		// (get) Token: 0x06000496 RID: 1174 RVA: 0x0000ED24 File Offset: 0x0000CF24
		public static SyncFieldGroup<Town, SettlementData> TownGroup { get; } = new SyncFieldGroup<Town, SettlementData>(new List<SyncField>
		{
			new SyncField<Town, float>(Utils.TryField(typeof(Town), "_prosperity", "Prosperity")),
			new SyncField<Town, float>(Utils.TryField(typeof(Town), "_loyalty", "Loyalty"))
		});

		// Token: 0x06000497 RID: 1175 RVA: 0x0000ED2B File Offset: 0x0000CF2B
		[SyncWatch(typeof(Town), "Prosperity", MethodType.Setter)]
		[SyncWatch(typeof(Town), "Loyalty", MethodType.Setter)]
		private static void Patch_TownProperties(Town __instance)
		{
			SettlementPropertiesPatch.TownGroup.Watch(__instance);
		}
	}
}
