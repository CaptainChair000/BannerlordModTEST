using System;
using System.Collections.Generic;
using Coop.Game.Persistence;
using Coop.Sync;
using Helpers;
using HarmonyLib;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;

namespace Coop.Game.Patch
{
	[Patch]
	public static class WorldActionPatch
	{
		[HarmonyPatch(typeof(MarriageAction), "Apply", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_MarriageApply(Hero firstHero, Hero secondHero)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || firstHero == null || secondHero == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"marriage_apply",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					firstHero.StringId,
					secondHero.StringId,
					0,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward marriage action.");
			}
		}

		[HarmonyPatch(typeof(ChangeRomanticStateAction), "Apply", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(Romance.RomanceLevelEnum)
		})]
		[HarmonyPostfix]
		private static void Postfix_RomanceApply(Hero person1, Hero person2, Romance.RomanceLevelEnum toWhat)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || person1 == null || person2 == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"romance_state",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					person1.StringId,
					person2.StringId,
					(int)toWhat,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward romance state.");
			}
		}

		[HarmonyPatch(typeof(ChangeRelationAction), "ApplyPlayerRelation", new Type[]
		{
			typeof(Hero),
			typeof(int),
			typeof(bool),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_ApplyPlayerRelation(Hero gainedRelationWith, int relation)
		{
			WorldActionPatch.ForwardRelation(Hero.MainHero, gainedRelationWith, relation);
		}

		[HarmonyPatch(typeof(ChangeRelationAction), "ApplyRelationChangeBetweenHeroes", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(int),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_ApplyRelationChangeBetweenHeroes(Hero hero, Hero gainedRelationWith, int relationChange)
		{
			WorldActionPatch.ForwardRelation(hero, gainedRelationWith, relationChange);
		}

		[HarmonyPatch(typeof(ChangeRelationAction), "ApplyEmissaryRelation", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(int),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_ApplyEmissaryRelation(Hero emissary, Hero gainedRelationWith, int relationChange)
		{
			WorldActionPatch.ForwardRelation(emissary, gainedRelationWith, relationChange);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByDefault", new Type[]
		{
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerDefault(Hero hero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(hero, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.Default);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByKingDecision", new Type[]
		{
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerKingDecision(Hero hero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(hero, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyBySiege", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerSiege(Hero newOwner, Hero capturerHero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(newOwner, capturerHero, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByLeaveFaction", new Type[]
		{
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerLeaveFaction(Hero hero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(hero, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByLeaveFaction);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByBarter", new Type[]
		{
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerBarter(Hero hero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(hero, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByBarter);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByRebellion", new Type[]
		{
			typeof(Hero),
			typeof(Settlement)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerRebellion(Hero hero, Settlement settlement)
		{
			WorldActionPatch.ForwardSettlementOwner(hero, hero, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByRebellion);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByDestroyClan", new Type[]
		{
			typeof(Settlement),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerDestroyClan(Settlement settlement, Hero newOwner)
		{
			WorldActionPatch.ForwardSettlementOwner(newOwner, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByClanDestruction);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), "ApplyByGift", new Type[]
		{
			typeof(Settlement),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_SettlementOwnerGift(Settlement settlement, Hero newOwner)
		{
			WorldActionPatch.ForwardSettlementOwner(newOwner, null, settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByGift);
		}

		[HarmonyPatch(typeof(TakePrisonerAction), "Apply", new Type[]
		{
			typeof(PartyBase),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_TakePrisoner(PartyBase capturerParty, Hero prisonerCharacter)
		{
			WorldActionPatch.ForwardPrisonerTaken(capturerParty, prisonerCharacter);
		}

		[HarmonyPatch(typeof(TakePrisonerAction), "ApplyByTakenFromPartyScreen", new Type[]
		{
			typeof(FlattenedTroopRoster)
		})]
		[HarmonyPostfix]
		private static void Postfix_TakePrisonerRoster(FlattenedTroopRoster roster)
		{
			if (roster == null)
			{
				return;
			}
			foreach (FlattenedTroopRosterElement item in roster)
			{
				if (item.Troop != null && item.Troop.IsHero)
				{
					WorldActionPatch.ForwardPrisonerTaken(PartyBase.MainParty, item.Troop.HeroObject);
				}
			}
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByReleasedAfterBattle", new Type[]
		{
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedAfterBattle(Hero character)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, null, EndCaptivityDetail.ReleasedAfterBattle);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByRansom", new Type[]
		{
			typeof(Hero),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByRansom(Hero character, Hero facilitator)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, facilitator, EndCaptivityDetail.Ransom);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByPeace", new Type[]
		{
			typeof(Hero),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByPeace(Hero character, Hero facilitator)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, facilitator, EndCaptivityDetail.ReleasedAfterPeace);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByEscape", new Type[]
		{
			typeof(Hero),
			typeof(Hero),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByEscape(Hero character, Hero facilitator)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, facilitator, EndCaptivityDetail.ReleasedAfterEscape);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByDeath", new Type[]
		{
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByDeath(Hero character)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, null, EndCaptivityDetail.Death);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByReleasedByChoice", new Type[]
		{
			typeof(Hero),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByChoice(Hero character, Hero facilitator)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, facilitator, EndCaptivityDetail.ReleasedByChoice);
		}

		[HarmonyPatch(typeof(EndCaptivityAction), "ApplyByReleasedByCompensation", new Type[]
		{
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_ReleasedByCompensation(Hero character)
		{
			WorldActionPatch.ForwardPrisonerReleased(character, null, EndCaptivityDetail.ReleasedByCompensation);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByPlayerBuying", new Type[]
		{
			typeof(Workshop)
		})]
		[HarmonyPrefix]
		private static void Prefix_WorkshopPlayerBuying(Workshop workshop, ref int __state)
		{
			__state = workshop != null && Campaign.Current != null ? Campaign.Current.Models.WorkshopModel.GetCostForPlayer(workshop) : 0;
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByPlayerBuying", new Type[]
		{
			typeof(Workshop)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopPlayerBuying(Workshop workshop, int __state)
		{
			WorldActionPatch.ForwardWorkshopOwner(workshop, Hero.MainHero, 1, __state, workshop?.WorkshopType);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByPlayerSelling", new Type[]
		{
			typeof(Workshop),
			typeof(Hero),
			typeof(WorkshopType)
		})]
		[HarmonyPrefix]
		private static void Prefix_WorkshopPlayerSelling(Workshop workshop, ref int __state)
		{
			__state = workshop != null && Campaign.Current != null ? Campaign.Current.Models.WorkshopModel.GetCostForNotable(workshop) : 0;
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByPlayerSelling", new Type[]
		{
			typeof(Workshop),
			typeof(Hero),
			typeof(WorkshopType)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopPlayerSelling(Workshop workshop, Hero newOwner, WorkshopType workshopType, int __state)
		{
			WorldActionPatch.ForwardWorkshopOwner(workshop, newOwner, 2, __state, workshopType);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByDeath", new Type[]
		{
			typeof(Workshop),
			typeof(Hero)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopDeath(Workshop workshop, Hero newOwner)
		{
			WorldActionPatch.ForwardWorkshopOwner(workshop, newOwner, 3, 0, workshop?.WorkshopType);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByWar", new Type[]
		{
			typeof(Workshop),
			typeof(Hero),
			typeof(WorkshopType)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopWar(Workshop workshop, Hero newOwner, WorkshopType workshopType)
		{
			WorldActionPatch.ForwardWorkshopOwner(workshop, newOwner, 4, 0, workshopType);
		}

		[HarmonyPatch(typeof(ChangeOwnerOfWorkshopAction), "ApplyByBankruptcy", new Type[]
		{
			typeof(Workshop),
			typeof(Hero),
			typeof(WorkshopType),
			typeof(int)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopBankruptcy(Workshop workshop, Hero newOwner, WorkshopType workshopType, int cost)
		{
			WorldActionPatch.ForwardWorkshopOwner(workshop, newOwner, 5, cost, workshopType);
		}

		[HarmonyPatch(typeof(ChangeProductionTypeOfWorkshopAction), "Apply", new Type[]
		{
			typeof(Workshop),
			typeof(WorkshopType),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_WorkshopType(Workshop workshop, WorkshopType newWorkshopType, bool ignoreCost)
		{
			WorldActionPatch.ForwardWorkshopType(workshop, newWorkshopType, ignoreCost);
		}

		[HarmonyPatch(typeof(TaleWorlds.CampaignSystem.Kingdom), "AddPolicy", new Type[]
		{
			typeof(PolicyObject)
		})]
		[HarmonyPostfix]
		private static void Postfix_AddPolicy(TaleWorlds.CampaignSystem.Kingdom __instance, PolicyObject policy)
		{
			WorldActionPatch.ForwardKingdomPolicy(__instance, policy, true);
		}

		[HarmonyPatch(typeof(TaleWorlds.CampaignSystem.Kingdom), "RemovePolicy", new Type[]
		{
			typeof(PolicyObject)
		})]
		[HarmonyPostfix]
		private static void Postfix_RemovePolicy(TaleWorlds.CampaignSystem.Kingdom __instance, PolicyObject policy)
		{
			WorldActionPatch.ForwardKingdomPolicy(__instance, policy, false);
		}

		[HarmonyPatch(typeof(ChangeRulingClanAction), "Apply", new Type[]
		{
			typeof(TaleWorlds.CampaignSystem.Kingdom),
			typeof(Clan)
		})]
		[HarmonyPostfix]
		private static void Postfix_RulingClan(TaleWorlds.CampaignSystem.Kingdom kingdom, Clan clan)
		{
			WorldActionPatch.ForwardRulingClan(kingdom, clan);
		}

		[HarmonyPatch(typeof(PartyScreenLogic), "DoneLogic", new Type[]
		{
			typeof(bool)
		})]
		[HarmonyPrefix]
		private static void Prefix_PartyScreenDoneLogic(PartyScreenLogic __instance, ref Tuple<Hero, Settlement, List<Tuple<CharacterObject, int>>> __state)
		{
			__state = WorldActionPatch.CollectGarrisonTransferDeltas(__instance);
		}

		[HarmonyPatch(typeof(PartyScreenLogic), "DoneLogic", new Type[]
		{
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_PartyScreenDoneLogic(bool __result, Tuple<Hero, Settlement, List<Tuple<CharacterObject, int>>> __state)
		{
			if (!__result || __state == null)
			{
				return;
			}
			foreach (Tuple<CharacterObject, int> delta in __state.Item3)
			{
				WorldActionPatch.ForwardGarrisonTransfer(__state.Item1, __state.Item2, delta.Item1, delta.Item2);
			}
		}

		[HarmonyPatch(typeof(PartyScreenHelper), "DonateGarrisonDoneHandler", new Type[]
		{
			typeof(TroopRoster),
			typeof(TroopRoster),
			typeof(TroopRoster),
			typeof(TroopRoster),
			typeof(FlattenedTroopRoster),
			typeof(FlattenedTroopRoster),
			typeof(bool),
			typeof(PartyBase),
			typeof(PartyBase)
		})]
		[HarmonyPostfix]
		private static void Postfix_DonateGarrisonDoneHandler(bool __result, TroopRoster leftMemberRoster)
		{
			if (!__result || leftMemberRoster == null || Hero.MainHero == null || Hero.MainHero.CurrentSettlement == null)
			{
				return;
			}
			Settlement settlement = Hero.MainHero.CurrentSettlement;
			foreach (TroopRosterElement item in leftMemberRoster.GetTroopRoster())
			{
				if (item.Character != null && item.Number > 0)
				{
					WorldActionPatch.ForwardGarrisonTransfer(Hero.MainHero, settlement, item.Character, item.Number);
				}
			}
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByJoinToKingdom", new Type[]
		{
			typeof(Clan),
			typeof(Kingdom),
			typeof(CampaignTime),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_JoinToKingdom(Clan clan, Kingdom newKingdom)
		{
			WorldActionPatch.ForwardClanKingdom(clan, newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByJoinToKingdomByDefection", new Type[]
		{
			typeof(Clan),
			typeof(Kingdom),
			typeof(Kingdom),
			typeof(CampaignTime),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_JoinToKingdomByDefection(Clan clan, Kingdom newKingdom)
		{
			WorldActionPatch.ForwardClanKingdom(clan, newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdomByDefection);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByCreateKingdom", new Type[]
		{
			typeof(Clan),
			typeof(Kingdom),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_CreateKingdom(Clan clan, Kingdom newKingdom)
		{
			WorldActionPatch.ForwardClanKingdom(clan, newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail.CreateKingdom);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByLeaveByKingdomDestruction", new Type[]
		{
			typeof(Clan),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_LeaveByKingdomDestruction(Clan clan)
		{
			WorldActionPatch.ForwardClanKingdom(clan, null, ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByKingdomDestruction);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByLeaveKingdom", new Type[]
		{
			typeof(Clan),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_LeaveKingdom(Clan clan)
		{
			WorldActionPatch.ForwardClanKingdom(clan, null, ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByLeaveWithRebellionAgainstKingdom", new Type[]
		{
			typeof(Clan),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_LeaveWithRebellionAgainstKingdom(Clan clan)
		{
			WorldActionPatch.ForwardClanKingdom(clan, null, ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByJoinFactionAsMercenary", new Type[]
		{
			typeof(Clan),
			typeof(Kingdom),
			typeof(CampaignTime),
			typeof(int),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_JoinFactionAsMercenary(Clan clan, Kingdom newKingdom)
		{
			WorldActionPatch.ForwardClanKingdom(clan, newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail.JoinAsMercenary);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByLeaveKingdomAsMercenary", new Type[]
		{
			typeof(Clan),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_LeaveKingdomAsMercenary(Clan mercenaryClan)
		{
			WorldActionPatch.ForwardClanKingdom(mercenaryClan, null, ChangeKingdomAction.ChangeKingdomActionDetail.LeaveAsMercenary);
		}

		[HarmonyPatch(typeof(ChangeKingdomAction), "ApplyByLeaveKingdomByClanDestruction", new Type[]
		{
			typeof(Clan),
			typeof(bool)
		})]
		[HarmonyPostfix]
		private static void Postfix_LeaveKingdomByClanDestruction(Clan clan)
		{
			WorldActionPatch.ForwardClanKingdom(clan, null, ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByClanDestruction);
		}

		private static void ForwardRelation(Hero hero, Hero gainedRelationWith, int relationChange)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || hero == null || gainedRelationWith == null || relationChange == 0)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"relation_change",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					hero.StringId,
					gainedRelationWith.StringId,
					relationChange,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward relation change.");
			}
		}

		private static void ForwardClanKingdom(Clan clan, Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail detail)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || clan == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"clan_kingdom",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					clan.StringId,
					newKingdom != null ? newKingdom.StringId : string.Empty,
					(int)detail,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward clan kingdom action.");
			}
		}

		private static void ForwardSettlementOwner(Hero newOwner, Hero capturerHero, Settlement settlement, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || newOwner == null || settlement == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"settlement_owner",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					settlement.StringId,
					newOwner.StringId,
					(int)detail,
					0,
					capturerHero != null ? capturerHero.StringId : string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward settlement owner action.");
			}
		}

		private static void ForwardPrisonerTaken(PartyBase capturerParty, Hero prisoner)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || capturerParty == null || prisoner == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"prisoner_taken",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					prisoner.StringId,
					WorldActionPatch.EncodePartyBase(capturerParty),
					0,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward prisoner taken action.");
			}
		}

		private static void ForwardPrisonerReleased(Hero prisoner, Hero facilitator, EndCaptivityDetail detail)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || prisoner == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"prisoner_released",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					prisoner.StringId,
					facilitator != null ? facilitator.StringId : string.Empty,
					(int)detail,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward prisoner release action.");
			}
		}

		private static void ForwardWorkshopOwner(Workshop workshop, Hero newOwner, int detail, int cost, WorkshopType workshopType)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || workshop == null || newOwner == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"workshop_owner",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					WorldActionPatch.EncodeWorkshopKey(workshop),
					newOwner.StringId,
					detail,
					cost,
					workshopType != null ? workshopType.StringId : string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward workshop owner action.");
			}
		}

		private static void ForwardWorkshopType(Workshop workshop, WorkshopType workshopType, bool ignoreCost)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || workshop == null || workshopType == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"workshop_type",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					WorldActionPatch.EncodeWorkshopKey(workshop),
					workshopType.StringId,
					ignoreCost ? 1 : 0,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward workshop type action.");
			}
		}

		private static void ForwardKingdomPolicy(TaleWorlds.CampaignSystem.Kingdom kingdom, PolicyObject policy, bool enabled)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || kingdom == null || policy == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"kingdom_policy",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					kingdom.StringId,
					policy.StringId,
					enabled ? 1 : 0,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward kingdom policy action.");
			}
		}

		private static void ForwardRulingClan(TaleWorlds.CampaignSystem.Kingdom kingdom, Clan clan)
		{
			try
			{
				if (!WorldActionPatch.ShouldForward || kingdom == null || clan == null)
				{
					return;
				}
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"ruling_clan",
					Hero.MainHero != null ? Hero.MainHero.StringId : string.Empty,
					kingdom.StringId,
					clan.StringId,
					0,
					0,
					string.Empty);
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to forward ruling clan action.");
			}
		}

		private static Tuple<Hero, Settlement, List<Tuple<CharacterObject, int>>> CollectGarrisonTransferDeltas(PartyScreenLogic logic)
		{
			try
			{
				if (logic == null || logic.CurrentData == null)
				{
					return null;
				}
				PartyScreenData initialData = AccessTools.Field(typeof(PartyScreenLogic), "_initialData")?.GetValue(logic) as PartyScreenData;
				if (initialData == null)
				{
					return null;
				}
				Hero actorHero;
				Settlement settlement;
				PartyScreenLogic.PartyRosterSide garrisonSide;
				Settlement leftGarrisonSettlement = WorldActionPatch.GetGarrisonSettlement(logic.LeftOwnerParty);
				Settlement rightGarrisonSettlement = WorldActionPatch.GetGarrisonSettlement(logic.RightOwnerParty);
				if (leftGarrisonSettlement != null && logic.RightOwnerParty?.LeaderHero != null)
				{
					actorHero = logic.RightOwnerParty.LeaderHero;
					settlement = leftGarrisonSettlement;
					garrisonSide = PartyScreenLogic.PartyRosterSide.Left;
				}
				else if (rightGarrisonSettlement != null && logic.LeftOwnerParty?.LeaderHero != null)
				{
					actorHero = logic.LeftOwnerParty.LeaderHero;
					settlement = rightGarrisonSettlement;
					garrisonSide = PartyScreenLogic.PartyRosterSide.Right;
				}
				else
				{
					return null;
				}
				List<Tuple<CharacterObject, int>> deltas = new List<Tuple<CharacterObject, int>>();
				foreach (TroopTradeDifference difference in logic.CurrentData.GetTroopTradeDifferencesFromTo(initialData, garrisonSide))
				{
					if (!difference.IsPrisoner && difference.Troop != null && difference.DifferenceCount != 0)
					{
						deltas.Add(Tuple.Create(difference.Troop, difference.DifferenceCount));
					}
				}
				return deltas.Count > 0 ? Tuple.Create(actorHero, settlement, deltas) : null;
			}
			catch (Exception ex)
			{
				WorldActionPatch.Logger.Warn(ex, "[COOP] Failed to collect garrison party screen transfer.");
				return null;
			}
		}

		private static void ForwardGarrisonTransfer(Hero actorHero, Settlement settlement, CharacterObject troop, int countDelta)
		{
			if (actorHero == null || settlement == null || troop == null || countDelta == 0 || GameEnvironmentClient.IsApplyingWorldActionNotification || EntityManager.IsApplyingRemoteWorldAction)
			{
				return;
			}
			if (Coop.IsServer)
			{
				EntityManager entityManager = CoopServer.Instance?.railServer?.entityManager;
				if (entityManager != null)
				{
					entityManager.BroadcastWorldNotification("settlement_garrison", actorHero.StringId, settlement.StringId, troop.StringId, "[COOP] Garrison synced.", countDelta);
				}
				return;
			}
			if (WorldActionPatch.ShouldForward)
			{
				WorldActionPatch.ClientEnvironment.RaiseWorldAction(
					"settlement_garrison",
					actorHero.StringId,
					settlement.StringId,
					troop.StringId,
					countDelta,
					0,
					string.Empty);
			}
		}

		private static Settlement GetGarrisonSettlement(PartyBase party)
		{
			if (party == null || !party.IsMobile || party.MobileParty == null || !party.MobileParty.IsGarrison)
			{
				return null;
			}
			return party.MobileParty.CurrentSettlement ?? party.MobileParty.GarrisonPartyComponent?.Settlement;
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

		private static bool ShouldForward
		{
			get
			{
				CoopClient client = CoopClient.Instance;
				return client != null && client.IsClientRole && !Coop.IsServer && client.ClientEnvironment != null && !GameEnvironmentClient.IsApplyingWorldActionNotification;
			}
		}

		private static IEnvironmentClient ClientEnvironment
		{
			get
			{
				return CoopClient.Instance.ClientEnvironment;
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
