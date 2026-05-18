using System;
using NLog;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Persistence.World
{
	public class WorldEntityServer : RailEntityServer<WorldState>
	{
		public WorldEntityServer(IEnvironmentServer environment)
		{
			if (environment == null)
			{
				throw new ArgumentNullException("environment");
			}
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			this.SyncFromCampaign(true);
		}

		public override void PreUpdate()
		{
			this.SyncFromCampaign(false);
		}

		private void SyncFromCampaign(bool force)
		{
			Campaign campaign = this.environment.GetCurrentCampaign();
			if (campaign == null)
			{
				return;
			}

			CampaignTimeControlMode mode = this.NormalizeTimeControlMode(campaign.TimeControlMode);
			if (campaign.TimeControlMode != mode)
			{
				campaign.TimeControlMode = mode;
			}
			if (force || base.State.TimeControlMode != mode)
			{
				base.State.TimeControlMode = mode;
				WorldEntityServer.Logger.Trace("[COOP] Server published time control mode: {mode}.", mode);
			}

			if (this.environment.GetConnectedPlayerCount() > 0 && (!this.hasBroadcastTimeControlMode || this.lastBroadcastTimeControlMode != mode || force))
			{
				this.BroadcastTimeControl(mode);
			}
		}

		private void BroadcastTimeControl(CampaignTimeControlMode mode)
		{
			try
			{
				base.Room.BroadcastEvent<EventTimeControl>(delegate(EventTimeControl e)
				{
					e.EntityId = base.Id;
					e.RequestedTimeControlMode = mode;
				}, 3);
				this.lastBroadcastTimeControlMode = mode;
				this.hasBroadcastTimeControlMode = true;
				WorldEntityServer.Logger.Info<CampaignTimeControlMode>("[COOP] Broadcast host time control mode: {mode}.", mode);
			}
			catch (Exception ex)
			{
				WorldEntityServer.Logger.Warn(ex, "[COOP] Failed to broadcast host time control mode.");
			}
		}

		private CampaignTimeControlMode NormalizeTimeControlMode(CampaignTimeControlMode mode)
		{
			if (CoopRuntimeGuards.ShouldForceConnectionPause())
			{
				return CampaignTimeControlMode.Stop;
			}

			if (this.environment.GetConnectedPlayerCount() <= 0)
			{
				return mode;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}

			switch (mode)
			{
				case CampaignTimeControlMode.Stop:
				case CampaignTimeControlMode.StoppablePlay:
					return CampaignTimeControlMode.UnstoppablePlay;
				case CampaignTimeControlMode.FastForwardStop:
				case CampaignTimeControlMode.StoppableFastForward:
					return CampaignTimeControlMode.UnstoppableFastForward;
				default:
					return mode;
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly IEnvironmentServer environment;

		private CampaignTimeControlMode lastBroadcastTimeControlMode;

		private bool hasBroadcastTimeControlMode;
	}
}
