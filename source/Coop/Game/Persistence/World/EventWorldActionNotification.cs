using JetBrains.Annotations;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.World
{
	public class EventWorldActionNotification : RailEvent
	{
		[EventData]
		public string ActionType { get; set; }

		[EventData]
		public string ActorHeroStringId { get; set; }

		[EventData]
		public string TargetStringId { get; set; }

		[EventData]
		public string SecondaryStringId { get; set; }

		[EventData]
		public string Message { get; set; }

		[EventData]
		public string TextValue { get; set; }

		[EventData]
		public int IntValue { get; set; }

		[EventData]
		public int IntValue2 { get; set; }

		public EventWorldActionNotification([CanBeNull] IEnvironmentClient environment)
		{
			this.environment = environment;
		}

		public EventWorldActionNotification()
		{
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (this.environment != null)
			{
				this.environment.OnWorldActionNotification(this.ActionType, this.ActorHeroStringId, this.TargetStringId, this.SecondaryStringId, this.IntValue, this.IntValue2, this.TextValue, this.Message);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentClient environment;
	}
}
