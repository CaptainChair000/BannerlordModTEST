using System;
using Coop.Game.Behaviour;
using Coop.Game.Persistence.Battle;
using Coop.Sync;
using HarmonyLib;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Patch
{
	// Token: 0x020000DD RID: 221
	[Patch]
	public static class BattlePatch
	{
		// Token: 0x170000E5 RID: 229
		// (get) Token: 0x06000484 RID: 1156 RVA: 0x0000E914 File Offset: 0x0000CB14
		// (set) Token: 0x06000485 RID: 1157 RVA: 0x0000E91B File Offset: 0x0000CB1B
		public static IBattleEnvironment BattleEnvironment { get; set; }

		// Token: 0x06000486 RID: 1158 RVA: 0x0000E924 File Offset: 0x0000CB24
		[HarmonyPatch(typeof(PlayerEncounter), "Init", new Type[]
		{
			typeof(PartyBase),
			typeof(PartyBase),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_PlayerEncounter_Init(PartyBase ____attackerParty, PartyBase ____defenderParty)
		{
			bool flag = BattlePatch.BattleEnvironment == null;
			if (!flag)
			{
				MapEvent playerMapEvent = MapEvent.PlayerMapEvent;
				bool flag2 = playerMapEvent == null;
				if (!flag2)
				{
					bool flag3 = !playerMapEvent.IsFieldBattle && !playerMapEvent.IsSiegeAssault;
					if (!flag3)
					{
						int internalValue = (int)playerMapEvent.Id.InternalValue;
						int num = (int)((Hero.MainHero != null) ? Hero.MainHero.Id.InternalValue : uint.MaxValue);
						bool isSiegeAssault = playerMapEvent.IsSiegeAssault;
						BattlePatch.Logger.Info<int, bool>("[BattlePatch] Encounter started — MapEvent {id} isSiege={siege}.", internalValue, isSiegeAssault);
						BattlePatch.BattleEnvironment.OnLocalEncounterStarted(internalValue, num, isSiegeAssault);
					}
				}
			}
		}

		// Token: 0x06000487 RID: 1159 RVA: 0x0000E9C8 File Offset: 0x0000CBC8
		[HarmonyPatch(typeof(MissionState), "OpenNew")]
		[HarmonyPostfix]
		private static void Postfix_MissionState_OpenNew(ref Mission __result)
		{
			bool flag = __result == null;
			if (!flag)
			{
				bool flag2 = BattlePatch.BattleEnvironment == null;
				if (!flag2)
				{
					bool flag3 = !BattlePatch.BattleEnvironment.HasActiveBattle;
					if (!flag3)
					{
						int activeMapEventId = BattlePatch.BattleEnvironment.ActiveMapEventId;
						bool isActiveBattleSiege = BattlePatch.BattleEnvironment.IsActiveBattleSiege;
						string partnerHeroStringId = BattlePatch.BattleEnvironment.PartnerHeroStringId;
						bool flag4 = __result.HasMissionBehavior<CoopBattleBehavior>();
						if (!flag4)
						{
							__result.AddMissionBehavior(new CoopBattleBehavior(BattlePatch.BattleEnvironment.ClientEnvironment, activeMapEventId, isActiveBattleSiege, partnerHeroStringId));
							BattlePatch.Logger.Info<int, bool>("[BattlePatch] CoopBattleBehavior injected — MapEvent {id} isSiege={siege}.", activeMapEventId, isActiveBattleSiege);
						}
					}
				}
			}
		}

		// Token: 0x04000248 RID: 584
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
