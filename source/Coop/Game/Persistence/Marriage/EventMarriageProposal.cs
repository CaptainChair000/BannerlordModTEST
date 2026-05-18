using System;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Persistence.Marriage
{
	public class EventMarriageProposal : RailEvent
	{
		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();

		[EventData]
		public EntityId EntityId { get; set; }

		[EventData]
		public string ProposerHeroStringId { get; set; }

		[EventData]
		public string TargetHeroStringId { get; set; }

		public EventMarriageProposal([CanBeNull] IEnvironmentClient clientEnv)
		{
			this.clientEnv = clientEnv;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (clientEnv != null)
			{
				clientEnv.OnMarriageProposalReceived(ProposerHeroStringId, TargetHeroStringId);
			}
		}

		[CanBeNull]
		private readonly IEnvironmentClient clientEnv;
	}
}
