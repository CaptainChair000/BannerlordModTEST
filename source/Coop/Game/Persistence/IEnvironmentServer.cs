using System;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Sync;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Persistence
{
	// Token: 0x02000081 RID: 129
	public interface IEnvironmentServer
	{
		// Token: 0x17000065 RID: 101
		// (get) Token: 0x06000267 RID: 615
		SyncFieldGroup<MobileParty, MovementData> TargetPosition { get; }

		// Token: 0x17000066 RID: 102
		// (get) Token: 0x06000268 RID: 616
		SyncFieldGroup<TaleWorlds.CampaignSystem.Hero, HeroData> HeroProperties { get; }

		// Token: 0x17000067 RID: 103
		// (get) Token: 0x06000269 RID: 617
		SyncField<StanceLink, int> DiplomacyStance { get; }

		// Token: 0x17000068 RID: 104
		// (get) Token: 0x0600026A RID: 618
		SyncFieldGroup<Town, SettlementData> TownProperties { get; }

		// Token: 0x0600026B RID: 619
		MobileParty GetMobilePartyByIndex(int iPartyIndex);

		// Token: 0x0600026C RID: 620
		TaleWorlds.CampaignSystem.Hero GetHeroByStringId(string heroStringId);

		StanceLink GetStanceLink(string faction1StringId, string faction2StringId);

		// Token: 0x0600026E RID: 622
		Campaign GetCurrentCampaign();

		// Token: 0x0600026F RID: 623
		int GetConnectedPlayerCount();

		// Token: 0x06000270 RID: 624
		void StartBattle(int mapEventId, int initiatorHeroId, bool isSiege, string partnerHeroStringId);

		void OnClientReady(RailController sender, string heroStringId, string heroName, string cultureStringId, bool isFemale);

		void OnClientHeroDataChunk(RailController sender, string heroStringId, byte chunkIndex, byte chunkCount, string dataChunk);

		// Token: 0x06000271 RID: 625
		void PlayerJoinedBattle(int mapEventId, RailServerPeer peer, int peerIndex);

		// Token: 0x06000272 RID: 626
		void CompleteBattle(int mapEventId, bool attackerWon, string resultLabel);

		// Token: 0x06000273 RID: 627
		void OnPlayerEnteredSettlement(string settlementStringId, string heroStringId);

		// Token: 0x06000274 RID: 628
		void OnPlayerLeftSettlement(string settlementStringId, string heroStringId);

		// Token: 0x06000275 RID: 629
		void OnSettlementTradeAction(string settlementStringId, string heroStringId, string itemStringId, int count, int price);

		// Token: 0x06000276 RID: 630
		void OnSettlementGarrisonChange(string settlementStringId, string heroStringId, string troopStringId, int countDelta);

		void OnWorldActionRequest(RailController sender, string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue);
	}
}
