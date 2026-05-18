using System;
using JetBrains.Annotations;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	public class EventBattleRequest : RailEvent
	{
		[EventData]
		public EntityId EntityId { get; set; }

		[EventData]
		public int MapEventId { get; set; }

		[EventData]
		public int InitiatorHeroId { get; set; }

		[EventData]
		public bool IsSiege { get; set; }

		[EventData]
		public string PartnerHeroStringId { get; set; }

		public EventBattleRequest([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		// Client tarafı: Execute çağrılmaz, sadece serialize/deserialize yapılır
		public EventBattleRequest()
		{
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			this.environment.StartBattle(this.MapEventId, this.InitiatorHeroId, this.IsSiege, this.PartnerHeroStringId);
		}

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
