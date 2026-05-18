using System;
using System.Diagnostics;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Battle
{
	public class BattleState : RailState
	{
		[Immutable]
		public int MapEventId { get; set; }

		[Immutable]
		public int InitiatorHeroId { get; set; }

		[Immutable]
		public bool IsSiege { get; set; }

		[Immutable]
		public string PartnerHeroStringId { get; set; }

		[Mutable]
		public CoopBattlePhase Phase
		{
			get
			{
				return this.phase;
			}
			set
			{
				bool flag = this.phase != value;
				if (flag)
				{
					this.phase = value;
					Action onPhaseChanged = this.OnPhaseChanged;
					if (onPhaseChanged != null)
					{
						onPhaseChanged();
					}
				}
			}
		}

		[Mutable]
		public int JoinedPlayersMask { get; set; }

		[Mutable]
		public bool AttackerWon { get; set; }

		[Mutable]
		public string ResultLabel { get; set; }

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnPhaseChanged;

		private CoopBattlePhase phase;
	}
}
