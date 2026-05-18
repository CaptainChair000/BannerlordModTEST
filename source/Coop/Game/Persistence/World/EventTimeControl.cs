using System;
using Coop.Game;
using Coop.Sync;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using RailgunNet.Util;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Persistence.World
{
	public class EventTimeControl : RailEvent
	{
		public EventTimeControl()
		{
		}

		public EventTimeControl(IEnvironmentClient environment)
		{
			this.clientEnvironment = environment;
		}

		public CampaignTimeControlMode RequestedTimeControlMode
		{
			get
			{
				return (CampaignTimeControlMode)this.requestedTimeControlMode;
			}
			set
			{
				this.requestedTimeControlMode = (byte)value;
			}
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (this.clientEnvironment != null)
			{
				this.ApplyOnClient();
				return;
			}

			WorldEntityServer worldEntityServer;
			bool flag = base.TryFind<WorldEntityServer>(this.EntityId, out worldEntityServer, null);
			if (flag)
			{
				EventTimeControl.Logger.Debug<RailController, CampaignTimeControlMode>("Ignoring client time control request from {sender} to {request}; host is authoritative.", sender, this.RequestedTimeControlMode);
			}
			else
			{
				EventTimeControl.Logger.Warn<EntityId>("World entity {id} not found.", this.EntityId);
			}
		}

		private void ApplyOnClient()
		{
			Campaign campaign = this.clientEnvironment.GetCurrentCampaign();
			if (campaign == null)
			{
				EventTimeControl.Logger.Warn("Cannot apply host time control; campaign is not ready.");
				return;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}

			CampaignTimeControlMode mode = CoopRuntimeGuards.NormalizeNoPause(this.RequestedTimeControlMode);
			if (campaign.TimeControlMode != mode)
			{
				this.clientEnvironment.TimeControlMode.SetTyped(campaign, mode);
			}
			CoopRuntimeGuards.ForceNoPause(campaign);
			EventTimeControl.Logger.Info<CampaignTimeControlMode>("[COOP] Applied host time control event: {mode}.", mode);
		}

		[EventData]
		public EntityId EntityId { get; set; }

		[EventData]
		private byte requestedTimeControlMode { get; set; }

		private readonly IEnvironmentClient clientEnvironment;

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
