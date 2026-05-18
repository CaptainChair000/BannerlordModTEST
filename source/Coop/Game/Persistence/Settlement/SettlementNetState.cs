using System;
using System.Diagnostics;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.Settlement
{
	public class SettlementNetState : RailState
	{
		[Immutable]
		public string SettlementStringId { get; set; }

		[Mutable]
		public SettlementSyncState SyncState
		{
			get
			{
				return this.syncState;
			}
			set
			{
				bool flag = !this.syncState.Equals(value);
				if (flag)
				{
					this.syncState = value;
					Action onStateChanged = this.OnStateChanged;
					if (onStateChanged != null)
					{
						onStateChanged();
					}
				}
			}
		}

		[Mutable]
		public string OccupantHeroStringIds
		{
			get
			{
				return this.occupantHeroStringIds;
			}
			set
			{
				bool flag = this.occupantHeroStringIds != value;
				if (flag)
				{
					this.occupantHeroStringIds = value ?? string.Empty;
					Action onStateChanged = this.OnStateChanged;
					if (onStateChanged != null)
					{
						onStateChanged();
					}
				}
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action OnStateChanged;

		private SettlementSyncState syncState = new SettlementSyncState();

		private string occupantHeroStringIds = string.Empty;
	}
}
