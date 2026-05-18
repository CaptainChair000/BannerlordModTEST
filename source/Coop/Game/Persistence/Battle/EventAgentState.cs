using System;
using JetBrains.Annotations;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.Library;

namespace Coop.Game.Persistence.Battle
{
	public class EventAgentState : RailEvent
	{
		[EventData]
		public EntityId EntityId { get; set; }

		[EventData]
		public int AgentIndex { get; set; }

		[EventData]
		public float PosX { get; set; }

		[EventData]
		public float PosY { get; set; }

		[EventData]
		public float PosZ { get; set; }

		[EventData]
		public float DirX { get; set; }

		[EventData]
		public float DirY { get; set; }

		[EventData]
		public float Health { get; set; }

		[EventData]
		public bool IsAlive { get; set; }

		[EventData]
		public float InputVecX { get; set; }

		[EventData]
		public float InputVecY { get; set; }

		[EventData]
		public float LookDirX { get; set; }

		[EventData]
		public float LookDirY { get; set; }

		[EventData]
		public float LookDirZ { get; set; }

		[EventData]
		public bool IsRunning { get; set; }

		[EventData]
		public bool IsCrouching { get; set; }

		[EventData]
		public string ActionName { get; set; }

		public EventAgentState()
		{
		}

		public EventAgentState([CanBeNull] IEnvironmentClient clientEnv)
		{
			this.clientEnv = clientEnv;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			bool flag = this.clientEnv != null;
			if (flag)
			{
				this.clientEnv.OnRemoteAgentStateReceived(new CoopAgentData
				{
					AgentIndex = this.AgentIndex,
					Position = new Vec3(this.PosX, this.PosY, this.PosZ, -1f),
					Direction = new Vec2(this.DirX, this.DirY),
					Health = this.Health,
					IsAlive = this.IsAlive,
					InputVector = new Vec2(this.InputVecX, this.InputVecY),
					LookDirection = new Vec3(this.LookDirX, this.LookDirY, this.LookDirZ, -1f),
					IsRunning = this.IsRunning,
					IsCrouching = this.IsCrouching,
					ActionName = this.ActionName
				});
			}
			else
			{
				BattleEntityServer battleEntityServer;
				bool flag2 = base.TryFind<BattleEntityServer>(this.EntityId, out battleEntityServer, null);
				if (flag2)
				{
					battleEntityServer.BroadcastAgentState(this);
				}
			}
		}

		[CanBeNull]
		private readonly IEnvironmentClient clientEnv;
	}
}
