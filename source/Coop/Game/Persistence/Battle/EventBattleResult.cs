using System;
using NLog;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	// Token: 0x020000C6 RID: 198
	public class EventBattleResult : RailEvent
	{
		// Token: 0x170000C6 RID: 198
		// (get) Token: 0x0600040A RID: 1034 RVA: 0x0000D8BD File Offset: 0x0000BABD
		// (set) Token: 0x0600040B RID: 1035 RVA: 0x0000D8C5 File Offset: 0x0000BAC5
		[EventData]
		public EntityId EntityId { get; set; }

		// Token: 0x170000C7 RID: 199
		// (get) Token: 0x0600040C RID: 1036 RVA: 0x0000D8CE File Offset: 0x0000BACE
		// (set) Token: 0x0600040D RID: 1037 RVA: 0x0000D8D6 File Offset: 0x0000BAD6
		[EventData]
		public bool AttackerWon { get; set; }

		// Token: 0x170000C8 RID: 200
		// (get) Token: 0x0600040E RID: 1038 RVA: 0x0000D8DF File Offset: 0x0000BADF
		// (set) Token: 0x0600040F RID: 1039 RVA: 0x0000D8E7 File Offset: 0x0000BAE7
		[EventData]
		public string ResultLabel { get; set; }

		// Token: 0x06000410 RID: 1040 RVA: 0x0000D8F0 File Offset: 0x0000BAF0
		protected override void Execute(RailRoom room, RailController sender)
		{
			BattleEntityServer battleEntityServer;
			bool flag = base.TryFind<BattleEntityServer>(this.EntityId, out battleEntityServer, null);
			if (flag)
			{
				battleEntityServer.OnBattleResult(this.AttackerWon, this.ResultLabel ?? string.Empty);
				RailServerRoom railServerRoom = room as RailServerRoom;
				bool flag2 = railServerRoom != null;
				if (flag2)
				{
					railServerRoom.MarkForRemoval(battleEntityServer);
				}
			}
			else
			{
				EventBattleResult.Logger.Warn<EntityId>("EventBattleResult: BattleEntity {id} not found.", this.EntityId);
			}
		}

		// Token: 0x0400021B RID: 539
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
