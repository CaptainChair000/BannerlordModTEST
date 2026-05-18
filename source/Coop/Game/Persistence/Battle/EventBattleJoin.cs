using System;
using NLog;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	// Token: 0x020000C4 RID: 196
	public class EventBattleJoin : RailEvent
	{
		// Token: 0x170000BF RID: 191
		// (get) Token: 0x060003F7 RID: 1015 RVA: 0x0000D7A9 File Offset: 0x0000B9A9
		// (set) Token: 0x060003F8 RID: 1016 RVA: 0x0000D7B1 File Offset: 0x0000B9B1
		[EventData]
		public EntityId EntityId { get; set; }

		// Token: 0x170000C0 RID: 192
		// (get) Token: 0x060003F9 RID: 1017 RVA: 0x0000D7BA File Offset: 0x0000B9BA
		// (set) Token: 0x060003FA RID: 1018 RVA: 0x0000D7C2 File Offset: 0x0000B9C2
		[EventData]
		public int PeerIndex { get; set; }

		// Token: 0x060003FB RID: 1019 RVA: 0x0000D7CC File Offset: 0x0000B9CC
		protected override void Execute(RailRoom room, RailController sender)
		{
			BattleEntityServer battleEntityServer;
			bool flag = base.TryFind<BattleEntityServer>(this.EntityId, out battleEntityServer, null);
			if (flag)
			{
				battleEntityServer.OnPlayerJoined(sender as RailServerPeer, this.PeerIndex);
			}
			else
			{
				EventBattleJoin.Logger.Warn<EntityId>("EventBattleJoin: BattleEntity {id} not found.", this.EntityId);
			}
		}

		// Token: 0x04000212 RID: 530
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
