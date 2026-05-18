using System;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	public class EventSiegeObjectDestroyed : RailEvent
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[EventData]
		public EntityId BattleEntityId { get; set; }

		[EventData]
		public int ObjectNetworkId { get; set; }

		[EventData]
		public bool IsWallSegment { get; set; }

		[EventData]
		public int MapEventId { get; set; }

		public EventSiegeObjectDestroyed([CanBeNull] IEnvironmentClient clientEnv)
		{
			this.clientEnv = clientEnv;
		}

		public EventSiegeObjectDestroyed()
		{
			this.clientEnv = null;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (clientEnv != null)
			{
				clientEnv.OnSiegeObjectDestroyed(MapEventId, ObjectNetworkId, IsWallSegment);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentClient clientEnv;
	}
}
