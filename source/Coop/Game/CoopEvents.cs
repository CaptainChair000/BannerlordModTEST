using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game
{
	// Token: 0x0200006A RID: 106
	public class CoopEvents
	{
		// Token: 0x060001C5 RID: 453 RVA: 0x000070EE File Offset: 0x000052EE
		public void RemoveListeners(object obj)
		{
			this.OnBeforePlayerPartySpawned.ClearListeners(obj);
			this.OnGameLoaded.ClearListeners(obj);
			this.OnClientConnectedToServer.ClearListeners(obj);
			this.OnSaveReceived.ClearListeners(obj);
		}

		// Token: 0x04000102 RID: 258
		public readonly MbEvent<MobileParty> OnBeforePlayerPartySpawned = new MbEvent<MobileParty>();

		// Token: 0x04000103 RID: 259
		public readonly MbEvent OnGameLoaded = new MbEvent();

		// Token: 0x04000104 RID: 260
		public readonly MbEvent OnClientConnectedToServer = new MbEvent();

		// Token: 0x04000105 RID: 261
		public readonly MbEvent<string> OnSaveReceived = new MbEvent<string>();
	}
}
