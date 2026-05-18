using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Patch;
using Coop.Game.Persistence;
using Coop.Game.Persistence.Battle;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Sync;
using NLog;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Coop.Game
{
	internal class GameEnvironmentClient : IEnvironmentClient, IBattleEnvironment
	{
		public Action<int, int, bool> RaiseBattleRequest { get; set; }

		bool IBattleEnvironment.HasActiveBattle
		{
			get
			{
				return this.hasActiveBattle;
			}
		}

		int IBattleEnvironment.ActiveMapEventId
		{
			get
			{
				return this.activeMapEventId;
			}
		}

		bool IBattleEnvironment.IsActiveBattleSiege
		{
			get
			{
				return this.isActiveBattleSiege;
			}
		}

		IEnvironmentClient IBattleEnvironment.ClientEnvironment
		{
			get
			{
				return this;
			}
		}

		string IBattleEnvironment.PartnerHeroStringId
		{
			get
			{
				return this.partnerHeroStringId;
			}
		}

		public EntityId ActiveBattleEntityId { get; private set; }

		public void SetActiveBattleEntityId(EntityId entityId)
		{
			this.ActiveBattleEntityId = entityId;
		}

		void IBattleEnvironment.OnLocalEncounterStarted(int mapEventId, int initiatorHeroId, bool isSiege)
		{
			this.activeMapEventId = mapEventId;
			this.hasActiveBattle = true;
			this.isActiveBattleSiege = isSiege;
			Action<int, int, bool> raiseBattleRequest = this.RaiseBattleRequest;
			if (raiseBattleRequest != null)
			{
				raiseBattleRequest(mapEventId, initiatorHeroId, isSiege);
			}
			GameEnvironmentClient.Logger.Info<int, bool>("Local encounter started — MapEvent {id} isSiege={siege}.", mapEventId, isSiege);
		}

		public SyncFieldGroup<MobileParty, MovementData> TargetPosition
		{
			get
			{
				return CampaignMapMovement.Movement;
			}
		}

		public SyncField<Campaign, CampaignTimeControlMode> TimeControlMode
		{
			get
			{
				return TimeControl.TimeControlMode;
			}
		}

		public SyncFieldGroup<Hero, HeroData> HeroProperties
		{
			get
			{
				return HeroPropertiesPatch.HeroGroup;
			}
		}

		public SyncField<StanceLink, int> DiplomacyStance
		{
			get
			{
				return KingdomDiplomacy.StanceTypeField;
			}
		}

		public SyncFieldGroup<Town, SettlementData> TownProperties
		{
			get
			{
				return SettlementPropertiesPatch.TownGroup;
			}
		}

		public MobileParty GetMobilePartyByIndex(int iPartyIndex)
		{
			return MobileParty.All.SingleOrDefault((MobileParty p) => p.Party.Index == iPartyIndex);
		}

		public Hero GetHeroByStringId(string heroStringId)
		{
			return Hero.AllAliveHeroes.FirstOrDefault((Hero h) => h.StringId == heroStringId)
				?? Hero.DeadOrDisabledHeroes.FirstOrDefault((Hero h) => h.StringId == heroStringId);
		}

		public StanceLink GetStanceLink(string faction1StringId, string faction2StringId)
		{
			IFaction faction = Campaign.Current.Factions.FirstOrDefault((IFaction f) => f.StringId == faction1StringId);
			IFaction faction2 = Campaign.Current.Factions.FirstOrDefault((IFaction f) => f.StringId == faction2StringId);
			if (faction == null || faction2 == null) return null;
			return faction.GetStanceWith(faction2);
		}

		public Campaign GetCurrentCampaign()
		{
			return Campaign.Current;
		}

		public int GetLocalPeerIndex()
		{
			return (Coop.IsServer && Coop.IsClient) ? 0 : 1;
		}

		public void OnBattleRequested(int mapEventId, int initiatorHeroId, string partnerHeroStringId = null)
		{
			this.activeMapEventId = mapEventId;
			this.hasActiveBattle = true;
			this.partnerHeroStringId = partnerHeroStringId;
			InformationManager.DisplayMessage(new InformationMessage(string.Format("[COOP] Battle requested for MapEvent {0}. Joining...", mapEventId)));
			GameEnvironmentClient.Logger.Info<int, string>("OnBattleRequested mapEvent={id} partnerHero={hero}.", mapEventId, partnerHeroStringId);
			bool flag = Coop.IsServer && Coop.IsClient;
			bool flag2 = !flag;
			if (flag2)
			{
				try
				{
					GameLoopRunner.RunOnMainThread(delegate
					{
						try
						{
							GameEnvironmentClient.Logger.Info("[COOP] Client auto-entering battle for MapEvent {id}.", mapEventId);
							bool flag3 = PlayerEncounter.Current != null;
							if (flag3)
							{
								PlayerEncounter.StartBattle();
							}
							else
							{
								GameEnvironmentClient.Logger.Warn("[COOP] PlayerEncounter.Current is null on client — cannot auto-start battle.");
							}
						}
						catch (Exception ex2)
						{
							GameEnvironmentClient.Logger.Error(ex2, "[COOP] Client auto-enter battle failed.");
						}
					}, true);
				}
				catch (Exception ex)
				{
					GameEnvironmentClient.Logger.Error(ex, "[COOP] OnBattleRequested: RunOnMainThread failed.");
				}
			}
		}

		public void OnBattleStarted(int mapEventId)
		{
			InformationManager.DisplayMessage(new InformationMessage("[COOP] Coop battle started — entering mission."));
			GameEnvironmentClient.Logger.Info("OnBattleStarted mapEvent={id}.", mapEventId);
		}

		public void OnBattleCompleted(int mapEventId, bool attackerWon, string resultLabel)
		{
			this.hasActiveBattle = false;
			this.activeMapEventId = -1;
			string text = (attackerWon ? "[COOP] Battle won!" : "[COOP] Battle lost.");
			InformationManager.DisplayMessage(new InformationMessage(text));
			GameEnvironmentClient.Logger.Info<int, bool, string>("OnBattleCompleted mapEvent={id} attackerWon={won} label={label}.", mapEventId, attackerWon, resultLabel);
		}

		public void OnBattleResultReady(int mapEventId, bool attackerWon, string resultLabel)
		{
			GameEnvironmentClient.Logger.Info<int, string>("OnBattleResultReady mapEvent={id} result={result}.", mapEventId, resultLabel);
			Action<int, bool, string> raiseBattleResult = this.RaiseBattleResult;
			if (raiseBattleResult != null)
			{
				raiseBattleResult(mapEventId, attackerWon, resultLabel);
			}
		}

		public void SendAgentState(int mapEventId, CoopAgentData data)
		{
			Action<int, CoopAgentData> raiseAgentState = this.RaiseAgentState;
			if (raiseAgentState != null)
			{
				raiseAgentState(mapEventId, data);
			}
		}

		public void RegisterAgentStateCallback(Action<CoopAgentData> callback)
		{
			this.agentStateCallbacks = (Action<CoopAgentData>)Delegate.Combine(this.agentStateCallbacks, callback);
		}

		public void UnregisterAgentStateCallback(Action<CoopAgentData> callback)
		{
			this.agentStateCallbacks = (Action<CoopAgentData>)Delegate.Remove(this.agentStateCallbacks, callback);
		}

		public void OnRemoteAgentStateReceived(CoopAgentData data)
		{
			Action<CoopAgentData> agentStateCallbacks = this.agentStateCallbacks;
			if (agentStateCallbacks != null)
			{
				agentStateCallbacks(data);
			}
		}

		public void OnSiegeObjectDestroyed(int mapEventId, int objectNetworkId, bool isWall)
		{
			Action<int, int, bool> raiseSiegeObjectDestroyed = this.RaiseSiegeObjectDestroyed;
			if (raiseSiegeObjectDestroyed != null)
			{
				raiseSiegeObjectDestroyed(mapEventId, objectNetworkId, isWall);
			}
		}

		public void OnRemoteArmyStateReceived(List<EventArmyState.ArmyAgentData> agents)
		{
			Action<List<EventArmyState.ArmyAgentData>> armyStateCallbacks = this.armyStateCallbacks;
			if (armyStateCallbacks != null)
			{
				armyStateCallbacks(agents);
			}
		}

		public void SendArmyState(int mapEventId, List<EventArmyState.ArmyAgentData> agents)
		{
			Action<int, List<EventArmyState.ArmyAgentData>> raiseArmyState = this.RaiseArmyState;
			if (raiseArmyState != null)
			{
				raiseArmyState(mapEventId, agents);
			}
		}

		public Action<int, bool, string> RaiseBattleResult { get; set; }

		public Action<int, CoopAgentData> RaiseAgentState { get; set; }

		public Action<int, List<EventArmyState.ArmyAgentData>> RaiseArmyState { get; set; }

		public Action<int, int, bool> RaiseSiegeObjectDestroyed { get; set; }

		public void RegisterArmyStateCallback(Action<List<EventArmyState.ArmyAgentData>> cb)
		{
			this.armyStateCallbacks = (Action<List<EventArmyState.ArmyAgentData>>)Delegate.Combine(this.armyStateCallbacks, cb);
		}

		public void UnregisterArmyStateCallback(Action<List<EventArmyState.ArmyAgentData>> cb)
		{
			this.armyStateCallbacks = (Action<List<EventArmyState.ArmyAgentData>>)Delegate.Remove(this.armyStateCallbacks, cb);
		}

		public Action<string, string> RaiseSettlementEnterAction { get; set; }

		public Action<string, string> RaiseSettlementLeaveAction { get; set; }

		public Action<string, string, string, int, int> RaiseSettlementTradeDelegate { get; set; }

		public Action<string, string, string, int> RaiseSettlementGarrisonAction { get; set; }

		public Action<string, string, string, string, int, int, string> RaiseWorldActionDelegate { get; set; }

		public void RaiseSettlementEnter(string settlementStringId, string heroStringId)
		{
			Action<string, string> raiseSettlementEnterAction = this.RaiseSettlementEnterAction;
			if (raiseSettlementEnterAction != null)
			{
				raiseSettlementEnterAction(settlementStringId, heroStringId);
			}
		}

		public void RaiseSettlementLeave(string settlementStringId, string heroStringId)
		{
			Action<string, string> raiseSettlementLeaveAction = this.RaiseSettlementLeaveAction;
			if (raiseSettlementLeaveAction != null)
			{
				raiseSettlementLeaveAction(settlementStringId, heroStringId);
			}
		}

		public void RaiseSettlementTradeAction(string settlementStringId, string heroStringId, string itemStringId, int count, int price)
		{
			Action<string, string, string, int, int> raiseSettlementTradeDelegate = this.RaiseSettlementTradeDelegate;
			if (raiseSettlementTradeDelegate != null)
			{
				raiseSettlementTradeDelegate(settlementStringId, heroStringId, itemStringId, count, price);
			}
		}

		public void RaiseSettlementGarrisonChange(string settlementStringId, string heroStringId, string troopStringId, int countDelta)
		{
			Action<string, string, string, int> raiseSettlementGarrisonAction = this.RaiseSettlementGarrisonAction;
			if (raiseSettlementGarrisonAction != null)
			{
				raiseSettlementGarrisonAction(settlementStringId, heroStringId, troopStringId, countDelta);
			}
		}

		public void OnRemoteSettlementStateChanged(string settlementStringId, string occupantHeroStringIds)
		{
			bool flag = string.IsNullOrEmpty(occupantHeroStringIds);
			if (flag)
			{
				GameEnvironmentClient.Logger.Info("[COOP] Settlement {s}: no player occupants.", settlementStringId);
			}
			else
			{
				GameEnvironmentClient.Logger.Info<string, string>("[COOP] Settlement {s} occupants: {h}.", settlementStringId, occupantHeroStringIds);
				InformationManager.DisplayMessage(new InformationMessage("[COOP] Partner is at " + settlementStringId + "."));
			}
		}

		public void OnMarriageProposalReceived(string proposerHeroStringId, string targetHeroStringId)
		{
			GameEnvironmentClient.Logger.Info<string, string>("[COOP] Marriage proposal received: {proposer} → {target}", proposerHeroStringId, targetHeroStringId);
			InformationManager.DisplayMessage(new InformationMessage("[COOP] Marriage proposal received!"));
			// Placeholder: UI'da onay/retme seçeneği gösterilmeli
		}

		public void RaiseWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue)
		{
			Action<string, string, string, string, int, int, string> raiseWorldActionDelegate = this.RaiseWorldActionDelegate;
			if (raiseWorldActionDelegate != null)
			{
				this.RecordPendingWorldAction(actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2);
				raiseWorldActionDelegate(actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
			}
		}

		public void OnWorldActionNotification(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue, string message)
		{
			GameEnvironmentClient.Logger.Info("[COOP] World action '{action}' applied: actor={actor}, target={target}, secondary={secondary}. {message}",
				actionType, actorHeroStringId, targetStringId, secondaryStringId, message);
			this.ApplyWorldActionNotification(actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
			if (!string.IsNullOrEmpty(message))
			{
				InformationManager.DisplayMessage(new InformationMessage(message, Color.FromUint(0x00FF88u)));
			}
		}

		private void ApplyWorldActionNotification(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue)
		{
			if (Campaign.Current == null)
			{
				return;
			}
			GameEnvironmentClient.IsApplyingWorldActionNotification = true;
			try
			{
				switch (actionType ?? string.Empty)
				{
					case "declare_war":
					case "make_peace":
						// Diplomacy stance itself is synchronized by KingdomDiplomacyEntityClient.
						break;
					case "marriage_apply":
						this.ApplyMarriageNotification(targetStringId, secondaryStringId);
						break;
					case "romance_state":
						this.ApplyRomanceNotification(targetStringId, secondaryStringId, intValue);
						break;
					case "relation_change":
						this.ApplyRelationNotification(targetStringId, secondaryStringId, intValue, intValue2);
						break;
					case "settlement_trade":
						this.ApplySettlementTradeNotification(actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2);
						break;
					case "settlement_garrison":
						this.ApplySettlementGarrisonNotification(actorHeroStringId, targetStringId, secondaryStringId, intValue);
						break;
					case "clan_kingdom":
						this.ApplyClanKingdomNotification(targetStringId, secondaryStringId, intValue);
						break;
					case "settlement_owner":
						this.ApplySettlementOwnerNotification(targetStringId, secondaryStringId, intValue, textValue);
						break;
					case "prisoner_taken":
						this.ApplyPrisonerTakenNotification(targetStringId, secondaryStringId);
						break;
					case "prisoner_released":
						this.ApplyPrisonerReleasedNotification(targetStringId, secondaryStringId, intValue);
						break;
					case "workshop_owner":
						this.ApplyWorkshopOwnerNotification(actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
						break;
					case "workshop_type":
						this.ApplyWorkshopTypeNotification(targetStringId, secondaryStringId);
						break;
					case "kingdom_policy":
						this.ApplyKingdomPolicyNotification(targetStringId, secondaryStringId, intValue);
						break;
					case "ruling_clan":
						this.ApplyRulingClanNotification(targetStringId, secondaryStringId);
						break;
					case "kingdom_decision":
					case "quest_started":
					case "quest_completed":
						// These are notification-only for now; the host remains authoritative for the save state.
						break;
				}
			}
			catch (Exception ex)
			{
				GameEnvironmentClient.Logger.Warn(ex, "[COOP] Failed to apply world action notification '{action}' locally.", actionType);
			}
			finally
			{
				GameEnvironmentClient.IsApplyingWorldActionNotification = false;
			}
		}

		private void ApplyDeclareWarNotification(string faction1StringId, string faction2StringId)
		{
			IFaction faction1 = this.FindFaction(faction1StringId);
			IFaction faction2 = this.FindFaction(faction2StringId);
			if (faction1 != null && faction2 != null && !faction1.IsAtWarWith(faction2))
			{
				DeclareWarAction.ApplyByDefault(faction1, faction2);
			}
		}

		private void ApplyMakePeaceNotification(string faction1StringId, string faction2StringId)
		{
			IFaction faction1 = this.FindFaction(faction1StringId);
			IFaction faction2 = this.FindFaction(faction2StringId);
			if (faction1 != null && faction2 != null && faction1.IsAtWarWith(faction2))
			{
				MakePeaceAction.Apply(faction1, faction2);
			}
		}

		private void ApplyMarriageNotification(string firstHeroStringId, string secondHeroStringId)
		{
			Hero firstHero = this.GetHeroByStringId(firstHeroStringId);
			Hero secondHero = this.GetHeroByStringId(secondHeroStringId);
			if (firstHero != null && secondHero != null && firstHero.Spouse != secondHero)
			{
				MarriageAction.Apply(firstHero, secondHero, true);
			}
		}

		private void ApplyRomanceNotification(string firstHeroStringId, string secondHeroStringId, int romanceState)
		{
			Hero firstHero = this.GetHeroByStringId(firstHeroStringId);
			Hero secondHero = this.GetHeroByStringId(secondHeroStringId);
			if (firstHero != null && secondHero != null)
			{
				ChangeRomanticStateAction.Apply(firstHero, secondHero, (Romance.RomanceLevelEnum)romanceState);
			}
		}

		private void ApplyRelationNotification(string firstHeroStringId, string secondHeroStringId, int relationChange, int finalRelation)
		{
			Hero firstHero = this.GetHeroByStringId(firstHeroStringId);
			Hero secondHero = this.GetHeroByStringId(secondHeroStringId);
			if (firstHero != null && secondHero != null && relationChange != 0)
			{
				firstHero.SetPersonalRelation(secondHero, MBMath.ClampInt(finalRelation, -100, 100));
			}
		}

		private void ApplySettlementTradeNotification(string heroStringId, string settlementStringId, string itemStringId, int count, int price)
		{
			Hero hero = this.GetHeroByStringId(heroStringId);
			Settlement settlement = this.FindSettlement(settlementStringId);
			ItemObject item = this.FindItem(itemStringId);
			MobileParty party = hero?.PartyBelongedTo;
			if (hero == null || settlement == null || item == null || party == null)
			{
				return;
			}
			int goldDelta = count > 0 ? price : -price;
			if (this.IsLocalHero(heroStringId))
			{
				Tuple<int, int> pendingAction = this.ConsumePendingWorldAction("settlement_trade", heroStringId, settlementStringId, itemStringId);
				if (pendingAction == null)
				{
					return;
				}
				count -= pendingAction.Item1;
				goldDelta -= pendingAction.Item2;
			}
			this.ApplySettlementTradeDelta(hero, settlement, item, party, count, goldDelta);
		}

		private void ApplySettlementTradeDelta(Hero hero, Settlement settlement, ItemObject item, MobileParty party, int countDelta, int goldDelta)
		{
			if (countDelta == 0 && goldDelta == 0)
			{
				return;
			}
			if (countDelta > 0)
			{
				int appliedCount = Math.Min(countDelta, this.GetItemCount(settlement.ItemRoster, item));
				if (appliedCount <= 0)
				{
					return;
				}
				if (appliedCount != countDelta && goldDelta != 0)
				{
					goldDelta = goldDelta * appliedCount / countDelta;
				}
				settlement.ItemRoster.AddToCounts(item, -appliedCount);
				party.ItemRoster.AddToCounts(item, appliedCount);
			}
			else if (countDelta < 0)
			{
				int requestedCount = Math.Abs(countDelta);
				int appliedCount = Math.Min(requestedCount, this.GetItemCount(party.ItemRoster, item));
				if (appliedCount <= 0)
				{
					return;
				}
				if (appliedCount != requestedCount && goldDelta != 0)
				{
					goldDelta = goldDelta * appliedCount / requestedCount;
				}
				party.ItemRoster.AddToCounts(item, -appliedCount);
				settlement.ItemRoster.AddToCounts(item, appliedCount);
			}
			if (goldDelta > 0)
			{
				GiveGoldAction.ApplyForCharacterToSettlement(hero, settlement, goldDelta, true);
			}
			else if (goldDelta < 0)
			{
				GiveGoldAction.ApplyForSettlementToCharacter(settlement, hero, -goldDelta, true);
			}
		}

		private void ApplySettlementGarrisonNotification(string heroStringId, string settlementStringId, string troopStringId, int countDelta)
		{
			Hero hero = this.GetHeroByStringId(heroStringId);
			Settlement settlement = this.FindSettlement(settlementStringId);
			CharacterObject troop = this.FindCharacter(troopStringId);
			MobileParty party = hero?.PartyBelongedTo;
			MobileParty garrison = settlement?.Town?.GarrisonParty;
			if (hero == null || settlement == null || troop == null || party == null || garrison == null)
			{
				return;
			}
			if (this.IsLocalHero(heroStringId))
			{
				Tuple<int, int> pendingAction = this.ConsumePendingWorldAction("settlement_garrison", heroStringId, settlementStringId, troopStringId);
				if (pendingAction == null)
				{
					return;
				}
				countDelta -= pendingAction.Item1;
			}
			this.ApplySettlementGarrisonDelta(party, garrison, troop, countDelta);
		}

		private void ApplySettlementGarrisonDelta(MobileParty party, MobileParty garrison, CharacterObject troop, int countDelta)
		{
			if (countDelta == 0)
			{
				return;
			}
			if (countDelta > 0)
			{
				int count = Math.Min(countDelta, party.MemberRoster.GetTroopCount(troop));
				if (count <= 0)
				{
					return;
				}
				party.MemberRoster.AddToCounts(troop, -count);
				garrison.MemberRoster.AddToCounts(troop, count);
				return;
			}
			int withdrawn = Math.Min(Math.Abs(countDelta), garrison.MemberRoster.GetTroopCount(troop));
			if (withdrawn <= 0)
			{
				return;
			}
			garrison.MemberRoster.AddToCounts(troop, -withdrawn);
			party.MemberRoster.AddToCounts(troop, withdrawn);
		}

		private void ApplyClanKingdomNotification(string clanStringId, string newKingdomStringId, int detailValue)
		{
			Clan clan = this.FindClan(clanStringId);
			TaleWorlds.CampaignSystem.Kingdom newKingdom = this.FindKingdom(newKingdomStringId);
			ChangeKingdomAction.ChangeKingdomActionDetail detail = (ChangeKingdomAction.ChangeKingdomActionDetail)detailValue;
			if (clan == null)
			{
				return;
			}
			switch (detail)
			{
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinAsMercenary:
					if (newKingdom != null)
					{
						ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, newKingdom, default(CampaignTime), 50, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByJoinToKingdom(clan, newKingdom, default(CampaignTime), true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdomByDefection:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByJoinToKingdomByDefection(clan, clan.Kingdom, newKingdom, default(CampaignTime), true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveKingdom(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveAsMercenary:
					if (clan.Kingdom != null || clan.IsUnderMercenaryService)
					{
						ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.CreateKingdom:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByCreateKingdom(clan, newKingdom, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByKingdomDestruction:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveByKingdomDestruction(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByClanDestruction:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveKingdomByClanDestruction(clan, true);
					}
					break;
			}
		}

		private void ApplySettlementOwnerNotification(string settlementStringId, string newOwnerHeroStringId, int detailValue, string capturerHeroStringId)
		{
			Settlement settlement = this.FindSettlement(settlementStringId);
			Hero newOwner = this.GetHeroByStringId(newOwnerHeroStringId);
			Hero capturerHero = this.GetHeroByStringId(capturerHeroStringId) ?? newOwner;
			ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail = (ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail)detailValue;
			if (settlement == null || newOwner == null || settlement.OwnerClan == newOwner.Clan)
			{
				return;
			}
			switch (detail)
			{
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege:
					ChangeOwnerOfSettlementAction.ApplyBySiege(newOwner, capturerHero, settlement);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByBarter:
					ChangeOwnerOfSettlementAction.ApplyByBarter(newOwner, settlement);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByLeaveFaction:
					ChangeOwnerOfSettlementAction.ApplyByLeaveFaction(newOwner, settlement);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision:
					ChangeOwnerOfSettlementAction.ApplyByKingDecision(newOwner, settlement);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByGift:
					ChangeOwnerOfSettlementAction.ApplyByGift(settlement, newOwner);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByRebellion:
					ChangeOwnerOfSettlementAction.ApplyByRebellion(newOwner, settlement);
					break;
				case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByClanDestruction:
					ChangeOwnerOfSettlementAction.ApplyByDestroyClan(settlement, newOwner);
					break;
				default:
					ChangeOwnerOfSettlementAction.ApplyByDefault(newOwner, settlement);
					break;
			}
		}

		private void ApplyPrisonerTakenNotification(string prisonerHeroStringId, string capturerPartyStringId)
		{
			Hero prisoner = this.GetHeroByStringId(prisonerHeroStringId);
			PartyBase capturerParty = this.FindPartyBase(capturerPartyStringId);
			if (prisoner != null && capturerParty != null && prisoner.PartyBelongedToAsPrisoner != capturerParty)
			{
				TakePrisonerAction.Apply(capturerParty, prisoner);
			}
		}

		private void ApplyPrisonerReleasedNotification(string prisonerHeroStringId, string facilitatorHeroStringId, int detailValue)
		{
			Hero prisoner = this.GetHeroByStringId(prisonerHeroStringId);
			Hero facilitator = this.GetHeroByStringId(facilitatorHeroStringId);
			if (prisoner == null || (prisoner.PartyBelongedToAsPrisoner == null && !prisoner.IsPrisoner))
			{
				return;
			}
			this.ApplyEndCaptivity(prisoner, facilitator, (EndCaptivityDetail)detailValue);
		}

		private void ApplyWorkshopOwnerNotification(string actorHeroStringId, string workshopKey, string newOwnerHeroStringId, int detailValue, int cost, string workshopTypeStringId)
		{
			Workshop workshop = this.FindWorkshop(workshopKey);
			Hero newOwner = this.GetHeroByStringId(newOwnerHeroStringId);
			WorkshopType workshopType = this.FindWorkshopType(workshopTypeStringId) ?? workshop?.WorkshopType;
			if (workshop == null || newOwner == null || workshopType == null || workshop.Owner == null || (workshop.Owner == newOwner && workshop.WorkshopType == workshopType))
			{
				return;
			}
			Hero oldOwner = workshop.Owner;
			bool shouldRefundRejectedLocalPurchase = detailValue == 1 && cost > 0 && this.IsLocalHero(actorHeroStringId) && oldOwner.StringId == actorHeroStringId && newOwner != oldOwner;
			int capital = workshop.Capital > 0 ? workshop.Capital : Campaign.Current.Models.WorkshopModel.InitialCapital;
			workshop.ChangeOwnerOfWorkshop(newOwner, workshopType, capital);
			if (shouldRefundRejectedLocalPurchase)
			{
				GiveGoldAction.ApplyBetweenCharacters(newOwner, oldOwner, cost, true);
			}
			CampaignEventDispatcher.Instance.OnWorkshopOwnerChanged(workshop, oldOwner);
		}

		private void ApplyWorkshopTypeNotification(string workshopKey, string workshopTypeStringId)
		{
			Workshop workshop = this.FindWorkshop(workshopKey);
			WorkshopType workshopType = this.FindWorkshopType(workshopTypeStringId);
			if (workshop != null && workshopType != null && workshop.WorkshopType != workshopType)
			{
				ChangeProductionTypeOfWorkshopAction.Apply(workshop, workshopType, true);
			}
		}

		private void ApplyKingdomPolicyNotification(string kingdomStringId, string policyStringId, int enabledValue)
		{
			TaleWorlds.CampaignSystem.Kingdom kingdom = this.FindKingdom(kingdomStringId);
			PolicyObject policy = this.FindPolicy(policyStringId);
			if (kingdom == null || policy == null)
			{
				return;
			}
			if (enabledValue != 0)
			{
				if (!kingdom.HasPolicy(policy))
				{
					kingdom.AddPolicy(policy);
				}
			}
			else if (kingdom.HasPolicy(policy))
			{
				kingdom.RemovePolicy(policy);
			}
		}

		private void ApplyRulingClanNotification(string kingdomStringId, string clanStringId)
		{
			TaleWorlds.CampaignSystem.Kingdom kingdom = this.FindKingdom(kingdomStringId);
			Clan clan = this.FindClan(clanStringId);
			if (kingdom != null && clan != null && kingdom.RulingClan != clan)
			{
				ChangeRulingClanAction.Apply(kingdom, clan);
			}
		}

		private void ApplyEndCaptivity(Hero prisoner, Hero facilitator, EndCaptivityDetail detail)
		{
			switch (detail)
			{
				case EndCaptivityDetail.Ransom:
					EndCaptivityAction.ApplyByRansom(prisoner, facilitator);
					break;
				case EndCaptivityDetail.ReleasedAfterPeace:
					EndCaptivityAction.ApplyByPeace(prisoner, facilitator);
					break;
				case EndCaptivityDetail.ReleasedAfterBattle:
					EndCaptivityAction.ApplyByReleasedAfterBattle(prisoner);
					break;
				case EndCaptivityDetail.ReleasedAfterEscape:
					EndCaptivityAction.ApplyByEscape(prisoner, facilitator);
					break;
				case EndCaptivityDetail.Death:
					EndCaptivityAction.ApplyByDeath(prisoner);
					break;
				case EndCaptivityDetail.ReleasedByCompensation:
					EndCaptivityAction.ApplyByReleasedByCompensation(prisoner);
					break;
				default:
					EndCaptivityAction.ApplyByReleasedByChoice(prisoner, facilitator);
					break;
			}
		}

		private IFaction FindFaction(string factionStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(factionStringId))
			{
				return null;
			}
			return Campaign.Current.Factions.FirstOrDefault(f => f.StringId == factionStringId);
		}

		private Settlement FindSettlement(string settlementStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(settlementStringId))
			{
				return null;
			}
			return Campaign.Current.Settlements.FirstOrDefault(s => s.StringId == settlementStringId);
		}

		private Clan FindClan(string clanStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(clanStringId))
			{
				return null;
			}
			return Clan.All.FirstOrDefault(c => c.StringId == clanStringId);
		}

		private TaleWorlds.CampaignSystem.Kingdom FindKingdom(string kingdomStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(kingdomStringId))
			{
				return null;
			}
			return Campaign.Current.Kingdoms.FirstOrDefault(k => k.StringId == kingdomStringId);
		}

		private PartyBase FindPartyBase(string partyStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(partyStringId))
			{
				return null;
			}
			if (partyStringId.StartsWith("M:", StringComparison.Ordinal))
			{
				string mobilePartyStringId = partyStringId.Substring(2);
				MobileParty mobileParty = MobileParty.All.FirstOrDefault(p => p.StringId == mobilePartyStringId);
				return mobileParty?.Party;
			}
			if (partyStringId.StartsWith("S:", StringComparison.Ordinal))
			{
				return this.FindSettlement(partyStringId.Substring(2))?.Party;
			}
			MobileParty fallbackParty = MobileParty.All.FirstOrDefault(p => p.StringId == partyStringId);
			return fallbackParty?.Party ?? this.FindSettlement(partyStringId)?.Party;
		}

		private Workshop FindWorkshop(string workshopKey)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(workshopKey))
			{
				return null;
			}
			string[] parts = workshopKey.Split(new char[] { '|' }, 2);
			if (parts.Length != 2)
			{
				return null;
			}
			Settlement settlement = this.FindSettlement(parts[0]);
			return settlement?.Town?.Workshops.FirstOrDefault(w => w.Tag == parts[1]);
		}

		private WorkshopType FindWorkshopType(string workshopTypeStringId)
		{
			if (string.IsNullOrEmpty(workshopTypeStringId))
			{
				return null;
			}
			return WorkshopType.Find(workshopTypeStringId);
		}

		private PolicyObject FindPolicy(string policyStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(policyStringId))
			{
				return null;
			}
			return PolicyObject.All.FirstOrDefault(p => p.StringId == policyStringId);
		}

		private void RecordPendingWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2)
		{
			if (!this.IsLocalHero(actorHeroStringId))
			{
				return;
			}
			if (actionType != "settlement_trade" && actionType != "settlement_garrison")
			{
				return;
			}
			string key = this.GetPendingWorldActionKey(actionType, actorHeroStringId, targetStringId, secondaryStringId);
			Queue<Tuple<int, int>> queue;
			if (!this.pendingWorldActions.TryGetValue(key, out queue))
			{
				queue = new Queue<Tuple<int, int>>();
				this.pendingWorldActions[key] = queue;
			}
			int signedGoldDelta = actionType == "settlement_trade" ? (intValue > 0 ? intValue2 : -intValue2) : 0;
			queue.Enqueue(Tuple.Create(intValue, signedGoldDelta));
		}

		private Tuple<int, int> ConsumePendingWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId)
		{
			string key = this.GetPendingWorldActionKey(actionType, actorHeroStringId, targetStringId, secondaryStringId);
			Queue<Tuple<int, int>> queue;
			if (!this.pendingWorldActions.TryGetValue(key, out queue) || queue.Count == 0)
			{
				return null;
			}
			Tuple<int, int> pendingAction = queue.Dequeue();
			if (queue.Count == 0)
			{
				this.pendingWorldActions.Remove(key);
			}
			return pendingAction;
		}

		private string GetPendingWorldActionKey(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId)
		{
			return (actionType ?? string.Empty) + "|" + (actorHeroStringId ?? string.Empty) + "|" + (targetStringId ?? string.Empty) + "|" + (secondaryStringId ?? string.Empty);
		}

		private bool IsLocalHero(string heroStringId)
		{
			if (string.IsNullOrEmpty(heroStringId))
			{
				return false;
			}
			Hero localHero = Hero.MainHero ?? MobileParty.MainParty?.LeaderHero;
			if (localHero != null && localHero.StringId == heroStringId)
			{
				return true;
			}
			Hero clientHero = CoopClient.Instance?.GameState?.SecondPlayerParty?.LeaderHero;
			return clientHero != null && clientHero.StringId == heroStringId;
		}

		private int GetItemCount(ItemRoster roster, ItemObject item)
		{
			if (roster == null || item == null)
			{
				return 0;
			}
			int itemIndex = roster.FindIndexOfItem(item);
			return itemIndex >= 0 ? roster.GetElementNumber(itemIndex) : 0;
		}

		private ItemObject FindItem(string itemStringId)
		{
			if (TaleWorlds.Core.Game.Current == null || string.IsNullOrEmpty(itemStringId))
			{
				return null;
			}
			return TaleWorlds.Core.Game.Current.ObjectManager.GetObject<ItemObject>(itemStringId);
		}

		private CharacterObject FindCharacter(string characterStringId)
		{
			if (TaleWorlds.Core.Game.Current == null || string.IsNullOrEmpty(characterStringId))
			{
				return null;
			}
			return TaleWorlds.Core.Game.Current.ObjectManager.GetObject<CharacterObject>(characterStringId);
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		internal static bool IsApplyingWorldActionNotification { get; private set; }

		private int activeMapEventId = -1;

		private bool hasActiveBattle;

		private bool isActiveBattleSiege;

		private string partnerHeroStringId;

		private Action<CoopAgentData> agentStateCallbacks;

		private Action<List<EventArmyState.ArmyAgentData>> armyStateCallbacks;

		private readonly Dictionary<string, Queue<Tuple<int, int>>> pendingWorldActions = new Dictionary<string, Queue<Tuple<int, int>>>();
	}
}
