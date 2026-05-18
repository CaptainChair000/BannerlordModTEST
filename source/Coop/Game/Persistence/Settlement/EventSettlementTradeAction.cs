using System;
using JetBrains.Annotations;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Settlement
{
	public class EventSettlementTradeAction : RailEvent
	{
		[EventData]
		public string SettlementStringId { get; set; }

		[EventData]
		public string HeroStringId { get; set; }

		[EventData]
		public string ItemStringId { get; set; }

		[EventData]
		public int Count { get; set; }

		[EventData]
		public int Price { get; set; }

		public EventSettlementTradeAction()
		{
		}

		public EventSettlementTradeAction([CanBeNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			IEnvironmentServer environment = this.environment;
			if (environment != null)
			{
				environment.OnSettlementTradeAction(this.SettlementStringId, this.HeroStringId, this.ItemStringId, this.Count, this.Price);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
