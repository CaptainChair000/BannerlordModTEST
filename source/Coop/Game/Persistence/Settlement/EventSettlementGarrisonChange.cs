using System;
using JetBrains.Annotations;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Settlement
{
	public class EventSettlementGarrisonChange : RailEvent
	{
		[EventData]
		public string SettlementStringId { get; set; }

		[EventData]
		public string HeroStringId { get; set; }

		[EventData]
		public string TroopStringId { get; set; }

		[EventData]
		public int CountDelta { get; set; }

		public EventSettlementGarrisonChange()
		{
		}

		public EventSettlementGarrisonChange([CanBeNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			IEnvironmentServer environment = this.environment;
			if (environment != null)
			{
				environment.OnSettlementGarrisonChange(this.SettlementStringId, this.HeroStringId, this.TroopStringId, this.CountDelta);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
