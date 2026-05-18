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
	public class KingdomDiplomacyEntityServer : RailEntityServer<KingdomDiplomacyNetState>
	{
		public KingdomDiplomacyEntityServer([NotNull] IEnvironmentServer environment)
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
			bool flag = this.instance != null;
			if (!flag)
			{
				// Campaign.Current'dan StanceLink entity'lerini oku - save dosyasından
				if (Campaign.Current == null)
				{
					KingdomDiplomacyEntityServer.Logger.Warn("[COOP] Server: Campaign.Current is null - cannot initialize StanceLink.");
					return;
				}

				// Faction1 ve Faction2 StringId'leri geçerli mi kontrol et
				string f1Id = base.State.Faction1StringId;
				string f2Id = base.State.Faction2StringId;
				if (!SyncStringId.IsValid(f1Id) || !SyncStringId.IsValid(f2Id))
				{
					KingdomDiplomacyEntityServer.Logger.Debug("[COOP] Server: Skipping StanceLink with invalid StringId '{f1}'/'{f2}' - not initializing.", SyncStringId.LogValue(f1Id), SyncStringId.LogValue(f2Id));
					return;
				}

				// Faction'ları Campaign.Current'dan bul
				IFaction faction1 = Campaign.Current.Factions.FirstOrDefault(f => f.StringId == f1Id);
				IFaction faction2 = Campaign.Current.Factions.FirstOrDefault(f => f.StringId == f2Id);

				if (faction1 == null || faction2 == null)
				{
					KingdomDiplomacyEntityServer.Logger.Warn("[COOP] Server: Faction not found in Campaign.Current - f1={f1found}, f2={f2found}", faction1 != null, faction2 != null);
					return;
				}

				// StanceLink'i FactionHelper.GetStances ile bul
				IEnumerable<StanceLink> stances = FactionHelper.GetStances(faction1);
				this.instance = stances.FirstOrDefault(s => s.Faction1 == faction1 && s.Faction2 == faction2) ??
							  stances.FirstOrDefault(s => s.Faction1 == faction2 && s.Faction2 == faction1);

				if (this.instance == null)
				{
					KingdomDiplomacyEntityServer.Logger.Warn("[COOP] Server: StanceLink not found for factions '{f1}'/'{f2}' in Campaign.Current.", f1Id, f2Id);
					return;
				}

				KingdomDiplomacyEntityServer.Logger.Info("[COOP] Server: StanceLink found for factions '{f1}'/'{f2}' from Campaign.Current.", f1Id, f2Id);
				this.environment.DiplomacyStance.SetSyncHandler(this.instance, new Action<object>(this.ApplyStance));
			}
		}

		private void Unregister()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.environment.DiplomacyStance.RemoveSyncHandler(this.instance);
				this.instance = null;
			}
		}

		private void ApplyStance(object val)
		{
			if (val != null)
			{
				int stanceValue = Convert.ToInt32(val);
				base.State.StanceState.StanceValue = stanceValue;
				KingdomDiplomacyEntityServer.Logger.Trace<Tick, int>("[{tick}] Server updated diplomacy stance (StanceValue={s}).", base.Room.Tick, stanceValue);
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentServer environment;

		[CanBeNull]
		private StanceLink instance;
	}
}
