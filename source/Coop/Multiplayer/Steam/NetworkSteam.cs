using System;
using System.Text;
using Coop.Network;
using NLog;
using Steamworks;

namespace Coop.Multiplayer.Steam
{
	// Token: 0x0200004F RID: 79
	internal class NetworkSteam : INetwork
	{
		// Token: 0x0600011B RID: 283 RVA: 0x000057D4 File Offset: 0x000039D4
		public NetworkSteam()
		{
			Environment.SetEnvironmentVariable("SteamAppId", 261550.ToString());
		}

		// Token: 0x17000028 RID: 40
		// (get) Token: 0x0600011C RID: 284 RVA: 0x00005801 File Offset: 0x00003A01
		// (set) Token: 0x0600011D RID: 285 RVA: 0x00005809 File Offset: 0x00003A09
		public bool IsConnected { get; private set; }

		// Token: 0x0600011E RID: 286 RVA: 0x00005814 File Offset: 0x00003A14
		public bool Connect()
		{
			bool flag = !this.IsConnected;
			if (flag)
			{
				try
				{
					this.IsConnected = SteamAPI.Init();
					bool flag2 = !this.IsConnected;
					if (flag2)
					{
						NetworkSteam.Logger.Error("Steam API failed to Initialize");
					}
					else
					{
						SteamClient.SetWarningMessageHook(delegate(int severity, StringBuilder text)
						{
							Console.WriteLine(text.ToString());
						});
					}
				}
				catch (Exception ex)
				{
					NetworkSteam.Logger.Error<Exception>(ex);
				}
			}
			return this.IsConnected;
		}

		// Token: 0x0600011F RID: 287 RVA: 0x000058B4 File Offset: 0x00003AB4
		public void Disconnect()
		{
			bool isConnected = this.IsConnected;
			if (isConnected)
			{
				SteamAPI.Shutdown();
			}
		}

		// Token: 0x06000120 RID: 288 RVA: 0x000058D4 File Offset: 0x00003AD4
		~NetworkSteam()
		{
			this.Disconnect();
		}

		// Token: 0x040000BE RID: 190
		private const int APP_ID_INT = 261550;

		// Token: 0x040000BF RID: 191
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		// Token: 0x040000C0 RID: 192
		private static readonly AppId_t APP_ID = new AppId_t(261550U);
	}
}
