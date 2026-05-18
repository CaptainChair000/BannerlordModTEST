using System;
using System.Diagnostics;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Hero
{
	public class HeroNetState : RailState
	{
		[Immutable]
		public string HeroStringId { get; set; }

		[Mutable]
		public HeroSyncState HeroSyncState
		{
			get
			{
				return this.heroSyncState;
			}
			set
			{
				bool flag = !this.heroSyncState.Equals(value);
				if (flag)
				{
					this.heroSyncState = value;
					Action onHeroStateChanged = this.OnHeroStateChanged;
					if (onHeroStateChanged != null)
					{
						onHeroStateChanged();
					}
				}
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnHeroStateChanged;

		private HeroSyncState heroSyncState = new HeroSyncState();
	}
}
