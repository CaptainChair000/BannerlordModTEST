using System;
using System.Linq;
using Coop.Game.Patch;
using Coop.Game.Persistence;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Sync;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Coop.Game
{
	// Token: 0x02000071 RID: 113
	public class GameEnvironmentServer : IEnvironmentServer
	{
		// Token: 0x17000057 RID: 87
		// (get) Token: 0x060001FF RID: 511 RVA: 0x0000648A File Offset: 0x0000468A
		public SyncFieldGroup<MobileParty, MovementData> TargetPosition
		{
			get
			{
				return CampaignMapMovement.Movement;
			}
		}

		// Token: 0x17000058 RID: 88
		// (get) Token: 0x06000200 RID: 512 RVA: 0x00006498 File Offset: 0x00004698
		public SyncFieldGroup<Hero, HeroData> HeroProperties
		{
			get
			{
				return HeroPropertiesPatch.HeroGroup;
			}
		}

		// Token: 0x17000059 RID: 89
		// (get) Token: 0x06000201 RID: 513 RVA: 0x0000649F File Offset: 0x0000469F
		public SyncField<StanceLink, int> DiplomacyStance
		{
			get
			{
				return KingdomDiplomacy.StanceTypeField;
			}
		}

		// Token: 0x1700005A RID: 90
		// (get) Token: 0x06000202 RID: 514 RVA: 0x000064A6 File Offset: 0x000046A6
		public SyncFieldGroup<Town, SettlementData> TownProperties
		{
			get
			{
				return SettlementPropertiesPatch.TownGroup;
			}
		}

		// Token: 0x06000203 RID: 515 RVA: 0x0000818C File Offset: 0x0000638C
		public MobileParty GetMobilePartyByIndex(int iPartyIndex)
		{
			return MobileParty.All.SingleOrDefault((MobileParty p) => p.Party.Index == iPartyIndex);
		}

		// Token: 0x06000204 RID: 516 RVA: 0x000081C4 File Offset: 0x000063C4
		public Hero GetHeroByStringId(string heroStringId)
		{
			return Hero.AllAliveHeroes.FirstOrDefault((Hero h) => h.StringId == heroStringId)
				?? Hero.DeadOrDisabledHeroes.FirstOrDefault((Hero h) => h.StringId == heroStringId);
		}

		public StanceLink GetStanceLink(string faction1StringId, string faction2StringId)
		{
			IFaction faction = Campaign.Current.Factions.FirstOrDefault((IFaction f) => f.StringId == faction1StringId);
			IFaction faction2 = Campaign.Current.Factions.FirstOrDefault((IFaction f) => f.StringId == faction2StringId);
			if (faction == null || faction2 == null) return null;
			return faction.GetStanceWith(faction2);
		}

		// Token: 0x06000206 RID: 518 RVA: 0x00008290 File Offset: 0x00006490
		public Campaign GetCurrentCampaign()
		{
			return Campaign.Current;
		}

		// Token: 0x1700005B RID: 91
		// (get) Token: 0x06000207 RID: 519 RVA: 0x000082A7 File Offset: 0x000064A7
		// (set) Token: 0x06000208 RID: 520 RVA: 0x000082AF File Offset: 0x000064AF
		public Func<int> ConnectedPlayerCountProvider { get; set; }

		// Token: 0x06000209 RID: 521 RVA: 0x000082B8 File Offset: 0x000064B8
		public int GetConnectedPlayerCount()
		{
			Func<int> connectedPlayerCountProvider = this.ConnectedPlayerCountProvider;
			return (connectedPlayerCountProvider != null) ? connectedPlayerCountProvider() : 0;
		}

		// Token: 0x1700005C RID: 92
		// (get) Token: 0x0600020A RID: 522 RVA: 0x000082DC File Offset: 0x000064DC
		// (set) Token: 0x0600020B RID: 523 RVA: 0x000082E4 File Offset: 0x000064E4
		public EntityManager EntityManager { get; set; }

		// Token: 0x0600020C RID: 524 RVA: 0x000082ED File Offset: 0x000064ED
		public void StartBattle(int mapEventId, int initiatorHeroId, bool isSiege, string partnerHeroStringId)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.StartBattle(mapEventId, initiatorHeroId, isSiege, partnerHeroStringId);
			}
		}

		public void OnClientReady(RailController sender, string heroStringId, string heroName, string cultureStringId, bool isFemale)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.ClientReady(sender, heroStringId, heroName, cultureStringId, isFemale);
			}
		}

		public void OnClientHeroDataChunk(RailController sender, string heroStringId, byte chunkIndex, byte chunkCount, string dataChunk)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.ReceiveClientHeroDataChunk(sender, heroStringId, chunkIndex, chunkCount, dataChunk);
			}
		}

		// Token: 0x0600020D RID: 525 RVA: 0x00008307 File Offset: 0x00006507
		public void PlayerJoinedBattle(int mapEventId, RailServerPeer peer, int peerIndex)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.PlayerJoinedBattle(mapEventId, peer, peerIndex);
			}
		}

		// Token: 0x0600020E RID: 526 RVA: 0x0000831F File Offset: 0x0000651F
		public void CompleteBattle(int mapEventId, bool attackerWon, string resultLabel)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.CompleteBattle(mapEventId, attackerWon, resultLabel);
			}
		}

		// Token: 0x0600020F RID: 527 RVA: 0x00008337 File Offset: 0x00006537
		public void OnPlayerEnteredSettlement(string settlementStringId, string heroStringId)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.PlayerEnteredSettlement(settlementStringId, heroStringId);
			}
		}

		// Token: 0x06000210 RID: 528 RVA: 0x0000834E File Offset: 0x0000654E
		public void OnPlayerLeftSettlement(string settlementStringId, string heroStringId)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.PlayerLeftSettlement(settlementStringId, heroStringId);
			}
		}

		// Token: 0x06000211 RID: 529 RVA: 0x00008365 File Offset: 0x00006565
		public void OnSettlementTradeAction(string settlementStringId, string heroStringId, string itemStringId, int count, int price)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.BroadcastSettlementTrade(settlementStringId, heroStringId, itemStringId, count, price);
			}
		}

		// Token: 0x06000212 RID: 530 RVA: 0x00008381 File Offset: 0x00006581
		public void OnSettlementGarrisonChange(string settlementStringId, string heroStringId, string troopStringId, int countDelta)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.BroadcastSettlementGarrisonChange(settlementStringId, heroStringId, troopStringId, countDelta);
			}
		}

		public void OnWorldActionRequest(RailController sender, string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue)
		{
			EntityManager entityManager = this.EntityManager;
			if (entityManager != null)
			{
				entityManager.HandleWorldActionRequest(sender, actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
			}
		}
	}
}
