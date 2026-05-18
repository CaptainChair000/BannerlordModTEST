using System;
using Coop.Sync;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Patch
{
	// Token: 0x020000DA RID: 218
	[Patch]
	public static class TimeControl
	{
		// Token: 0x170000E3 RID: 227
		// (get) Token: 0x0600047A RID: 1146 RVA: 0x0000E6A6 File Offset: 0x0000C8A6
		public static SyncField<Campaign, CampaignTimeControlMode> TimeControlMode { get; } = new SyncField<Campaign, CampaignTimeControlMode>(Utils.TryField(typeof(Campaign), "_timeControlMode", "TimeControlMode"));

		// Token: 0x0600047B RID: 1147 RVA: 0x0000E6AD File Offset: 0x0000C8AD
		[SyncWatch(typeof(Campaign), "TimeControlMode", MethodType.Setter)]
		private static void Patch_TimeControlMode(Campaign __instance)
		{
			// Time is host-authoritative. Watching this setter caused host changes to be
			// buffered and reverted before the server could publish them.
		}

		[HarmonyPatch(typeof(Campaign), "set_TimeControlMode")]
		[HarmonyPrefix]
		private static void Prefix_SetTimeControlMode(ref CampaignTimeControlMode value)
		{
			if (!CoopRuntimeGuards.IsCoopRuntimeActive())
			{
				return;
			}

			if (BannerlordConfig.StopGameOnFocusLost)
			{
				BannerlordConfig.StopGameOnFocusLost = false;
			}
			if (CoopRuntimeGuards.ShouldForceConnectionPause())
			{
				value = CampaignTimeControlMode.Stop;
				return;
			}
			value = CoopRuntimeGuards.NormalizeNoPause(value);
		}

		[HarmonyPatch(typeof(Campaign), "set_TimeControlMode")]
		[HarmonyPostfix]
		private static void Postfix_SetTimeControlMode(Campaign __instance)
		{
			if (!Coop.IsServer || __instance == null || !CoopRuntimeGuards.IsCoopRuntimeActive() || CoopRuntimeGuards.ShouldForceConnectionPause())
			{
				return;
			}

			CoopServer.Instance.BroadcastHostTimeControl(CoopRuntimeGuards.NormalizeNoPause(__instance.TimeControlMode));
		}

		[HarmonyPatch(typeof(Campaign), "SetTimeSpeed")]
		[HarmonyPrefix]
		private static void Prefix_SetTimeSpeed(ref int speed)
		{
			if (CoopRuntimeGuards.ShouldForceConnectionPause())
			{
				speed = 0;
				return;
			}
			if (CoopRuntimeGuards.IsCoopRuntimeActive() && speed <= 0)
			{
				speed = 1;
			}
		}
	}
}
