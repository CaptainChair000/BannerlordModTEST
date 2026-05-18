using System;
using Coop.Game.Persistence.World;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Ghost
{
	internal static class RemotePlayerMirror
	{
		public static void Register(Hero hero, MobileParty party, string label)
		{
			if (hero == null || party == null)
			{
				Logger.Warn("[COOP] Remote mirror skipped for {label}: hero or party is null.", label);
				return;
			}

			try
			{
				CoopGameState state = CoopClient.Instance?.GameState;
				if (state != null)
				{
					state.SetRemotePlayerParty(hero, party);
				}

				ClientHeroData.RefreshPartyIdentity(party, hero);
				PreventIndependentAi(party);
				EnsureVisible(party, false);
				ClientHeroData.ApplyStartingResources(hero, party);
				Logger.Info("[COOP] Remote mirror registered: {label}, hero={hero}, party={party}.", label, hero.StringId, party.Name);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Remote mirror registration failed for {label}.", label);
			}
		}

		public static void EnsureVisible(MobileParty party)
		{
			EnsureVisible(party, false);
		}

		public static void EnsureVisible(MobileParty party, bool holdPosition)
		{
			if (party == null)
			{
				return;
			}

			try
			{
				party.IsActive = true;
				PreventIndependentAi(party);
				if (holdPosition && !IsLocalPlayerParty(party))
				{
					party.SetMoveModeHold();
				}
				CampaignVec2 reference = MobileParty.MainParty != null ? MobileParty.MainParty.Position : party.Position;
				party.Party?.UpdateVisibilityAndInspected(reference, 1000f);
				party.IsVisible = true;
				party.Party?.SetVisualAsDirty();
				if (party.Party != null)
				{
					party.Party.OnVisibilityChanged(true);
					CampaignEventDispatcher.Instance.OnMapInteractableCreated(party.Party);
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Remote mirror visibility refresh failed.");
			}
		}

		public static void RefreshRegisteredMirrors(bool holdPosition)
		{
			try
			{
				CoopGameState state = CoopClient.Instance?.GameState;
				if (state == null)
				{
					return;
				}
				foreach (MobileParty party in state.RemotePlayerParties)
				{
					EnsureVisible(party, holdPosition);
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Remote mirror refresh failed.");
			}
		}

		public static void PreventIndependentAi(MobileParty party)
		{
			if (party == null)
			{
				return;
			}

			try
			{
				party.Ai?.SetDoNotMakeNewDecisions(true);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Remote mirror AI decision lock failed.");
			}
		}

		private static bool IsLocalPlayerParty(MobileParty party)
		{
			if (party == null)
			{
				return false;
			}
			CoopGameState state = CoopClient.Instance?.GameState;
			return party == MobileParty.MainParty || (state != null && state.IsPlayerControlledParty(party));
		}

		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();
	}
}
