using System;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Hero
{
	// Token: 0x020000AF RID: 175
	public class EventHeroStateChanged : RailEvent
	{
		// Token: 0x1700008B RID: 139
		// (get) Token: 0x06000350 RID: 848 RVA: 0x0000C274 File Offset: 0x0000A474
		// (set) Token: 0x06000351 RID: 849 RVA: 0x0000C27C File Offset: 0x0000A47C
		[EventData]
		public EntityId EntityId { get; set; }

		// Token: 0x1700008C RID: 140
		// (get) Token: 0x06000352 RID: 850 RVA: 0x0000C285 File Offset: 0x0000A485
		// (set) Token: 0x06000353 RID: 851 RVA: 0x0000C28D File Offset: 0x0000A48D
		[EventData]
		public HeroSyncState HeroSyncState { get; set; }

		// Token: 0x06000354 RID: 852 RVA: 0x0000C298 File Offset: 0x0000A498
		protected override void Execute(RailRoom room, RailController sender)
		{
			HeroEntityServer heroEntityServer;
			bool flag = base.TryFind<HeroEntityServer>(this.EntityId, out heroEntityServer, null);
			if (flag)
			{
				EventHeroStateChanged.Logger.Trace<Tick, EntityId>("[T {}] Hero state changed for entity {id}.", room.Tick, this.EntityId);
				heroEntityServer.State.HeroSyncState = this.HeroSyncState;
			}
		}

		// Token: 0x040001B7 RID: 439
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
