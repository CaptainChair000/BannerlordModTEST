using System;
using Coop.Game.Persistence;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Coop.Game.Behaviour
{
	// Token: 0x020000F3 RID: 243
	public class CoopSettlementBehavior : CampaignBehaviorBase
	{
		// Token: 0x170000EB RID: 235
		// (get) Token: 0x060004F9 RID: 1273 RVA: 0x00011868 File Offset: 0x0000FA68
		private static IEnvironmentClient ClientEnv
		{
			get
			{
				CoopClient instance = CoopClient.Instance;
				return (instance != null) ? instance.ClientEnvironment : null;
			}
		}

		// Token: 0x060004FA RID: 1274 RVA: 0x0001187C File Offset: 0x0000FA7C
		public override void RegisterEvents()
		{
			CampaignEvents.SettlementEntered.AddNonSerializedListener(this, new Action<MobileParty, Settlement, Hero>(this.OnSettlementEntered));
			CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, new Action<MobileParty, Settlement>(this.OnSettlementLeft));
			CampaignEvents.OnTroopGivenToSettlementEvent.AddNonSerializedListener(this, new Action<Hero, Settlement, TroopRoster>(this.OnTroopGivenToSettlement));
			CampaignEvents.OnItemSoldEvent.AddNonSerializedListener(this, new Action<PartyBase, PartyBase, ItemRosterElement, int, Settlement>(this.OnItemSold));
		}

		// Token: 0x060004FB RID: 1275 RVA: 0x00002850 File Offset: 0x00000A50
		public override void SyncData(IDataStore dataStore)
		{
		}

		// Token: 0x060004FC RID: 1276 RVA: 0x000118EC File Offset: 0x0000FAEC
		private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
		{
			bool flag = !Coop.IsClient && !Coop.IsServer;
			if (!flag)
			{
				bool flag2 = hero == null || settlement == null;
				if (!flag2)
				{
					bool flag3 = !CoopSettlementBehavior.IsPlayerHero(hero);
					if (!flag3)
					{
						CoopSettlementBehavior.Logger.Info<string, string>("[COOP] Settlement enter: {hero} → {settlement}.", hero.StringId, settlement.StringId);
						IEnvironmentClient clientEnv = CoopSettlementBehavior.ClientEnv;
						if (clientEnv != null)
						{
							clientEnv.RaiseSettlementEnter(settlement.StringId, hero.StringId);
						}
					}
				}
			}
		}

		// Token: 0x060004FD RID: 1277 RVA: 0x0001196C File Offset: 0x0000FB6C
		private void OnSettlementLeft(MobileParty party, Settlement settlement)
		{
			bool flag = !Coop.IsClient && !Coop.IsServer;
			if (!flag)
			{
				bool flag2 = settlement == null || party == null;
				if (!flag2)
				{
					Hero leaderHero = party.LeaderHero;
					bool flag3 = leaderHero == null || !CoopSettlementBehavior.IsPlayerHero(leaderHero);
					if (!flag3)
					{
						CoopSettlementBehavior.Logger.Info<string, string>("[COOP] Settlement leave: {hero} ← {settlement}.", leaderHero.StringId, settlement.StringId);
						IEnvironmentClient clientEnv = CoopSettlementBehavior.ClientEnv;
						if (clientEnv != null)
						{
							clientEnv.RaiseSettlementLeave(settlement.StringId, leaderHero.StringId);
						}
					}
				}
			}
		}

		// Token: 0x060004FE RID: 1278 RVA: 0x000119F8 File Offset: 0x0000FBF8
		private void OnTroopGivenToSettlement(Hero hero, Settlement settlement, TroopRoster roster)
		{
			bool flag = !Coop.IsClient && !Coop.IsServer;
			if (!flag)
			{
				bool flag2 = hero == null || settlement == null || roster == null;
				if (!flag2)
				{
					bool flag3 = !CoopSettlementBehavior.IsPlayerHero(hero);
					if (!flag3)
					{
						foreach (TroopRosterElement troopRosterElement in roster.GetTroopRoster())
						{
							bool flag4 = troopRosterElement.Character == null || troopRosterElement.Number == 0;
							if (!flag4)
							{
								CoopSettlementBehavior.Logger.Info("[COOP] Garrison: {hero} gave {count}x {troop} to {settlement}.", new object[]
								{
									hero.StringId,
									troopRosterElement.Number,
									troopRosterElement.Character.StringId,
									settlement.StringId
								});
								IEnvironmentClient clientEnv = CoopSettlementBehavior.ClientEnv;
								if (clientEnv != null)
								{
									clientEnv.RaiseSettlementGarrisonChange(settlement.StringId, hero.StringId, troopRosterElement.Character.StringId, troopRosterElement.Number);
								}
								CoopSettlementBehavior.ForwardWorldAction("settlement_garrison", hero.StringId, settlement.StringId, troopRosterElement.Character.StringId, "[COOP] Garrison synced.", troopRosterElement.Number);
							}
						}
					}
				}
			}
		}

		// Token: 0x060004FF RID: 1279 RVA: 0x00011B28 File Offset: 0x0000FD28
		private void OnItemSold(PartyBase buyer, PartyBase seller, ItemRosterElement element, int goldPrice, Settlement settlement)
		{
			bool flag = !Coop.IsClient && !Coop.IsServer;
			if (!flag)
			{
				bool flag2 = settlement == null || element.EquipmentElement.Item == null;
				if (!flag2)
				{
					bool flag3 = buyer != null && buyer.LeaderHero != null && CoopSettlementBehavior.IsPlayerHero(buyer.LeaderHero);
					bool flag4 = seller != null && seller.LeaderHero != null && CoopSettlementBehavior.IsPlayerHero(seller.LeaderHero);
					bool flag5 = !flag3 && !flag4;
					if (!flag5)
					{
						Hero hero = (flag3 ? buyer.LeaderHero : seller.LeaderHero);
						int num = (flag3 ? element.Amount : (-element.Amount));
						CoopSettlementBehavior.Logger.Info("[COOP] Trade: {hero} {action} {count}x {item} @ {settlement} for {gold}g.", new object[]
						{
							hero.StringId,
							flag3 ? "bought" : "sold",
							Math.Abs(num),
							element.EquipmentElement.Item.StringId,
							settlement.StringId,
							goldPrice
						});
						IEnvironmentClient clientEnv = CoopSettlementBehavior.ClientEnv;
						if (clientEnv != null)
						{
							clientEnv.RaiseSettlementTradeAction(settlement.StringId, hero.StringId, element.EquipmentElement.Item.StringId, num, goldPrice);
						}
						CoopSettlementBehavior.ForwardWorldAction("settlement_trade", hero.StringId, settlement.StringId, element.EquipmentElement.Item.StringId, "[COOP] Trade synced.", num, goldPrice);
					}
				}
			}
		}

		private static void ForwardWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, string message, int intValue = 0, int intValue2 = 0, string textValue = "")
		{
			if (global::Coop.Game.GameEnvironmentClient.IsApplyingWorldActionNotification)
			{
				return;
			}
			if (Coop.IsServer && !EntityManager.IsApplyingRemoteWorldAction)
			{
				EntityManager entityManager = CoopServer.Instance?.railServer?.entityManager;
				if (entityManager != null)
				{
					entityManager.BroadcastWorldNotification(actionType, actorHeroStringId, targetStringId, secondaryStringId, message, intValue, intValue2, textValue);
				}
				return;
			}
			if (CoopSettlementBehavior.IsExternalClient)
			{
				IEnvironmentClient clientEnv = CoopSettlementBehavior.ClientEnv;
				if (clientEnv != null)
				{
					clientEnv.RaiseWorldAction(actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
				}
			}
		}

		// Token: 0x06000500 RID: 1280 RVA: 0x00011C8C File Offset: 0x0000FE8C
		private static bool IsPlayerHero(Hero hero)
		{
			bool flag = hero == Hero.MainHero;
			bool flag2;
			if (flag)
			{
				flag2 = true;
			}
			else
			{
				CoopClient instance = CoopClient.Instance;
				MobileParty mobileParty;
				if (instance == null)
				{
					mobileParty = null;
				}
				else
				{
					CoopGameState gameState = instance.GameState;
					mobileParty = ((gameState != null) ? gameState.SecondPlayerParty : null);
				}
				MobileParty mobileParty2 = mobileParty;
				if (mobileParty2 != null && mobileParty2.LeaderHero == hero)
				{
					flag2 = true;
				}
				else
				{
					CoopGameState gameState2 = instance?.GameState;
					flag2 = gameState2 != null && System.Linq.Enumerable.Any(gameState2.PlayerControlledParties, p => p != null && p.LeaderHero == hero);
				}
			}
			return flag2;
		}

		private static bool IsExternalClient
		{
			get
			{
				return CoopClient.Instance != null && CoopClient.Instance.IsClientRole && !Coop.IsServer;
			}
		}

		// Token: 0x04000276 RID: 630
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
