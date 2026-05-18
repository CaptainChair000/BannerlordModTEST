using System;
using Coop.Game.Persistence;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;

namespace Coop.Game.Behaviour
{
	public class CoopWorldNotificationBehavior : CampaignBehaviorBase
	{
		public override void RegisterEvents()
		{
			CampaignEvents.WarDeclared.AddNonSerializedListener(this, new Action<IFaction, IFaction, DeclareWarAction.DeclareWarDetail>(this.OnWarDeclared));
			CampaignEvents.MakePeace.AddNonSerializedListener(this, new Action<IFaction, IFaction, MakePeaceAction.MakePeaceDetail>(this.OnMakePeace));
			CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener(this, new Action<Hero, Hero, bool>(this.OnBeforeHeroesMarried));
			CampaignEvents.RomanticStateChanged.AddNonSerializedListener(this, new Action<Hero, Hero, Romance.RomanceLevelEnum>(this.OnRomanticStateChanged));
			CampaignEvents.HeroRelationChanged.AddNonSerializedListener(this, new Action<Hero, Hero, int, bool, ChangeRelationAction.ChangeRelationDetail, Hero, Hero>(this.OnHeroRelationChanged));
			CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, new Action<Clan, Kingdom, Kingdom, ChangeKingdomAction.ChangeKingdomActionDetail, bool>(this.OnClanChangedKingdom));
			CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, new Action<Settlement, bool, Hero, Hero, Hero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail>(this.OnSettlementOwnerChanged));
			CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, new Action<PartyBase, Hero>(this.OnHeroPrisonerTaken));
			CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, new Action<Hero, PartyBase, IFaction, EndCaptivityDetail, bool>(this.OnHeroPrisonerReleased));
			CampaignEvents.WorkshopOwnerChangedEvent.AddNonSerializedListener(this, new Action<Workshop, Hero>(this.OnWorkshopOwnerChanged));
			CampaignEvents.WorkshopTypeChangedEvent.AddNonSerializedListener(this, new Action<Workshop>(this.OnWorkshopTypeChanged));
			CampaignEvents.RulingClanChanged.AddNonSerializedListener(this, new Action<Kingdom, Clan>(this.OnRulingClanChanged));
			CampaignEvents.KingdomDecisionConcluded.AddNonSerializedListener(this, new Action<KingdomDecision, DecisionOutcome, bool>(this.OnKingdomDecisionConcluded));
			CampaignEvents.OnQuestStartedEvent.AddNonSerializedListener(this, new Action<QuestBase>(this.OnQuestStarted));
			CampaignEvents.OnQuestCompletedEvent.AddNonSerializedListener(this, new Action<QuestBase, QuestBase.QuestCompleteDetails>(this.OnQuestCompleted));
		}

		public override void SyncData(IDataStore dataStore)
		{
		}

		private void OnWarDeclared(IFaction faction1, IFaction faction2, DeclareWarAction.DeclareWarDetail detail)
		{
			this.Broadcast("declare_war", Hero.MainHero?.StringId, faction1?.StringId, faction2?.StringId, "[COOP] War declared.");
		}

		private void OnMakePeace(IFaction faction1, IFaction faction2, MakePeaceAction.MakePeaceDetail detail)
		{
			this.Broadcast("make_peace", Hero.MainHero?.StringId, faction1?.StringId, faction2?.StringId, "[COOP] Peace made.");
		}

		private void OnBeforeHeroesMarried(Hero hero1, Hero hero2, bool showNotification)
		{
			this.Broadcast("marriage_apply", Hero.MainHero?.StringId, hero1?.StringId, hero2?.StringId, "[COOP] Marriage completed.");
		}

		private void OnRomanticStateChanged(Hero hero1, Hero hero2, Romance.RomanceLevelEnum romanceLevel)
		{
			this.Broadcast("romance_state", Hero.MainHero?.StringId, hero1?.StringId, hero2?.StringId, "[COOP] Romance state updated.", (int)romanceLevel);
		}

		private void OnHeroRelationChanged(Hero effectiveHero, Hero effectiveHeroGainedRelationWith, int relationChange, bool showNotification, ChangeRelationAction.ChangeRelationDetail detail, Hero originalHero, Hero originalGainedRelationWith)
		{
			if (showNotification)
			{
				int finalRelation = CharacterRelationManager.GetHeroRelation(effectiveHero, effectiveHeroGainedRelationWith);
				this.Broadcast("relation_change", originalHero?.StringId ?? effectiveHero?.StringId, effectiveHero?.StringId, effectiveHeroGainedRelationWith?.StringId, "[COOP] Relation changed.", relationChange, finalRelation);
			}
		}

		private void OnClanChangedKingdom(Clan clan, Kingdom oldKingdom, Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail detail, bool showNotification)
		{
			if (showNotification)
			{
				this.Broadcast("clan_kingdom", Hero.MainHero?.StringId, clan?.StringId, newKingdom?.StringId, "[COOP] Clan kingdom changed.", (int)detail);
			}
		}

		private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
		{
			this.Broadcast("settlement_owner", capturerHero?.StringId ?? Hero.MainHero?.StringId, settlement?.StringId, newOwner?.StringId, "[COOP] Settlement owner changed.", (int)detail, 0, capturerHero?.StringId);
		}

		private void OnHeroPrisonerTaken(PartyBase capturerParty, Hero prisoner)
		{
			this.Broadcast("prisoner_taken", capturerParty?.LeaderHero?.StringId ?? Hero.MainHero?.StringId, prisoner?.StringId, CoopWorldNotificationBehavior.EncodePartyBase(capturerParty), "[COOP] Prisoner state changed.");
		}

		private void OnHeroPrisonerReleased(Hero prisoner, PartyBase party, IFaction capturerFaction, EndCaptivityDetail detail, bool showNotification)
		{
			if (showNotification)
			{
				this.Broadcast("prisoner_released", Hero.MainHero?.StringId, prisoner?.StringId, string.Empty, "[COOP] Prisoner released.", (int)detail);
			}
		}

		private void OnWorkshopOwnerChanged(Workshop workshop, Hero oldOwner)
		{
			this.Broadcast("workshop_owner", Hero.MainHero?.StringId, CoopWorldNotificationBehavior.EncodeWorkshopKey(workshop), workshop?.Owner?.StringId, "[COOP] Workshop owner changed.", 0, 0, workshop?.WorkshopType?.StringId);
		}

		private void OnWorkshopTypeChanged(Workshop workshop)
		{
			this.Broadcast("workshop_type", Hero.MainHero?.StringId, CoopWorldNotificationBehavior.EncodeWorkshopKey(workshop), workshop?.WorkshopType?.StringId, "[COOP] Workshop production changed.");
		}

		private void OnRulingClanChanged(Kingdom kingdom, Clan newRulingClan)
		{
			this.Broadcast("ruling_clan", Hero.MainHero?.StringId, kingdom?.StringId, newRulingClan?.StringId, "[COOP] Ruling clan changed.");
		}

		private void OnKingdomDecisionConcluded(KingdomDecision decision, DecisionOutcome chosenOutcome, bool isPlayerInvolved)
		{
			KingdomPolicyDecision policyDecision = decision as KingdomPolicyDecision;
			if (policyDecision != null)
			{
				this.Broadcast("kingdom_policy", Hero.MainHero?.StringId, policyDecision.Kingdom?.StringId, policyDecision.Policy?.StringId, "[COOP] Kingdom policy changed.", policyDecision.Kingdom.HasPolicy(policyDecision.Policy) ? 1 : 0);
				return;
			}
			this.Broadcast("kingdom_decision", Hero.MainHero?.StringId, decision?.Kingdom?.StringId, decision?.GetType().Name, "[COOP] Kingdom decision concluded.");
		}

		private void OnQuestStarted(QuestBase quest)
		{
			this.Broadcast("quest_started", Hero.MainHero?.StringId, quest?.GetType().Name, string.Empty, "[COOP] Quest started.");
		}

		private void OnQuestCompleted(QuestBase quest, QuestBase.QuestCompleteDetails detail)
		{
			this.Broadcast("quest_completed", Hero.MainHero?.StringId, quest?.GetType().Name, string.Empty, "[COOP] Quest completed.", (int)detail);
		}

		private void Broadcast(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, string message, int intValue = 0, int intValue2 = 0, string textValue = "")
		{
			try
			{
				if (!Coop.IsServer || EntityManager.IsApplyingRemoteWorldAction)
				{
					return;
				}
				EntityManager entityManager = CoopServer.Instance.railServer?.entityManager;
				if (entityManager == null)
				{
					return;
				}
				entityManager.BroadcastWorldNotification(actionType, actorHeroStringId ?? string.Empty, targetStringId ?? string.Empty, secondaryStringId ?? string.Empty, message, intValue, intValue2, textValue ?? string.Empty);
			}
			catch (Exception ex)
			{
				CoopWorldNotificationBehavior.Logger.Warn(ex, "[COOP] Failed to broadcast world notification '{action}'.", actionType);
			}
		}

		private static string EncodePartyBase(PartyBase party)
		{
			if (party == null)
			{
				return string.Empty;
			}
			if (party.IsMobile && party.MobileParty != null)
			{
				return "M:" + party.MobileParty.StringId;
			}
			if (party.IsSettlement && party.Settlement != null)
			{
				return "S:" + party.Settlement.StringId;
			}
			return string.Empty;
		}

		private static string EncodeWorkshopKey(Workshop workshop)
		{
			if (workshop == null || workshop.Settlement == null)
			{
				return string.Empty;
			}
			return workshop.Settlement.StringId + "|" + workshop.Tag;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
