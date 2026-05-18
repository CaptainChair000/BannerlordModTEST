using System;
using System.Collections.Generic;
using TaleWorlds.SaveSystem.Load;

namespace Coop.Game
{
	// Token: 0x02000064 RID: 100
	public class LoadGameResult
	{
		// Token: 0x17000048 RID: 72
		// (get) Token: 0x060001B2 RID: 434 RVA: 0x00006E87 File Offset: 0x00005087
		public LoadResult LoadResult { get; }

		// Token: 0x17000049 RID: 73
		// (get) Token: 0x060001B3 RID: 435 RVA: 0x00006E8F File Offset: 0x0000508F
		public List<ModuleCheckResult> ModuleCheckResults { get; }

		// Token: 0x060001B4 RID: 436 RVA: 0x00006E97 File Offset: 0x00005097
		public LoadGameResult(LoadResult loadResult, List<ModuleCheckResult> moduleCheckResults)
		{
			this.LoadResult = loadResult;
			this.ModuleCheckResults = moduleCheckResults ?? new List<ModuleCheckResult>();
		}
	}
}
