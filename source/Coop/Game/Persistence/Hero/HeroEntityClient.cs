using System;
using System.Linq;
using Coop.Game.Persistence;
using Coop.Game.Persistence.World;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using MBHero = TaleWorlds.CampaignSystem.Hero;

namespace Coop.Game.Persistence.Hero
{
	public class HeroEntityClient : RailEntityClient<HeroNetState>
	{
		public HeroEntityClient([NotNull] IEnvironmentClient environment)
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
				&& SyncStringId.IsValid(base.State.HeroStringId))
			{
				this.InitInstance();
			}
		}

		private void InitInstance()
		{
			// Campaign.Current'dan Hero entity'lerini oku - save dosyasından
			if (Campaign.Current == null)
			{
				HeroEntityClient.Logger.Warn("[COOP] Client: Campaign.Current is null - cannot initialize Hero.");
				return;
			}

			string heroId = base.State.HeroStringId;
			if (SyncStringId.IsPending(heroId))
			{
				return;
			}
			if (!SyncStringId.IsValid(heroId))
			{
				if (this.invalidHeroLogId != heroId)
				{
					HeroEntityClient.Logger.Debug("[COOP] Client: Skipping Hero with invalid StringId '{hid}' - not initializing.", SyncStringId.LogValue(heroId));
					this.invalidHeroLogId = heroId;
				}
				return;
			}

			// Hero'yu Hero.AllAliveHeroes'dan bul
			this.instance = MBHero.AllAliveHeroes.FirstOrDefault(h => h.StringId == heroId);

			if (this.instance == null)
			{
				if (this.missingHeroLogId != heroId)
				{
					HeroEntityClient.Logger.Warn("[COOP] Client: Hero not found in Hero.AllAliveHeroes with StringId '{hid}'.", heroId);
					this.missingHeroLogId = heroId;
				}
			}
			else
			{
				this.invalidHeroLogId = null;
				this.missingHeroLogId = null;
				HeroEntityClient.Logger.Info("[COOP] Client: Hero found with StringId '{hid}' from Hero.AllAliveHeroes.", heroId);
				this.environment.HeroProperties.SetSyncHandler(this.instance, new Action<object>(this.RequestHeroStateChange));
				base.State.OnHeroStateChanged += this.ApplyHeroState;
			}
		}

		protected override void OnRemoved()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.environment.HeroProperties.RemoveSyncHandler(this.instance);
			}
			base.State.OnHeroStateChanged -= this.ApplyHeroState;
		}

		private void RequestHeroStateChange(object val)
		{
			HeroData data = val as HeroData;
			bool flag = data != null;
			if (flag && !this.isApplyingRemoteChange)
			{
				base.Room.RaiseEvent<EventHeroStateChanged>(delegate(EventHeroStateChanged e)
				{
					e.EntityId = this.Id;
					e.HeroSyncState = new HeroSyncState
					{
						Gold = data.Gold,
						Health = data.Health,
						CharacterState = data.HeroState
					};
				}, 3);
			}
		}

		private void ApplyHeroState()
		{
			bool flag = this.instance == null;
			if (!flag)
			{
				HeroEntityClient.Logger.Trace<Tick, string>("[{tick}] Received hero state for hero {id}.", base.Room.Tick, base.State.HeroStringId);
				this.isApplyingRemoteChange = true;
				try
				{
					this.environment.HeroProperties.SetTyped(this.instance, new HeroData
					{
						Gold = base.State.HeroSyncState.Gold,
						Health = base.State.HeroSyncState.Health,
						HeroState = base.State.HeroSyncState.CharacterState
					});
					ClientHeroData.EnsureHeroInParty(this.instance, this.instance.PartyBelongedTo, false);
				}
				finally
				{
					this.isApplyingRemoteChange = false;
				}
			}
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;

		[CanBeNull]
		private MBHero instance;

		private bool isApplyingRemoteChange;

		private string invalidHeroLogId;

		private string missingHeroLogId;
	}
}
