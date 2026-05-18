using System;
using System.Linq;
using Coop.Game.Persistence;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Persistence.Settlement
{
	public class SettlementEntityClient : RailEntityClient<SettlementNetState>
	{
		public SettlementEntityClient([NotNull] IEnvironmentClient environment)
		{
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			if (Campaign.Current == null) return;
			this.InitInstance();
		}

		public override void PreUpdate()
		{
			if (this.settlement == null && Campaign.Current != null
				&& SyncStringId.IsValid(base.State.SettlementStringId))
			{
				this.InitInstance();
			}
		}

		private void InitInstance()
		{
			// Campaign.Current'dan Settlement entity'lerini oku - save dosyasından
			if (Campaign.Current == null)
			{
				SettlementEntityClient.Logger.Warn("[COOP] Client: Campaign.Current is null - cannot initialize Settlement.");
				return;
			}

			string sid = base.State.SettlementStringId;
			if (SyncStringId.IsPending(sid))
			{
				return;
			}
			if (!SyncStringId.IsValid(sid))
			{
				if (this.invalidSettlementLogId != sid)
				{
					SettlementEntityClient.Logger.Debug("[COOP] Client: Skipping Settlement with invalid StringId '{sid}' - not initializing.", SyncStringId.LogValue(sid));
					this.invalidSettlementLogId = sid;
				}
				return;
			}

			// Settlement'ı Campaign.Current'dan bul
			this.settlement = Campaign.Current.Settlements.FirstOrDefault(s => s.StringId == sid);

			if (this.settlement == null)
			{
				if (this.missingSettlementLogId != sid)
				{
					SettlementEntityClient.Logger.Warn("[COOP] Client: Settlement not found in Campaign.Current with StringId '{sid}'.", sid);
					this.missingSettlementLogId = sid;
				}
				return;
			}

			this.invalidSettlementLogId = null;
			this.missingSettlementLogId = null;
			SettlementEntityClient.Logger.Info("[COOP] Client: Settlement found with StringId '{sid}' from Campaign.Current.", sid);
			this.town = this.settlement.Town;
			this.village = this.settlement.Village;
			base.State.OnStateChanged += this.ApplySettlementState;
		}

		protected override void OnRemoved()
		{
			base.State.OnStateChanged -= this.ApplySettlementState;
			this.town = null;
			this.village = null;
			this.settlement = null;
		}

		private void ApplySettlementState()
		{
			bool flag = this.town != null;
			if (flag)
			{
				SettlementEntityClient.Logger.Trace<Tick, string>("[{tick}] Received settlement state for '{id}'.", base.Room.Tick, base.State.SettlementStringId);
				this.environment.TownProperties.SetTyped(this.town, new SettlementData
				{
					Prosperity = base.State.SyncState.Prosperity,
					Loyalty = base.State.SyncState.Loyalty
				});
				this.town.FoodStocks = base.State.SyncState.Food;
			}
			bool flag2 = this.village != null && base.State.SyncState.Hearth > 0f;
			if (flag2)
			{
				this.village.Hearth = base.State.SyncState.Hearth;
			}
			this.environment.OnRemoteSettlementStateChanged(base.State.SettlementStringId, base.State.OccupantHeroStringIds);
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;

		[CanBeNull]
		private TaleWorlds.CampaignSystem.Settlements.Settlement settlement;

		[CanBeNull]
		private Town town;

		[CanBeNull]
		private Village village;

		private string invalidSettlementLogId;

		private string missingSettlementLogId;
	}
}
