using RailgunNet.Logic;

namespace Coop.Game.Persistence.Marriage
{
	public class MarriageNetState : RailState
	{
		[Immutable]
		public string ProposerHeroStringId { get; set; }

		[Immutable]
		public string TargetHeroStringId { get; set; }

		[Mutable]
		public bool IsAccepted { get; set; }

		[Mutable]
		public bool IsCompleted { get; set; }

		[Mutable]
		public bool IsDivorced { get; set; }
	}
}
