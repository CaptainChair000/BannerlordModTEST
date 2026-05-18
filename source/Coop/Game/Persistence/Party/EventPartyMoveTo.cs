using System;
using System.Linq;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Party
{
	// Token: 0x020000CE RID: 206
	public class EventPartyMoveTo : RailEvent
	{
		// Token: 0x170000D6 RID: 214
		// (get) Token: 0x0600043C RID: 1084 RVA: 0x0000DD39 File Offset: 0x0000BF39
		// (set) Token: 0x0600043D RID: 1085 RVA: 0x0000DD41 File Offset: 0x0000BF41
		[EventData]
		public EntityId EntityId { get; set; }

		// Token: 0x170000D7 RID: 215
		// (get) Token: 0x0600043E RID: 1086 RVA: 0x0000DD4A File Offset: 0x0000BF4A
		// (set) Token: 0x0600043F RID: 1087 RVA: 0x0000DD52 File Offset: 0x0000BF52
		[EventData]
		public MovementState Movement { get; set; }

		// Token: 0x06000440 RID: 1088 RVA: 0x0000DD5C File Offset: 0x0000BF5C
		protected override void Execute(RailRoom room, RailController sender)
		{
			MobilePartyEntityServer mobilePartyEntityServer;
			bool flag = base.TryFind<MobilePartyEntityServer>(this.EntityId, out mobilePartyEntityServer, null);
			if (flag)
			{
				bool flag2 = sender.ControlledEntities.Contains(mobilePartyEntityServer);
				if (flag2)
				{
					EventPartyMoveTo.Logger.Trace<Tick, EntityId, MovementState>("[T {}] Ack move entity {id} to {position}.", room.Tick, this.EntityId, this.Movement);
					mobilePartyEntityServer.ApplyControlledMovement(this.Movement);
				}
				else
				{
					EventPartyMoveTo.Logger.Warn<RailController, EntityId>("{controller} tried to move entity {id} without permission.", sender, this.EntityId);
				}
			}
		}

		// Token: 0x0400022C RID: 556
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
