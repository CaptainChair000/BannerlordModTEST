using System;
using TaleWorlds.CampaignSystem;
using MBHero = TaleWorlds.CampaignSystem.Hero;

namespace Coop.Game.Persistence.Hero
{
	public class HeroSyncState
	{
		public int Gold { get; set; }
		public int Health { get; set; } = 100;
		public MBHero.CharacterStates CharacterState { get; set; } = (MBHero.CharacterStates)1;

		public override bool Equals(object obj)
		{
			HeroSyncState heroSyncState = obj as HeroSyncState;
			bool flag = heroSyncState != null;
			return flag && (this.Gold == heroSyncState.Gold && this.Health == heroSyncState.Health) && this.CharacterState == heroSyncState.CharacterState;
		}

		public override int GetHashCode()
		{
			return base.GetHashCode();
		}
	}
}
