using System.Linq;
using Coop.Game.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game.Persistence.Party
{
	internal static class MobilePartyIdentity
	{
		public static string PartyStringId(MobileParty party)
		{
			return party != null ? (party.StringId ?? string.Empty) : string.Empty;
		}

		public static string LeaderHeroStringId(MobileParty party)
		{
			return party != null && party.LeaderHero != null ? (party.LeaderHero.StringId ?? string.Empty) : string.Empty;
		}

		public static int PartyIndex(MobileParty party)
		{
			return party != null && party.Party != null ? party.Party.Index : MovementState.InvalidPartyIndex;
		}

		public static void Fill(MobilePartyState state, MobileParty party)
		{
			state.PartyStringId = PartyStringId(party);
			state.PartyId = PartyIndex(party);
			state.LeaderHeroStringId = LeaderHeroStringId(party);
		}

		public static MovementState CreateMovementState(MobileParty party)
		{
			MovementState state = new MovementState();
			if (party == null)
			{
				return state;
			}

			state.DefaultBehavior = party.DefaultBehavior;
			state.Position = party.TargetPosition.ToVec2();
			state.IsTargetingPort = party.IsTargetingPort;
			FillTarget(state, party.TargetParty);
			FillTargetSettlement(state, party.TargetSettlement);
			return state;
		}

		public static void FillTarget(MovementState state, MobileParty targetParty)
		{
			state.TargetPartyStringId = PartyStringId(targetParty);
			state.TargetPartyLeaderHeroStringId = LeaderHeroStringId(targetParty);
			state.TargetPartyIndex = PartyIndex(targetParty);
		}

		public static void FillTargetSettlement(MovementState state, TaleWorlds.CampaignSystem.Settlements.Settlement settlement)
		{
			state.TargetSettlementStringId = settlement != null ? (settlement.StringId ?? string.Empty) : string.Empty;
		}

		public static TaleWorlds.CampaignSystem.Settlements.Settlement ResolveSettlement(string settlementStringId)
		{
			if (Campaign.Current == null || !SyncStringId.IsValid(settlementStringId))
			{
				return null;
			}
			return Campaign.Current.Settlements.FirstOrDefault(s => s.StringId == settlementStringId);
		}

		public static MobileParty Resolve(string partyStringId, string leaderHeroStringId, int partyIndex)
		{
			if (Campaign.Current == null)
			{
				return null;
			}

			if (SyncStringId.IsValid(partyStringId))
			{
				MobileParty party = MobileParty.All.FirstOrDefault(p => p.StringId == partyStringId);
				if (party != null)
				{
					return party;
				}
			}

			if (SyncStringId.IsValid(leaderHeroStringId))
			{
				MobileParty party = MobileParty.All.FirstOrDefault(p => p.LeaderHero != null && p.LeaderHero.StringId == leaderHeroStringId);
				if (party != null)
				{
					return party;
				}
			}

			return partyIndex != MovementState.InvalidPartyIndex
				? MobileParty.All.FirstOrDefault(p => p.Party != null && p.Party.Index == partyIndex)
				: null;
		}
	}
}
