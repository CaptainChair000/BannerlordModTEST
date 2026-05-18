using System;

namespace Coop.Game
{
	// Token: 0x02000058 RID: 88
	public static class Coop
	{
		// Token: 0x1700002F RID: 47
		// (get) Token: 0x06000157 RID: 343 RVA: 0x000063BB File Offset: 0x000045BB
		public static bool IsServer
		{
			get
			{
				return CoopServer.Instance.Current != null;
			}
		}

		// Token: 0x17000030 RID: 48
		// (get) Token: 0x06000158 RID: 344 RVA: 0x000063CA File Offset: 0x000045CA
		public static bool IsClient
		{
			get
			{
				return CoopClient.Instance.Connected;
			}
		}

		// Token: 0x17000031 RID: 49
		// (get) Token: 0x06000159 RID: 345 RVA: 0x000063D6 File Offset: 0x000045D6
		public static bool IsServerSimulation
		{
			get
			{
				return Coop.IsServer && !Coop.IsClient;
			}
		}

		// Token: 0x17000032 RID: 50
		// (get) Token: 0x0600015A RID: 346 RVA: 0x000063EA File Offset: 0x000045EA
		public static bool IsArbiter
		{
			get
			{
				return Coop.IsServer && Coop.IsClient;
			}
		}
	}
}
