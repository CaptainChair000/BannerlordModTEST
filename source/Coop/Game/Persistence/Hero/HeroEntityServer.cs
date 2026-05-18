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
	public class HeroEntityServer : RailEntityServer<HeroNetState>
	{
		public HeroEntityServer([NotNull] IEnvironmentServer environment)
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
				// Campaign.Current'dan Hero entity'lerini oku - save dosyasından
				if (Campaign.Current == null)
				{
					HeroEntityServer.Logger.Warn("[COOP] Server: Campaign.Current is null - cannot initialize Hero.");
					return;
				}

				string heroId = base.State.HeroStringId;
				if (!SyncStringId.IsValid(heroId))
				{
					HeroEntityServer.Logger.Debug("[COOP] Server: Skipping Hero with invalid StringId '{hid}' - not initializing.", SyncStringId.LogValue(heroId));
					return;
				}

				// Hero'yu Hero.AllAliveHeroes'dan bul
				this.instance = MBHero.AllAliveHeroes.FirstOrDefault(h => h.StringId == heroId);

				if (this.instance == null)
				{
					HeroEntityServer.Logger.Warn("[COOP] Server: Hero not found in Hero.AllAliveHeroes with StringId '{hid}'.", heroId);
				}
				else
				{
					HeroEntityServer.Logger.Info("[COOP] Server: Hero found with StringId '{hid}' from Hero.AllAliveHeroes.", heroId);
					ClientHeroData.SetHeroHitPoints(this.instance, ClientHeroData.GetFullHitPoints(this.instance));
					base.State.HeroSyncState = new HeroSyncState
					{
						Gold = this.instance.Gold,
						Health = this.instance.HitPoints,
						CharacterState = this.instance.HeroState
					};
					this.environment.HeroProperties.SetSyncHandler(this.instance, new Action<object>(this.ApplyHeroState));
				}
			}
		}

		private void Unregister()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.environment.HeroProperties.RemoveSyncHandler(this.instance);
				this.instance = null;
			}
		}

		private void ApplyHeroState(object val)
		{
			HeroData heroData = val as HeroData;
			bool flag = heroData != null;
			if (flag)
			{
				base.State.HeroSyncState.Gold = heroData.Gold;
				base.State.HeroSyncState.Health = heroData.Health;
				base.State.HeroSyncState.CharacterState = heroData.HeroState;
				HeroEntityServer.Logger.Trace<Tick, string>("[{tick}] Server updated hero {id} state.", base.Room.Tick, base.State.HeroStringId);
			}
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentServer environment;

		[CanBeNull]
		private MBHero instance;
	}
}
