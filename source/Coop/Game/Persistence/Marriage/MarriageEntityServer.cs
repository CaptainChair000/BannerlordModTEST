using System;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Persistence.Marriage
{
	public class MarriageEntityServer : RailEntityServer<MarriageNetState>
	{
		public MarriageEntityServer([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			Logger.Info<EntityId, string, string>("MarriageEntity {id} added: {proposer} → {target}", base.Id, base.State.ProposerHeroStringId, base.State.TargetHeroStringId);
		}

		protected override void OnRemoved()
		{
			Logger.Info<EntityId>("MarriageEntity {id} removed.", base.Id);
		}

		public void OnMarriageAccepted()
		{
			base.State.IsAccepted = true;
			Logger.Info<EntityId>("Marriage {id} accepted.", base.Id);
		}

		public void OnMarriageCompleted()
		{
			base.State.IsCompleted = true;
			Logger.Info<EntityId>("Marriage {id} completed.", base.Id);
		}

		public void OnMarriageDivorced()
		{
			base.State.IsDivorced = true;
			Logger.Info<EntityId>("Marriage {id} divorced.", base.Id);
		}

		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentServer environment;
	}
}
