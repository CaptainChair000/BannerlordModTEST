using System;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Kingdom
{
	// Token: 0x020000A7 RID: 167
	public class EventDiplomacyChanged : RailEvent
	{
		// Token: 0x17000081 RID: 129
		// (get) Token: 0x06000321 RID: 801 RVA: 0x0000BC57 File Offset: 0x00009E57
		// (set) Token: 0x06000322 RID: 802 RVA: 0x0000BC5F File Offset: 0x00009E5F
		[EventData]
		public EntityId EntityId { get; set; }

		// Token: 0x17000082 RID: 130
		// (get) Token: 0x06000323 RID: 803 RVA: 0x0000BC68 File Offset: 0x00009E68
		// (set) Token: 0x06000324 RID: 804 RVA: 0x0000BC70 File Offset: 0x00009E70
		[EventData]
		public KingdomStanceState StanceState { get; set; }

		// Token: 0x06000325 RID: 805 RVA: 0x0000BC7C File Offset: 0x00009E7C
		protected override void Execute(RailRoom room, RailController sender)
		{
			KingdomDiplomacyEntityServer kingdomDiplomacyEntityServer;
			bool flag = base.TryFind<KingdomDiplomacyEntityServer>(this.EntityId, out kingdomDiplomacyEntityServer, null);
			if (flag)
			{
				EventDiplomacyChanged.Logger.Trace<Tick, EntityId>("[T {}] Diplomacy stance changed for entity {id}.", room.Tick, this.EntityId);
				kingdomDiplomacyEntityServer.State.StanceState = this.StanceState;
			}
		}

		// Token: 0x040001A6 RID: 422
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
