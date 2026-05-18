using System;
using JetBrains.Annotations;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Settlement
{
	public class EventSettlementLeave : RailEvent
	{
		[EventData]
		public string SettlementStringId { get; set; }

		[EventData]
		public string HeroStringId { get; set; }

		public EventSettlementLeave()
		{
		}

		public EventSettlementLeave([CanBeNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			IEnvironmentServer environment = this.environment;
			if (environment != null)
			{
				environment.OnPlayerLeftSettlement(this.SettlementStringId, this.HeroStringId);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
