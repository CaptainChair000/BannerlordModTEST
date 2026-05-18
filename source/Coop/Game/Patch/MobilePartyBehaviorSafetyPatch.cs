using System;
using HarmonyLib;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game.Patch
{
	[HarmonyPatch(typeof(MobileParty), "RecalculateShortTermBehavior")]
	public static class MobilePartyBehaviorSafetyPatch
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[ThreadStatic]
		private static bool IsRecovering;

		[HarmonyPrefix]
		private static bool Prefix(MobileParty __instance)
		{
			if (IsRecovering || !IsCoopRuntimeActive() || __instance == null)
			{
				return true;
			}

			string reason;
			if (!TryGetInvalidBehaviorReason(__instance, out reason))
			{
				return true;
			}
			if (IsLocalPlayerParty(__instance))
			{
				return RepairLocalPlayerTarget(__instance, reason);
			}

			try
			{
				IsRecovering = true;
				Logger.Warn("[COOP] RecalculateShortTermBehavior guarded for party '{party}': {reason}. Resetting to Hold.",
					__instance.Name?.ToString() ?? __instance.StringId ?? "unknown",
					reason);
				__instance.SetMoveModeHold();
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Failed to reset invalid MobileParty behavior.");
			}
			finally
			{
				IsRecovering = false;
			}

			return false;
		}

		private static bool RepairLocalPlayerTarget(MobileParty party, string reason)
		{
			try
			{
				IsRecovering = true;
				if (party.TargetSettlement != null)
				{
					party.SetMoveGoToPoint(party.IsTargetingPort ? party.TargetSettlement.PortPosition : party.TargetSettlement.GatePosition, party.NavigationCapability);
					Logger.Warn("[COOP] Local player party '{party}' had invalid settlement behavior ({reason}); continuing toward settlement position.",
						party.Name?.ToString() ?? party.StringId ?? "unknown",
						reason);
					return false;
				}
				if (party.TargetParty != null)
				{
					party.SetMoveGoToPoint(party.TargetParty.Position, party.NavigationCapability);
					Logger.Warn("[COOP] Local player party '{party}' had invalid target party behavior ({reason}); continuing toward target position.",
						party.Name?.ToString() ?? party.StringId ?? "unknown",
						reason);
					return false;
				}
				party.SetMoveModeHold();
				Logger.Warn("[COOP] Local player party '{party}' had invalid behavior ({reason}); no fallback target exists, holding.",
					party.Name?.ToString() ?? party.StringId ?? "unknown",
					reason);
				return false;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Failed to repair invalid local MobileParty behavior.");
				try
				{
					party.SetMoveModeHold();
				}
				catch
				{
				}
				return false;
			}
			finally
			{
				IsRecovering = false;
			}
		}

		private static bool TryGetInvalidBehaviorReason(MobileParty party, out string reason)
		{
			reason = null;
			AiBehavior behavior = party.DefaultBehavior;

			if ((behavior == AiBehavior.RaidSettlement
				|| behavior == AiBehavior.BesiegeSettlement
				|| behavior == AiBehavior.GoToSettlement
				|| behavior == AiBehavior.DefendSettlement)
				&& (party.TargetSettlement == null || party.TargetSettlement.Party == null))
			{
				reason = behavior + " has no valid TargetSettlement.Party";
				return true;
			}

			if ((behavior == AiBehavior.EngageParty || behavior == AiBehavior.EscortParty)
				&& (party.TargetParty == null || party.TargetParty.Party == null))
			{
				reason = behavior + " has no valid TargetParty.Party";
				return true;
			}

			return false;
		}

		private static bool IsLocalPlayerParty(MobileParty party)
		{
			try
			{
				return party != null
					&& (party == MobileParty.MainParty
						|| party == Campaign.Current?.MainParty
						|| (party.LeaderHero != null && party.LeaderHero == Hero.MainHero));
			}
			catch
			{
				return false;
			}
		}

		private static bool IsCoopRuntimeActive()
		{
			try
			{
				return Campaign.Current != null
					&& (CoopServer.Instance?.Current != null || CoopClient.Instance?.Connected == true || CoopClient.Instance?.IsClientRole == true);
			}
			catch
			{
				return false;
			}
		}
	}
}
