using System;
using System.Diagnostics;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Party
{
	public class MobilePartyState : RailState
	{
		[Immutable]
		public string PartyStringId { get; set; } = string.Empty;

		[Immutable]
		public int PartyId { get; set; } = MovementState.InvalidPartyIndex;

		[Immutable]
		public string LeaderHeroStringId { get; set; } = string.Empty;

		[Mutable]
		public MovementState Movement
		{
			get
			{
				return this.movement;
			}
			set
			{
				bool flag = !this.movement.Equals(value);
				if (flag)
				{
					this.movement = value;
					Action onMovementChanged = this.OnMovementChanged;
					if (onMovementChanged != null)
					{
						onMovementChanged();
					}
				}
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnMovementChanged;

		private MovementState movement = new MovementState();
	}
}
