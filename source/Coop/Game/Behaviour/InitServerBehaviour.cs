using System;
using NLog;
using TaleWorlds.CampaignSystem;

namespace Coop.Game.Behaviour
{
	// Token: 0x020000E7 RID: 231
	public class InitServerBehaviour : CampaignBehaviorBase
	{
		// Token: 0x060004A9 RID: 1193 RVA: 0x0000F50A File Offset: 0x0000D70A
		public override void RegisterEvents()
		{
			CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnGameLoaded));
		}

		// Token: 0x060004AA RID: 1194 RVA: 0x00002850 File Offset: 0x00000A50
		public override void SyncData(IDataStore dataStore)
		{
		}

		// Token: 0x060004AB RID: 1195 RVA: 0x0000F528 File Offset: 0x0000D528
		private void OnGameLoaded(CampaignGameStarter gameStarter)
		{
			try
			{
				// Client save transfer ile bağlandıysa bu mesaj gösterilmemeli — sadece host için
				if (CoopClient.Instance != null && CoopClient.Instance.IsClientRole) return;

				InitServerBehaviour.Logger.Info("[COOP] Campaign loaded. Use 'coop.start_local_server' in the console to start coop.");
				InitServerBehaviour.Logger.Info("[COOP] Campaign.Current={camp}", (Campaign.Current != null) ? "loaded" : "null");
			}
			catch (Exception ex)
			{
				InitServerBehaviour.Logger.Error(ex, "[COOP] InitServerBehaviour.OnGameLoaded threw an exception.");
			}
		}

		// Token: 0x04000255 RID: 597
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
