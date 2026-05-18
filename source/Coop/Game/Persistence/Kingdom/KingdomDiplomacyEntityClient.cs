using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Persistence;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using Helpers;

namespace Coop.Game.Persistence.Kingdom
{
	public class KingdomDiplomacyEntityClient : RailEntityClient<KingdomDiplomacyNetState>
	{
		public KingdomDiplomacyEntityClient([NotNull] IEnvironmentClient environment)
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
			if (this.instance == null && Campaign.Current != null
				&& SyncStringId.IsValid(base.State.Faction1StringId)
				&& SyncStringId.IsValid(base.State.Faction2StringId))
			{
				this.InitInstance();
			}
		}

		private void InitInstance()
		{
			// Campaign.Current'dan StanceLink entity'lerini oku - save dosyasından
			if (Campaign.Current == null)
			{
				KingdomDiplomacyEntityClient.Logger.Warn("[COOP] Client: Campaign.Current is null - cannot initialize StanceLink.");
				return;
			}

			// Faction1 ve Faction2 StringId'leri geçerli mi kontrol et
			string f1Id = base.State.Faction1StringId;
			string f2Id = base.State.Faction2StringId;
			if (SyncStringId.IsPending(f1Id) || SyncStringId.IsPending(f2Id))
			{
				return;
			}
			if (!SyncStringId.IsValid(f1Id) || !SyncStringId.IsValid(f2Id))
			{
				string invalidKey = (f1Id ?? string.Empty) + "|" + (f2Id ?? string.Empty);
				if (this.invalidStanceLogKey != invalidKey)
				{
					KingdomDiplomacyEntityClient.Logger.Debug("[COOP] Client: Skipping StanceLink with invalid StringId '{f1}'/'{f2}' - not initializing.", SyncStringId.LogValue(f1Id), SyncStringId.LogValue(f2Id));
					this.invalidStanceLogKey = invalidKey;
				}
				return;
			}

			// Faction'ları Campaign.Current'dan bul
			IFaction faction1 = Campaign.Current.Factions.FirstOrDefault(f => f.StringId == f1Id);
			IFaction faction2 = Campaign.Current.Factions.FirstOrDefault(f => f.StringId == f2Id);

			if (faction1 == null || faction2 == null)
			{
				string missingFactionKey = f1Id + "|" + f2Id;
				if (this.missingFactionLogKey != missingFactionKey)
				{
					KingdomDiplomacyEntityClient.Logger.Warn("[COOP] Client: Faction not found in Campaign.Current - f1={f1found}, f2={f2found}", faction1 != null, faction2 != null);
					this.missingFactionLogKey = missingFactionKey;
				}
				return;
			}

			// StanceLink'i FactionHelper.GetStances ile bul
			IEnumerable<StanceLink> stances = FactionHelper.GetStances(faction1);
			this.instance = stances.FirstOrDefault(s => s.Faction1 == faction1 && s.Faction2 == faction2) ??
							  stances.FirstOrDefault(s => s.Faction1 == faction2 && s.Faction2 == faction1);

			if (this.instance == null)
			{
				string missingStanceKey = f1Id + "|" + f2Id;
				if (this.missingStanceLogKey != missingStanceKey)
				{
					KingdomDiplomacyEntityClient.Logger.Warn("[COOP] Client: StanceLink not found for factions '{f1}'/'{f2}' in Campaign.Current.", f1Id, f2Id);
					this.missingStanceLogKey = missingStanceKey;
				}
				return;
			}

			this.invalidStanceLogKey = null;
			this.missingFactionLogKey = null;
			this.missingStanceLogKey = null;
			KingdomDiplomacyEntityClient.Logger.Info("[COOP] Client: StanceLink found for factions '{f1}'/'{f2}' from Campaign.Current.", f1Id, f2Id);
			this.environment.DiplomacyStance.SetSyncHandler(this.instance, new Action<object>(this.RequestStanceChange));
			base.State.OnStanceChanged += this.ApplyStance;
		}

		protected override void OnRemoved()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.environment.DiplomacyStance.RemoveSyncHandler(this.instance);
			}
			base.State.OnStanceChanged -= this.ApplyStance;
		}

		private void RequestStanceChange(object val)
		{
			if (val != null && !this.isApplyingRemoteChange)
			{
				int stanceValue = Convert.ToInt32(val);
				if (global::Coop.Game.CoopClient.Instance.IsClientRole && !global::Coop.Game.Coop.IsServer && !global::Coop.Game.GameEnvironmentClient.IsApplyingWorldActionNotification)
				{
					this.environment.RaiseWorldAction(
						stanceValue == 1 ? "declare_war" : "make_peace",
						TaleWorlds.CampaignSystem.Hero.MainHero != null ? TaleWorlds.CampaignSystem.Hero.MainHero.StringId : string.Empty,
						base.State.Faction1StringId,
						base.State.Faction2StringId,
						0,
						0,
						string.Empty);
					return;
				}
				base.Room.RaiseEvent<EventDiplomacyChanged>(delegate(EventDiplomacyChanged e)
				{
					e.EntityId = this.Id;
					e.StanceState = new KingdomStanceState
					{
						StanceValue = stanceValue
					};
				}, 3);
			}
		}

		private void ApplyStance()
		{
			bool flag = this.instance == null;
			if (!flag)
			{
				KingdomDiplomacyEntityClient.Logger.Trace<Tick, bool>("[{tick}] Received diplomacy change (IsAtWar={war}).", base.Room.Tick, base.State.StanceState.IsAtWar);
				this.isApplyingRemoteChange = true;
				try
				{
					this.environment.DiplomacyStance.SetTyped(this.instance, base.State.StanceState.StanceValue);
				}
				finally
				{
					this.isApplyingRemoteChange = false;
				}
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;

		[CanBeNull]
		private StanceLink instance;

		private bool isApplyingRemoteChange;

		private string invalidStanceLogKey;

		private string missingFactionLogKey;

		private string missingStanceLogKey;
	}
}
