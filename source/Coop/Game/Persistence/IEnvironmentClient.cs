using System;
using System.Collections.Generic;
using Coop.Game.Persistence.Battle;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Sync;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game.Persistence
{
	// Token: 0x02000080 RID: 128
	public interface IEnvironmentClient
	{
		// Token: 0x17000060 RID: 96
		// (get) Token: 0x0600024B RID: 587
		SyncFieldGroup<MobileParty, MovementData> TargetPosition { get; }

		// Token: 0x17000061 RID: 97
		// (get) Token: 0x0600024C RID: 588
		SyncField<Campaign, CampaignTimeControlMode> TimeControlMode { get; }

		// Token: 0x17000062 RID: 98
		// (get) Token: 0x0600024D RID: 589
		SyncFieldGroup<TaleWorlds.CampaignSystem.Hero, HeroData> HeroProperties { get; }

		// Token: 0x17000063 RID: 99
		// (get) Token: 0x0600024E RID: 590
		SyncField<StanceLink, int> DiplomacyStance { get; }

		// Token: 0x17000064 RID: 100
		// (get) Token: 0x0600024F RID: 591
		SyncFieldGroup<Town, SettlementData> TownProperties { get; }

		// Token: 0x06000250 RID: 592
		MobileParty GetMobilePartyByIndex(int iPartyIndex);

		// Token: 0x06000251 RID: 593
		TaleWorlds.CampaignSystem.Hero GetHeroByStringId(string heroStringId);

		StanceLink GetStanceLink(string faction1StringId, string faction2StringId);

		// Token: 0x06000253 RID: 595
		Campaign GetCurrentCampaign();

		// Token: 0x06000254 RID: 596
		int GetLocalPeerIndex();

		// Token: 0x06000255 RID: 597
		void OnBattleRequested(int mapEventId, int initiatorHeroId, string partnerHeroStringId = null);

		// Token: 0x06000256 RID: 598
		void OnBattleStarted(int mapEventId);

		// Token: 0x06000257 RID: 599
		void OnBattleCompleted(int mapEventId, bool attackerWon, string resultLabel);

		// Token: 0x06000258 RID: 600
		void OnBattleResultReady(int mapEventId, bool attackerWon, string resultLabel);

		// Token: 0x06000259 RID: 601
		void SendAgentState(int mapEventId, CoopAgentData data);

		// Token: 0x0600025A RID: 602
		void SetActiveBattleEntityId(EntityId entityId);

		// Token: 0x0600025B RID: 603
		void RegisterAgentStateCallback(Action<CoopAgentData> callback);

		// Token: 0x0600025C RID: 604
		void UnregisterAgentStateCallback(Action<CoopAgentData> callback);

		// Token: 0x0600025D RID: 605
		void OnRemoteAgentStateReceived(CoopAgentData data);

		// Token: 0x0600025E RID: 606
		void OnRemoteArmyStateReceived(List<EventArmyState.ArmyAgentData> agents);

		// Token: 0x0600025F RID: 607
		void SendArmyState(int mapEventId, List<EventArmyState.ArmyAgentData> agents);

		// Token: 0x06000260 RID: 608
		void RegisterArmyStateCallback(Action<List<EventArmyState.ArmyAgentData>> cb);

		// Token: 0x06000261 RID: 609
		void UnregisterArmyStateCallback(Action<List<EventArmyState.ArmyAgentData>> cb);

		// Token: 0x06000262 RID: 610
		void RaiseSettlementEnter(string settlementStringId, string heroStringId);

		// Token: 0x06000263 RID: 611
		void RaiseSettlementLeave(string settlementStringId, string heroStringId);

		// Token: 0x06000264 RID: 612
		void RaiseSettlementTradeAction(string settlementStringId, string heroStringId, string itemStringId, int count, int price);

		// Token: 0x06000265 RID: 613
		void RaiseSettlementGarrisonChange(string settlementStringId, string heroStringId, string troopStringId, int countDelta);

		// Token: 0x06000266 RID: 614
		void OnRemoteSettlementStateChanged(string settlementStringId, string occupantHeroStringIds);

		void OnSiegeObjectDestroyed(int mapEventId, int objectNetworkId, bool isWall);

		void OnMarriageProposalReceived(string proposerHeroStringId, string targetHeroStringId);

		void RaiseWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue);

		void OnWorldActionNotification(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue, string message);
	}
}
