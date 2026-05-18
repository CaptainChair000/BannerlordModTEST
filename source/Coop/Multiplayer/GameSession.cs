using System;
using System.Diagnostics;
using Coop.Network;
using NLog;

namespace Coop.Multiplayer
{
	// Token: 0x0200004E RID: 78
	public class GameSession
	{
		// Token: 0x06000112 RID: 274 RVA: 0x00005671 File Offset: 0x00003871
		public GameSession(ISaveData worldData)
		{
			this.World = worldData;
		}

		// Token: 0x17000026 RID: 38
		// (get) Token: 0x06000113 RID: 275 RVA: 0x00005682 File Offset: 0x00003882
		public ISaveData World { get; }

		// Token: 0x17000027 RID: 39
		// (get) Token: 0x06000114 RID: 276 RVA: 0x0000568A File Offset: 0x0000388A
		// (set) Token: 0x06000115 RID: 277 RVA: 0x00005692 File Offset: 0x00005892
		public ConnectionClient Connection { get; private set; }

		// Token: 0x14000007 RID: 7
		// (add) Token: 0x06000116 RID: 278 RVA: 0x0000569C File Offset: 0x0000389C
		// (remove) Token: 0x06000117 RID: 279 RVA: 0x000056D4 File Offset: 0x000038D4
		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action<ConnectionClient> OnConnectionCreated;

		// Token: 0x06000118 RID: 280 RVA: 0x0000570C File Offset: 0x0000390C
		public void ConnectionCreated(ConnectionClient connection)
		{
			bool flag = this.Connection != null;
			if (flag)
			{
				Logger.Warn("[COOP-SESSION] Önceki bağlantı hâlâ açık — kapatılıyor. Reason: ClientJoinedAnotherServer");
				this.Disconnect(EDisconnectReason.ClientJoinedAnotherServer);
			}
			this.Connection = connection;
			Logger.Info("[COOP-SESSION] ConnectionCreated: {connection} — OnConnectionCreated event tetikleniyor.", connection);
			Action<ConnectionClient> onConnectionCreated = this.OnConnectionCreated;
			if (onConnectionCreated != null)
			{
				onConnectionCreated(this.Connection);
			}
			else
			{
				Logger.Warn("[COOP-SESSION] OnConnectionCreated dinleyicisi yok!");
			}
			this.Connection.Connect();
			Logger.Info("[COOP-SESSION] ConnectionClient.Connect() çağrıldı (TryJoinServer trigger).");
		}

		// Token: 0x06000119 RID: 281 RVA: 0x00005774 File Offset: 0x00003974
		public void Disconnect(EDisconnectReason eReason)
		{
			bool flag = this.Connection == null;
			if (flag)
			{
				throw new InvalidStateException("Client is not connected. Cannot disconnect.");
			}
			Logger.Info("[COOP-SESSION] Disconnect: reason={r} connection={c}", eReason, this.Connection);
			this.Connection.Disconnect(eReason);
			this.Connection = null;
			Logger.Info("[COOP-SESSION] Disconnect tamamlandı, Connection = null.");
		}

		// Token: 0x040000BA RID: 186
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
