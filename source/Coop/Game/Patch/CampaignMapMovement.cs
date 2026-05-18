using System;
using System.Collections.Generic;
using Coop.Game.Persistence.Party;
using Coop.Sync;
using HarmonyLib;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Patch
{
	// Token: 0x020000DC RID: 220
	[Patch]
	public static class CampaignMapMovement
	{
		// Token: 0x170000E4 RID: 228
		// (get) Token: 0x06000481 RID: 1153 RVA: 0x0000E855 File Offset: 0x0000CA55
		public static SyncFieldGroup<MobileParty, MovementData> Movement { get; } = new SyncFieldGroup<MobileParty, MovementData>(new List<SyncField>
		{
			new SyncField<MobileParty, AiBehavior>(Utils.TryField(typeof(MobileParty), "_defaultBehavior", "DefaultBehavior")),
			new SyncField<MobileParty, Settlement>(Utils.TryField(typeof(MobileParty), "_targetSettlement", "TargetSettlement")),
			new SyncField<MobileParty, MobileParty>(Utils.TryField(typeof(MobileParty), "_targetParty", "TargetParty")),
			new SyncField<MobileParty, CampaignVec2>(Utils.TryField(typeof(MobileParty), "_targetPosition", "TargetPosition")),
			new SyncField<MobileParty, bool>(Utils.TryField(typeof(MobileParty), "_isTargetingPort", "IsTargetingPort"))
		});

		// Token: 0x06000482 RID: 1154 RVA: 0x0000E85C File Offset: 0x0000CA5C
		[SyncWatch(typeof(MobileParty), "DefaultBehavior", MethodType.Setter)]
		[SyncWatch(typeof(MobileParty), "TargetParty", MethodType.Setter)]
		[SyncWatch(typeof(MobileParty), "TargetPosition", MethodType.Setter)]
		private static void Patch_Movement(MobileParty __instance)
		{
			// AGRESIF NULL CHECK: Save loading sırasında hiç çalıştırma
			// Bandit oluşturma sırasında MobileParty henüz tam initialized değil
			if (__instance?.Party == null) return;  // Party null ise henüz initialized değil
			if (Campaign.Current == null) return;    // Campaign hazır değil
			if (!ShouldWatchLocalClientParty(__instance)) return;
			CampaignMapMovement.Movement?.Watch(__instance);
		}

		private static bool ShouldWatchLocalClientParty(MobileParty party)
		{
			CoopClient client = CoopClient.Instance;
			if (client == null || !client.IsClientRole || Coop.IsServer || !client.Connected)
			{
				return false;
			}

			MobileParty controlledParty = client.GameState?.SecondPlayerParty ?? MobileParty.MainParty;
			return controlledParty != null && ReferenceEquals(party, controlledParty);
		}

		[HarmonyPatch(typeof(MobileParty), "SetTargetSettlement", new Type[]
		{
			typeof(Settlement),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_SetTargetSettlement(MobileParty __instance)
		{
			Patch_Movement(__instance);
		}

		// Token: 0x04000246 RID: 582
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
