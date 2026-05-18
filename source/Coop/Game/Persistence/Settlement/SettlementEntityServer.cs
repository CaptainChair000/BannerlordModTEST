using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Persistence;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Persistence.Settlement
{
	public class SettlementEntityServer : RailEntityServer<SettlementNetState>
	{
		public SettlementEntityServer([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			this.Register();
		}

		protected override void OnRemoved()
		{
			this.Unregister();
		}

		private void Register()
		{
			bool flag = this.settlement != null;
			if (!flag)
			{
				// Campaign.Current'dan Settlement entity'lerini oku - save dosyasından
				if (Campaign.Current == null)
				{
					SettlementEntityServer.Logger.Warn("[COOP] Server: Campaign.Current is null - cannot initialize Settlement.");
					return;
				}

				string sid = base.State.SettlementStringId;
				if (!SyncStringId.IsValid(sid))
				{
					SettlementEntityServer.Logger.Debug("[COOP] Server: Skipping Settlement with invalid StringId '{sid}' - not initializing.", SyncStringId.LogValue(sid));
					return;
				}

				this.settlement = Campaign.Current.Settlements.FirstOrDefault((TaleWorlds.CampaignSystem.Settlements.Settlement s) => s.StringId == sid);
				bool flag2 = this.settlement == null;
				if (flag2)
				{
					SettlementEntityServer.Logger.Warn("[COOP] Server: Settlement not found in Campaign.Current with StringId '{sid}'.", sid);
				}
				else
				{
					SettlementEntityServer.Logger.Info("[COOP] Server: Settlement found with StringId '{sid}' from Campaign.Current.", sid);
					this.town = this.settlement.Town;
					this.village = this.settlement.Village;
					bool flag3 = this.town != null;
					if (flag3)
					{
						this.environment.TownProperties.SetSyncHandler(this.town, new Action<object>(this.ApplySettlementState));
					}
					// Sahiplik değişimini dinle
					CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, this.OnOwnerChanged);
				}
			}
		}

		private void Unregister()
		{
			bool flag = this.town != null;
			if (flag)
			{
				this.environment.TownProperties.RemoveSyncHandler(this.town);
				this.town = null;
			}
			CampaignEvents.OnSettlementOwnerChangedEvent.ClearListeners(this);
			this.village = null;
			this.settlement = null;
		}

		public void PollVillageState()
		{
			bool flag = this.village == null;
			if (!flag)
			{
				SettlementSyncState settlementSyncState = new SettlementSyncState
				{
					Hearth = this.village.Hearth,
					GarrisonCount = 0,
					Prosperity = 0f,
					Loyalty = 0f,
					Food = 0f
				};
				bool flag2 = !settlementSyncState.Equals(base.State.SyncState);
				if (flag2)
				{
					base.State.SyncState = settlementSyncState;
				}
			}
		}

		public void OnHeroEntered(string heroStringId)
		{
			this.occupants.Add(heroStringId);
			base.State.OccupantHeroStringIds = string.Join(";", this.occupants);
			SettlementEntityServer.Logger.Info<string, string, string>("[COOP] Settlement '{s}' — {h} entered. Occupants: {o}", base.State.SettlementStringId, heroStringId, base.State.OccupantHeroStringIds);
		}

		public void OnHeroLeft(string heroStringId)
		{
			this.occupants.Remove(heroStringId);
			base.State.OccupantHeroStringIds = string.Join(";", this.occupants);
			SettlementEntityServer.Logger.Info<string, string, string>("[COOP] Settlement '{s}' — {h} left. Occupants: {o}", base.State.SettlementStringId, heroStringId, base.State.OccupantHeroStringIds);
		}

		private void OnOwnerChanged(TaleWorlds.CampaignSystem.Settlements.Settlement settlement, bool openToClaim, TaleWorlds.CampaignSystem.Hero newOwner, TaleWorlds.CampaignSystem.Hero oldOwner, TaleWorlds.CampaignSystem.Hero capturer, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
		{
			if (this.settlement == null || settlement != this.settlement) return;
			string newOwnerClan = newOwner?.Clan?.StringId ?? "__none__";
			SettlementEntityServer.Logger.Info("[COOP] Settlement '{s}' owner changed: {old} → {new} (clan: {clan})",
				base.State.SettlementStringId,
				oldOwner?.StringId ?? "none",
				newOwner?.StringId ?? "none",
				newOwnerClan);
			// OccupantHeroStringIds'i güncelle — client ownership'i buradan okur
			base.State.OccupantHeroStringIds = newOwner != null ? newOwner.StringId : string.Empty;
		}

		private void ApplySettlementState(object val)
		{
			SettlementData settlementData = val as SettlementData;
			if (settlementData == null) return;
			SettlementSyncState next = new SettlementSyncState
			{
				Prosperity = settlementData.Prosperity,
				Loyalty = settlementData.Loyalty,
				Food = this.town != null ? this.town.FoodStocks : 0f,
				GarrisonCount = this.GetGarrisonCount(),
				Hearth = 0f
			};
			if (next.Equals(base.State.SyncState)) return; // değişmediyse sync etme
			base.State.SyncState = next;
			SettlementEntityServer.Logger.Trace<Tick, string>("[{tick}] Server updated settlement '{id}' state.", base.Room.Tick, base.State.SettlementStringId);
		}

		private int GetGarrisonCount()
		{
			bool flag = this.settlement == null;
			int num;
			if (flag)
			{
				num = 0;
			}
			else
			{
				foreach (MobileParty mobileParty in this.settlement.Parties)
				{
					bool flag2 = mobileParty.GarrisonPartyComponent != null;
					if (flag2)
					{
						return mobileParty.MemberRoster.TotalManCount;
					}
				}
				num = 0;
			}
			return num;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentServer environment;

		[CanBeNull]
		private TaleWorlds.CampaignSystem.Settlements.Settlement settlement;

		[CanBeNull]
		private Town town;

		[CanBeNull]
		private Village village;

		private readonly HashSet<string> occupants = new HashSet<string>();
	}
}
