using System;
using Coop.Game.Persistence.Battle;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Kingdom;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Game.Persistence.World;
using RailgunNet;
using RailgunNet.Factory;

namespace Coop.Game.Persistence
{
	// Token: 0x0200009A RID: 154
	public static class Registry
	{
		// Token: 0x060002C4 RID: 708 RVA: 0x0000AEA8 File Offset: 0x000090A8
		public static RailRegistry Server(IEnvironmentServer environment)
		{
			RailRegistry railRegistry = new RailRegistry(Component.Server);
			railRegistry.AddEntityType<WorldEntityServer, WorldState>(new object[] { environment });
			railRegistry.AddEntityType<MobilePartyEntityServer, MobilePartyState>(new object[] { environment });
			railRegistry.AddEntityType<HeroEntityServer, HeroNetState>(new object[] { environment });
			railRegistry.AddEntityType<KingdomDiplomacyEntityServer, KingdomDiplomacyNetState>(new object[] { environment });
			railRegistry.AddEntityType<BattleEntityServer, BattleState>(new object[] { environment });
			railRegistry.AddEntityType<SettlementEntityServer, SettlementNetState>(new object[] { environment });
			railRegistry.AddEventType<EventTimeControl>(null);
			railRegistry.AddEventType<EventClientHeroDataChunk>(new object[] { environment });
			railRegistry.AddEventType<EventClientReady>(new object[] { environment });
			railRegistry.AddEventType<EventWorldActionRequest>(new object[] { environment });
			railRegistry.AddEventType<EventWorldActionNotification>(new object[0]);
			railRegistry.AddEventType<EventPartyMoveTo>(null);
			railRegistry.AddEventType<EventHeroStateChanged>(null);
			railRegistry.AddEventType<EventDiplomacyChanged>(null);
			railRegistry.AddEventType<EventBattleRequest>(new object[] { environment });
			railRegistry.AddEventType<EventBattleJoin>(null);
			railRegistry.AddEventType<EventBattleResult>(null);
			railRegistry.AddEventType<EventAgentState>(null);
			railRegistry.AddEventType<EventArmyState>(null);
			railRegistry.AddEventType<EventSiegeObjectDestroyed>(null);
			railRegistry.AddEventType<EventSettlementEnter>(new object[] { environment });
			railRegistry.AddEventType<EventSettlementLeave>(new object[] { environment });
			railRegistry.AddEventType<EventSettlementTradeAction>(new object[] { environment });
			railRegistry.AddEventType<EventSettlementGarrisonChange>(new object[] { environment });
			return railRegistry;
		}

		// Token: 0x060002C5 RID: 709 RVA: 0x0000AFC8 File Offset: 0x000091C8
		public static RailRegistry Client(IEnvironmentClient environment)
		{
			RailRegistry railRegistry = new RailRegistry(Component.Client);
			// ENTITY CLIENTS RE-ENABLED: Ghost system requires entity synchronization
			railRegistry.AddEntityType<WorldEntityClient, WorldState>(new object[] { environment });
			railRegistry.AddEntityType<MobilePartyEntityClient, MobilePartyState>(new object[] { environment });
			railRegistry.AddEntityType<HeroEntityClient, HeroNetState>(new object[] { environment });
			railRegistry.AddEntityType<KingdomDiplomacyEntityClient, KingdomDiplomacyNetState>(new object[] { environment });
			railRegistry.AddEntityType<BattleEntityClient, BattleState>(new object[] { environment });
			railRegistry.AddEntityType<SettlementEntityClient, SettlementNetState>(new object[] { environment });
			railRegistry.AddEventType<EventTimeControl>(new object[] { environment });
			railRegistry.AddEventType<EventClientHeroDataChunk>(new object[0]);
			railRegistry.AddEventType<EventClientReady>(new object[0]);
			railRegistry.AddEventType<EventWorldActionRequest>(new object[0]);
			railRegistry.AddEventType<EventWorldActionNotification>(new object[] { environment });
			railRegistry.AddEventType<EventPartyMoveTo>(null);
			railRegistry.AddEventType<EventHeroStateChanged>(null);
			railRegistry.AddEventType<EventDiplomacyChanged>(null);
			railRegistry.AddEventType<EventBattleRequest>(new object[0]); // client: parametresiz constructor
			railRegistry.AddEventType<EventBattleJoin>(null);
			railRegistry.AddEventType<EventBattleResult>(null);
			railRegistry.AddEventType<EventAgentState>(new object[] { environment });
			railRegistry.AddEventType<EventArmyState>(new object[] { environment });
			railRegistry.AddEventType<EventSiegeObjectDestroyed>(null);
			railRegistry.AddEventType<EventSettlementEnter>(null);
			railRegistry.AddEventType<EventSettlementLeave>(null);
			railRegistry.AddEventType<EventSettlementTradeAction>(null);
			railRegistry.AddEventType<EventSettlementGarrisonChange>(null);
			return railRegistry;
		}
	}
}
