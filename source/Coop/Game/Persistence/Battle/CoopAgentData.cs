using System;
using TaleWorlds.Library;

namespace Coop.Game.Persistence.Battle
{
	// Token: 0x020000B8 RID: 184
	public class CoopAgentData
	{
		// Token: 0x17000096 RID: 150
		// (get) Token: 0x06000383 RID: 899 RVA: 0x0000C9B2 File Offset: 0x0000ABB2
		// (set) Token: 0x06000384 RID: 900 RVA: 0x0000C9BA File Offset: 0x0000ABBA
		public int AgentIndex { get; set; }

		// Token: 0x17000097 RID: 151
		// (get) Token: 0x06000385 RID: 901 RVA: 0x0000C9C3 File Offset: 0x0000ABC3
		// (set) Token: 0x06000386 RID: 902 RVA: 0x0000C9CB File Offset: 0x0000ABCB
		public Vec3 Position { get; set; }

		// Token: 0x17000098 RID: 152
		// (get) Token: 0x06000387 RID: 903 RVA: 0x0000C9D4 File Offset: 0x0000ABD4
		// (set) Token: 0x06000388 RID: 904 RVA: 0x0000C9DC File Offset: 0x0000ABDC
		public Vec2 Direction { get; set; }

		// Token: 0x17000099 RID: 153
		// (get) Token: 0x06000389 RID: 905 RVA: 0x0000C9E5 File Offset: 0x0000ABE5
		// (set) Token: 0x0600038A RID: 906 RVA: 0x0000C9ED File Offset: 0x0000ABED
		public float Health { get; set; }

		// Token: 0x1700009A RID: 154
		// (get) Token: 0x0600038B RID: 907 RVA: 0x0000C9F6 File Offset: 0x0000ABF6
		// (set) Token: 0x0600038C RID: 908 RVA: 0x0000C9FE File Offset: 0x0000ABFE
		public bool IsAlive { get; set; }

		// Token: 0x1700009B RID: 155
		// (get) Token: 0x0600038D RID: 909 RVA: 0x0000CA07 File Offset: 0x0000AC07
		// (set) Token: 0x0600038E RID: 910 RVA: 0x0000CA0F File Offset: 0x0000AC0F
		public Vec2 InputVector { get; set; }

		// Token: 0x1700009C RID: 156
		// (get) Token: 0x0600038F RID: 911 RVA: 0x0000CA18 File Offset: 0x0000AC18
		// (set) Token: 0x06000390 RID: 912 RVA: 0x0000CA20 File Offset: 0x0000AC20
		public Vec3 LookDirection { get; set; }

		// Token: 0x1700009D RID: 157
		// (get) Token: 0x06000391 RID: 913 RVA: 0x0000CA29 File Offset: 0x0000AC29
		// (set) Token: 0x06000392 RID: 914 RVA: 0x0000CA31 File Offset: 0x0000AC31
		public bool IsRunning { get; set; }

		// Token: 0x1700009E RID: 158
		// (get) Token: 0x06000393 RID: 915 RVA: 0x0000CA3A File Offset: 0x0000AC3A
		// (set) Token: 0x06000394 RID: 916 RVA: 0x0000CA42 File Offset: 0x0000AC42
		public bool IsCrouching { get; set; }

		// Token: 0x1700009F RID: 159
		// (get) Token: 0x06000395 RID: 917 RVA: 0x0000CA4B File Offset: 0x0000AC4B
		// (set) Token: 0x06000396 RID: 918 RVA: 0x0000CA53 File Offset: 0x0000AC53
		public string ActionName { get; set; }
	}
}
