using System;
using TaleWorlds.CampaignSystem;

namespace NoHarmony
{
	public sealed class DummyBehavior : CampaignBehaviorBase
	{
		public override void RegisterEvents()
		{
			throw new NotImplementedException();
		}

		public override void SyncData(IDataStore dataStore)
		{
			throw new NotImplementedException();
		}
	}
}
