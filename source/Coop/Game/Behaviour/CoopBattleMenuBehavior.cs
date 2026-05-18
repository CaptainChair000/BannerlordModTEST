using System;
using Helpers;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace Coop.Game.Behaviour
{
	// Token: 0x020000EE RID: 238
	public class CoopBattleMenuBehavior : CampaignBehaviorBase
	{
		// Token: 0x060004CD RID: 1229 RVA: 0x00010637 File Offset: 0x0000E837
		public override void RegisterEvents()
		{
			CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.RegisterMenuOptions));
			CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.RegisterMenuOptions));
		}

		// Token: 0x060004CE RID: 1230 RVA: 0x00002850 File Offset: 0x00000A50
		public override void SyncData(IDataStore dataStore)
		{
		}

		// Token: 0x060004CF RID: 1231 RVA: 0x0001066C File Offset: 0x0000E86C
		private void RegisterMenuOptions(CampaignGameStarter starter)
		{
			starter.AddGameMenuOption("encounter", "coop_fight_together", CoopBattleMenuBehavior.s_FieldBattleText.ToString(), new GameMenuOption.OnConditionDelegate(this.FieldBattleCondition), new GameMenuOption.OnConsequenceDelegate(this.FieldBattleConsequence), false, 1, false, null);
			starter.AddGameMenuOption("encounter", "coop_siege_together", CoopBattleMenuBehavior.s_SiegeBattleText.ToString(), new GameMenuOption.OnConditionDelegate(this.SiegeCondition), new GameMenuOption.OnConsequenceDelegate(this.SiegeConsequence), false, 2, false, null);
			CoopBattleMenuBehavior.Logger.Info("COOP battle menu options registered.");
		}

		// Token: 0x060004D0 RID: 1232 RVA: 0x000106F8 File Offset: 0x0000E8F8
		private bool FieldBattleCondition(MenuCallbackArgs args)
		{
			if (!MenuHelper.EncounterAttackCondition(args))
			{
				return false;
			}
			MapEvent playerMapEvent = MapEvent.PlayerMapEvent;
			if (playerMapEvent == null || !playerMapEvent.IsFieldBattle)
			{
				return false;
			}
			if (!args.IsEnabled)
			{
				return true;
			}
			bool flag3 = Coop.IsServer || Coop.IsClient;
			bool flag4 = CoopBattleMenuBehavior.IsPartnerWithinRange();
			bool flag5 = !flag3;
			if (flag5)
			{
				args.Tooltip = CoopBattleMenuBehavior.s_DisabledNoCoopText;
				args.IsEnabled = false;
				return true;
			}
			bool flag6 = !flag4;
			if (flag6)
			{
				args.Tooltip = CoopBattleMenuBehavior.s_DisabledFarText;
				args.IsEnabled = false;
				return true;
			}
			args.IsEnabled = true;
			return true;
		}

		// Token: 0x060004D1 RID: 1233 RVA: 0x00010794 File Offset: 0x0000E994
		private bool SiegeCondition(MenuCallbackArgs args)
		{
			if (!MenuHelper.EncounterAttackCondition(args))
			{
				return false;
			}
			MapEvent playerMapEvent = MapEvent.PlayerMapEvent;
			if (playerMapEvent == null || !playerMapEvent.IsSiegeAssault)
			{
				return false;
			}
			if (!args.IsEnabled)
			{
				return true;
			}
			bool flag3 = Coop.IsServer || Coop.IsClient;
			bool flag4 = CoopBattleMenuBehavior.IsPartnerWithinRange();
			bool flag5 = !flag3;
			if (flag5)
			{
				args.Tooltip = CoopBattleMenuBehavior.s_DisabledNoCoopText;
				args.IsEnabled = false;
				return true;
			}
			bool flag6 = !flag4;
			if (flag6)
			{
				args.Tooltip = CoopBattleMenuBehavior.s_DisabledFarText;
				args.IsEnabled = false;
				return true;
			}
			args.IsEnabled = true;
			return true;
		}

		// Token: 0x060004D2 RID: 1234 RVA: 0x00010830 File Offset: 0x0000EA30
		private void FieldBattleConsequence(MenuCallbackArgs args)
		{
			CoopBattleMenuBehavior.Logger.Info("Player selected COOP field battle.");
			CoopBattleMenuBehavior.RequestCoopBattle(false);
			MenuHelper.EncounterAttackConsequence(args);
		}

		// Token: 0x060004D3 RID: 1235 RVA: 0x00010849 File Offset: 0x0000EA49
		private void SiegeConsequence(MenuCallbackArgs args)
		{
			CoopBattleMenuBehavior.Logger.Info("Player selected COOP siege battle.");
			CoopBattleMenuBehavior.RequestCoopBattle(true);
			MenuHelper.EncounterAttackConsequence(args);
		}

		private static void RequestCoopBattle(bool isSiege)
		{
			try
			{
				CoopServerRail railServer = CoopServer.Instance.railServer;
				if (railServer == null || railServer.entityManager == null)
				{
					CoopBattleMenuBehavior.Logger.Warn("[COOP] RequestCoopBattle skipped: server rail/entity manager is not available.");
					return;
				}
				MapEvent mapEvent = MapEvent.PlayerMapEvent ?? PlayerEncounter.Battle;
				if (mapEvent == null)
				{
					CoopBattleMenuBehavior.Logger.Warn("[COOP] RequestCoopBattle skipped: MapEvent is null.");
					return;
				}
				MobileParty partnerParty = CoopBattleMenuBehavior.FindBattlePartnerWithinRange();
				string partnerHeroStringId = partnerParty?.LeaderHero?.StringId;
				int mapEventId = unchecked((int)mapEvent.Id.InternalValue);
				int initiatorHeroId = Hero.MainHero != null ? unchecked((int)Hero.MainHero.Id.InternalValue) : -1;
				railServer.entityManager.StartBattle(mapEventId, initiatorHeroId, isSiege, partnerHeroStringId);
				CoopBattleMenuBehavior.Logger.Info("[COOP] Coop battle requested: mapEvent={mapEvent}, siege={siege}, partner={partner}.", mapEventId, isSiege, partnerHeroStringId);
			}
			catch (Exception ex)
			{
				CoopBattleMenuBehavior.Logger.Error(ex, "[COOP] RequestCoopBattle failed.");
			}
		}

		// Token: 0x060004D4 RID: 1236 RVA: 0x00010864 File Offset: 0x0000EA64
		private static bool IsPartnerWithinRange()
		{
			return CoopBattleMenuBehavior.FindBattlePartnerWithinRange() != null;
		}

		private static MobileParty FindBattlePartnerWithinRange()
		{
			bool flag = !Coop.IsServer && !Coop.IsClient;
			if (flag)
			{
				return null;
			}
			MobileParty mainParty = MobileParty.MainParty;
			bool flag3 = mainParty == null;
			if (flag3)
			{
				return null;
			}
			CoopGameState gameState = CoopClient.Instance?.GameState;
			if (gameState == null)
			{
				return null;
			}
			MapEvent playerMapEvent = MapEvent.PlayerMapEvent;
			bool flag4 = playerMapEvent != null;
			if (flag4)
			{
				foreach (MapEventParty mapEventParty in playerMapEvent.AttackerSide.Parties)
				{
					PartyBase party = mapEventParty.Party;
					MobileParty mobileParty = party?.MobileParty;
					if (mobileParty != null && mobileParty != mainParty && gameState.IsPlayerControlledParty(mobileParty))
					{
						return mobileParty;
					}
				}
				foreach (MapEventParty mapEventParty2 in playerMapEvent.DefenderSide.Parties)
				{
					PartyBase party2 = mapEventParty2.Party;
					MobileParty mobileParty2 = party2?.MobileParty;
					if (mobileParty2 != null && mobileParty2 != mainParty && gameState.IsPlayerControlledParty(mobileParty2))
					{
						return mobileParty2;
					}
				}
			}
			return gameState.GetNearestRemotePlayerParty(mainParty, PartnerRangeThreshold);
		}

		// Token: 0x04000268 RID: 616
		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		// Token: 0x04000269 RID: 617
		private static readonly TextObject s_FieldBattleText = new TextObject("{=coop_fight_together}Fight Together With Brother (COOP)", null);

		// Token: 0x0400026A RID: 618
		private static readonly TextObject s_SiegeBattleText = new TextObject("{=coop_siege_together}Siege Together With Brother (COOP)", null);

		// Token: 0x0400026B RID: 619
		private static readonly TextObject s_DisabledNoCoopText = new TextObject("{=coop_no_coop}COOP session not active.", null);

		// Token: 0x0400026C RID: 620
		private static readonly TextObject s_DisabledFarText = new TextObject("{=coop_partner_far}Your coop partner is too far away.", null);

		// Token: 0x0400026D RID: 621
		private const float PartnerRangeThreshold = 5f;
	}
}
