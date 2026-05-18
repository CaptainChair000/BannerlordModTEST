using System;
using Coop.Game.Persistence.Battle;
using Coop.Sync;
using HarmonyLib;
using NLog;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Patch
{
	// Token: 0x020000DE RID: 222
	[Patch]
	public static class SiegePatch
	{
		// Token: 0x170000E6 RID: 230
		// (get) Token: 0x06000489 RID: 1161 RVA: 0x0000EA71 File Offset: 0x0000CC71
		// (set) Token: 0x0600048A RID: 1162 RVA: 0x0000EA78 File Offset: 0x0000CC78
		public static IBattleEnvironment BattleEnvironment { get; set; }

		// Token: 0x0600048B RID: 1163 RVA: 0x0000EA80 File Offset: 0x0000CC80
		[HarmonyPatch(typeof(DestructableComponent), "OnDestroyed")]
		[HarmonyPostfix]
		private static void Postfix_DestructableComponent_OnDestroyed(DestructableComponent __instance)
		{
			bool flag = SiegePatch.BattleEnvironment == null;
			if (!flag)
			{
				bool flag2 = !SiegePatch.BattleEnvironment.HasActiveBattle;
				if (!flag2)
				{
					bool flag3 = !SiegePatch.BattleEnvironment.IsActiveBattleSiege;
					if (!flag3)
					{
						bool flag4 = !Coop.IsServer;
						if (!flag4)
						{
							WeakGameEntity gameEntity = __instance.GameEntity;
							bool flag5 = !gameEntity.IsValid;
							if (!flag5)
							{
								bool flag6 = !gameEntity.HasScriptOfType<SiegeWeapon>();
								if (!flag6)
								{
									int id = __instance.Id.Id;
									bool flag7 = gameEntity.HasScriptOfType<WallSegment>();
									SiegePatch.Logger.Info<int, bool>("[SiegePatch] SiegeWeapon destroyed netId={id} isWall={wall}.", id, flag7);
									SiegePatch.BattleEnvironment.OnSiegeObjectDestroyed(SiegePatch.BattleEnvironment.ActiveMapEventId, id, flag7);
								}
							}
						}
					}
				}
			}
		}

		// Token: 0x0600048C RID: 1164 RVA: 0x0000EB44 File Offset: 0x0000CD44
		[HarmonyPatch(typeof(WallSegment), "OnDestroyed")]
		[HarmonyPostfix]
		private static void Postfix_WallSegment_OnDestroyed(WallSegment __instance)
		{
			bool flag = SiegePatch.BattleEnvironment == null;
			if (!flag)
			{
				bool flag2 = !SiegePatch.BattleEnvironment.HasActiveBattle;
				if (!flag2)
				{
					bool flag3 = !SiegePatch.BattleEnvironment.IsActiveBattleSiege;
					if (!flag3)
					{
						bool flag4 = !Coop.IsServer;
						if (!flag4)
						{
							int id = __instance.Id.Id;
							SiegePatch.Logger.Info("[SiegePatch] WallSegment destroyed netId={id}.", id);
							SiegePatch.BattleEnvironment.OnSiegeObjectDestroyed(SiegePatch.BattleEnvironment.ActiveMapEventId, id, true);
						}
					}
				}
			}
		}

		// Token: 0x0400024A RID: 586
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
