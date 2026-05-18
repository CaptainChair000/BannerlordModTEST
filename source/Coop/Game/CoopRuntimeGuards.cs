using System;
using System.Collections.Generic;
using Coop.Game.Ghost;
using Coop.Network;
using Coop.Game.Persistence.World;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.MountAndBlade;

namespace Coop.Game
{
	internal static class CoopRuntimeGuards
	{
		public static void Update(TimeSpan frameTime)
		{
			Campaign campaign = Campaign.Current;
			if (campaign == null || !IsCoopRuntimeActive())
			{
				return;
			}

			elapsed += frameTime;
			if (ShouldForceConnectionPause())
			{
				ForceConnectionPause(campaign);
				EnsureStartingStateOnInterval();
				return;
			}

			ForceNoPause(campaign);
			if (!startingStateGuardStarted)
			{
				startingStateGuardStarted = true;
				startingStateGuardUntil = elapsed + TimeSpan.FromSeconds(600.0);
			}
			if (elapsed > startingStateGuardUntil)
			{
				PublishWorldSnapshot();
				return;
			}
			PublishWorldSnapshot();
			EnsureStartingStateOnInterval();
		}

		public static bool IsCoopRuntimeActive()
		{
			try
			{
				CoopClient client = CoopClient.Instance;
				return Coop.IsServer || Coop.IsClient || (client != null && client.IsClientRole);
			}
			catch
			{
				return false;
			}
		}

		public static CampaignTimeControlMode NormalizeNoPause(CampaignTimeControlMode mode)
		{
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

		public static bool ShouldForceConnectionPause()
		{
			try
			{
				CoopClient client = CoopClient.Instance;
				if (client != null && client.IsClientRole && !Coop.IsServer && !client.ClientGameplayReady)
				{
					return true;
				}
				return Coop.IsServer
					&& CoopServer.Instance != null
					&& CoopServer.Instance.HasPendingOrUnreadyConnections;
			}
			catch
			{
				return false;
			}
		}

		public static void ForceConnectionPause(Campaign campaign)
		{
			if (campaign == null)
			{
				return;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}
			if (campaign.TimeControlMode != CampaignTimeControlMode.Stop)
			{
				campaign.TimeControlMode = CampaignTimeControlMode.Stop;
				Logger.Info("[COOP] Runtime guard paused host time while a client is joining.");
			}
			RemotePlayerMirror.RefreshRegisteredMirrors(true);
		}

		public static void ForceNoPause(Campaign campaign)
		{
			if (campaign == null)
			{
				return;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}

			CampaignTimeControlMode mode = NormalizeNoPause(campaign.TimeControlMode);
			if (campaign.TimeControlMode != mode)
			{
				campaign.TimeControlMode = mode;
				Logger.Info<CampaignTimeControlMode>("[COOP] Runtime guard forced non-pausing time mode: {mode}.", mode);
			}
		}

		private static void EnsureStartingState()
		{
			try
			{
				HashSet<MobileParty> seenParties = new HashSet<MobileParty>();
				MobileParty mainParty = MobileParty.MainParty;
				Apply(mainParty != null ? mainParty.LeaderHero : Hero.MainHero, mainParty, seenParties);
				if (Hero.MainHero != null && (mainParty == null || Hero.MainHero.PartyBelongedTo != mainParty))
				{
					Apply(Hero.MainHero, Hero.MainHero.PartyBelongedTo, seenParties);
				}

				CoopGameState state = CoopClient.Instance.GameState;
				if (state == null)
				{
					return;
				}

				Apply(state.SecondPlayerHero, state.SecondPlayerParty, seenParties);
				foreach (MobileParty party in state.PlayerControlledParties)
				{
					Apply(party != null ? party.LeaderHero : null, party, seenParties);
				}
				RemotePlayerMirror.RefreshRegisteredMirrors(ShouldForceConnectionPause());
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Runtime guard failed while ensuring starting state.");
			}
		}

		private static void Apply(Hero hero, MobileParty party, HashSet<MobileParty> seenParties)
		{
			if (party == null && hero != null)
			{
				party = hero.PartyBelongedTo;
			}
			if (hero == null && party != null)
			{
				hero = party.LeaderHero;
			}
			if (party != null && !seenParties.Add(party))
			{
				return;
			}

			ClientHeroData.ApplyStartingResources(hero, party, false, false);
			if (party != null)
			{
				party.IsActive = true;
				party.IsVisible = true;
				party.Party?.SetVisualAsDirty();
				if (party.Party != null)
				{
					party.Party.OnVisibilityChanged(true);
					CampaignEventDispatcher.Instance.OnMapInteractableCreated(party.Party);
				}
			}
		}

		private static void PublishWorldSnapshot()
		{
			if (!Coop.IsServer || CoopServer.Instance.Current == null || elapsed < nextWorldSnapshotAt)
			{
				return;
			}
			if (CoopServer.Instance.HasPendingOrUnreadyConnections)
			{
				return;
			}

			nextWorldSnapshotAt = elapsed + TimeSpan.FromSeconds(0.5);
			try
			{
				byte[] payload = WorldSnapshot.Serialize();
				CoopServer.Instance.Current.SendToAll(new Packet(Protocol.EPacket.Sync, payload));
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Failed to publish world snapshot.");
			}
		}

		private static void EnsureStartingStateOnInterval()
		{
			if (elapsed < nextStartingStateCheck)
			{
				return;
			}

			nextStartingStateCheck = elapsed + TimeSpan.FromSeconds(0.5);
			EnsureStartingState();
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private static TimeSpan elapsed;

		private static TimeSpan nextStartingStateCheck;

		private static TimeSpan startingStateGuardUntil;

		private static bool startingStateGuardStarted;

		private static TimeSpan nextWorldSnapshotAt;
	}
}
