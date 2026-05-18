using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.World
{
	public class EventClientHeroDataChunk : RailEvent
	{
		[EventData]
		public string HeroStringId { get; set; }

		[EventData]
		public byte ChunkIndex { get; set; }

		[EventData]
		public byte ChunkCount { get; set; }

		[EventData]
		public string DataChunk { get; set; }

		public EventClientHeroDataChunk([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		public EventClientHeroDataChunk()
		{
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (this.environment == null)
			{
				return;
			}

			Logger.Debug("[COOP] Client hero data chunk received: hero={id}, {index}/{count}.", this.HeroStringId, this.ChunkIndex + 1, this.ChunkCount);
			this.environment.OnClientHeroDataChunk(sender, this.HeroStringId, this.ChunkIndex, this.ChunkCount, this.DataChunk ?? string.Empty);
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
