using System;
using System.ComponentModel;
using Coop.Game;
using Coop.Sync;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Persistence.World
{
	public class WorldEntityClient : RailEntityClient<WorldState>
	{
		public WorldEntityClient(IEnvironmentClient environment)
		{
			if (environment == null)
			{
				throw new ArgumentNullException("environment");
			}
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			base.State.PropertyChanged += this.State_PropertyChanged;
			this.ApplyServerTimeControlMode();
		}

		public override void PreUpdate()
		{
			this.ApplyServerTimeControlMode();
		}

		private void State_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == "TimeControlMode")
			{
				WorldEntityClient.Logger.Trace("[COOP] Received host time control mode '{mode}'.", base.State.TimeControlMode);
				this.ApplyServerTimeControlMode();
			}
		}

		private void ApplyServerTimeControlMode()
		{
			Campaign campaign = this.environment.GetCurrentCampaign();
			if (campaign == null)
			{
				return;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}

			CampaignTimeControlMode mode = CoopRuntimeGuards.NormalizeNoPause(base.State.TimeControlMode);
			if (campaign.TimeControlMode != mode)
			{
				this.environment.TimeControlMode.SetTyped(campaign, mode);
			}
			CoopRuntimeGuards.ForceNoPause(campaign);
		}

		protected override void OnRemoved()
		{
			base.State.PropertyChanged -= this.State_PropertyChanged;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;
	}
}
