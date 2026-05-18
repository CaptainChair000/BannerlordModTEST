using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game
{
	public class CoopGameState
	{
		public MobileParty SecondPlayerParty { get; private set; }

		/// <summary>Client process'inde yerel oyuncu; host process'inde geriye uyumluluk için son remote player hero.</summary>
		public TaleWorlds.CampaignSystem.Hero SecondPlayerHero { get; private set; }

		public CoopGameState()
		{
			this.playerParties = new HashSet<MobileParty>();
			this.remotePlayerParties = new Dictionary<string, MobileParty>();
		}

		public void AddPlayerControllerParty(MobileParty party)
		{
			if (party == null)
			{
				throw new ArgumentNullException("party");
			}
			this.playerParties.Add(party);
		}

		public void SetSecondPlayerParty(MobileParty party)
		{
			if (party == null)
			{
				throw new ArgumentNullException("party");
			}
			this.playerParties.Add(party);
			if (this.SecondPlayerParty == null)
			{
				this.SecondPlayerParty = party;
			}
			if (Coop.IsServer && party.LeaderHero != null)
			{
				this.SetRemotePlayerParty(party.LeaderHero, party);
			}
		}

		public void SetSecondPlayerHero(TaleWorlds.CampaignSystem.Hero hero)
		{
			this.SecondPlayerHero = hero ?? throw new ArgumentNullException("hero");
			if (Coop.IsServer && hero.PartyBelongedTo != null)
			{
				this.SetRemotePlayerParty(hero, hero.PartyBelongedTo);
			}
		}

		public void SetRemotePlayerParty(TaleWorlds.CampaignSystem.Hero hero, MobileParty party)
		{
			if (hero == null)
			{
				throw new ArgumentNullException("hero");
			}
			if (party == null)
			{
				throw new ArgumentNullException("party");
			}

			string key = !string.IsNullOrEmpty(hero.StringId) ? hero.StringId : party.StringId;
			if (string.IsNullOrEmpty(key))
			{
				key = party.Party != null ? party.Party.Index.ToString() : Guid.NewGuid().ToString("N");
			}

			this.remotePlayerParties[key] = party;
		}

		public bool IsPlayerControlledParty(MobileParty party)
		{
			return party != null && this.playerParties.Contains(party);
		}

		public bool IsRemotePlayerParty(MobileParty party)
		{
			return party != null && this.remotePlayerParties.Values.Contains(party);
		}

		public IEnumerable<MobileParty> PlayerControlledParties
		{
			get
			{
				return this.playerParties.Where(p => p != null);
			}
		}

		public IEnumerable<MobileParty> RemotePlayerParties
		{
			get
			{
				return this.remotePlayerParties.Values.Where(p => p != null);
			}
		}

		public MobileParty GetNearestRemotePlayerParty(MobileParty referenceParty, float maxDistance)
		{
			if (referenceParty == null)
			{
				return null;
			}
			float maxDistanceSquared = maxDistance * maxDistance;
			return this.RemotePlayerParties
				.Where(p => p != referenceParty)
				.Select(p => new
				{
					Party = p,
					DistanceSquared = referenceParty.Position.DistanceSquared(p.Position)
				})
				.Where(x => x.DistanceSquared <= maxDistanceSquared)
				.OrderBy(x => x.DistanceSquared)
				.Select(x => x.Party)
				.FirstOrDefault();
		}

		private readonly HashSet<MobileParty> playerParties;

		private readonly Dictionary<string, MobileParty> remotePlayerParties;
	}
}
