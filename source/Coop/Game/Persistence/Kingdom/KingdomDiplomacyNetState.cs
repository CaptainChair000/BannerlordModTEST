using System;
using System.Diagnostics;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Kingdom
{
	public class KingdomDiplomacyNetState : RailState
	{
		[Immutable]
		public string Faction1StringId { get; set; }

		[Immutable]
		public string Faction2StringId { get; set; }

		[Mutable]
		public KingdomStanceState StanceState
		{
			get
			{
				return this.stanceState;
			}
			set
			{
				bool flag = !this.stanceState.Equals(value);
				if (flag)
				{
					this.stanceState = value;
					Action onStanceChanged = this.OnStanceChanged;
					if (onStanceChanged != null)
					{
						onStanceChanged();
					}
				}
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnStanceChanged;

		private KingdomStanceState stanceState = new KingdomStanceState();
	}
}
