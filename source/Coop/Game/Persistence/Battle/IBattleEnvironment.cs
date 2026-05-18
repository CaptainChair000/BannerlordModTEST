using System;

namespace Coop.Game.Persistence.Battle
{
	// Token: 0x020000C8 RID: 200
	public interface IBattleEnvironment
	{
		// Token: 0x170000CC RID: 204
		// (get) Token: 0x0600041B RID: 1051
		bool HasActiveBattle { get; }

		// Token: 0x170000CD RID: 205
		// (get) Token: 0x0600041C RID: 1052
		int ActiveMapEventId { get; }

		// Token: 0x170000CE RID: 206
		// (get) Token: 0x0600041D RID: 1053
		bool IsActiveBattleSiege { get; }

		// Token: 0x170000CF RID: 207
		// (get) Token: 0x0600041E RID: 1054
		IEnvironmentClient ClientEnvironment { get; }

		// Token: 0x170000D0 RID: 208
		// (get) Token: 0x0600041F RID: 1055
		string PartnerHeroStringId { get; }

		// Token: 0x06000420 RID: 1056
		void OnLocalEncounterStarted(int mapEventId, int initiatorHeroId, bool isSiege);

		// Token: 0x06000421 RID: 1057
		void OnSiegeObjectDestroyed(int mapEventId, int objectNetworkId, bool isWall);
	}
}
