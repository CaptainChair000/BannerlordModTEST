using System;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	public class BattleEntityServer : RailEntityServer<BattleState>
	{
		public BattleEntityServer([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			BattleEntityServer.Logger.Info<EntityId, int>("BattleEntity {id} added (MapEvent {mapEvent}).", base.Id, base.State.MapEventId);
			this.OnPlayerJoined(null, 0);
		}

		protected override void OnRemoved()
		{
			BattleEntityServer.Logger.Info<EntityId>("BattleEntity {id} removed.", base.Id);
		}

		public void OnPlayerJoined(RailServerPeer peer, int peerIndex)
		{
			base.State.JoinedPlayersMask |= 1 << peerIndex;
			BattleEntityServer.Logger.Debug<string, EntityId, int>("Peer {peer} joined battle {id}. Mask={mask}.", ((peer != null) ? peer.ToString() : null) ?? "host", base.Id, base.State.JoinedPlayersMask);
			int num = this.environment.GetConnectedPlayerCount() + 1;
			int num2 = BattleEntityServer.CountBits(base.State.JoinedPlayersMask);
			BattleEntityServer.Logger.Debug<EntityId, int, int>("Battle {id}: joined={joined} expected={expected}.", base.Id, num2, num);
			bool flag = num2 >= num;
			if (flag)
			{
				base.State.Phase = CoopBattlePhase.InProgress;
				BattleEntityServer.Logger.Info<EntityId, int, int>("Battle {id} — all players joined ({joined}/{expected}), phase = InProgress.", base.Id, num2, num);
			}
			else
			{
				base.State.Phase = CoopBattlePhase.Joining;
			}
		}

		public void OnBattleResult(bool attackerWon, string resultLabel)
		{
			base.State.AttackerWon = attackerWon;
			base.State.ResultLabel = resultLabel ?? string.Empty;
			base.State.Phase = CoopBattlePhase.Completed;
			BattleEntityServer.Logger.Info<EntityId, bool, string>("Battle {id} completed. AttackerWon={won} ({label}).", base.Id, attackerWon, resultLabel);
		}

		public void BroadcastAgentState(EventAgentState src)
		{
			base.Room.BroadcastEvent<EventAgentState>(delegate(EventAgentState e)
			{
				e.EntityId = src.EntityId;
				e.AgentIndex = src.AgentIndex;
				e.PosX = src.PosX;
				e.PosY = src.PosY;
				e.PosZ = src.PosZ;
				e.DirX = src.DirX;
				e.DirY = src.DirY;
				e.Health = src.Health;
				e.IsAlive = src.IsAlive;
				e.InputVecX = src.InputVecX;
				e.InputVecY = src.InputVecY;
				e.LookDirX = src.LookDirX;
				e.LookDirY = src.LookDirY;
				e.LookDirZ = src.LookDirZ;
				e.IsRunning = src.IsRunning;
				e.IsCrouching = src.IsCrouching;
				e.ActionName = src.ActionName;
			}, 3);
		}

		public void BroadcastArmyState(EventArmyState src)
		{
			base.Room.BroadcastEvent<EventArmyState>(delegate(EventArmyState e)
			{
				e.BattleEntityId = src.BattleEntityId;
				e.PackedPayload = src.PackedPayload;
			}, 3);
		}

		public void OnSiegeObjectDestroyed(int mapEventId, int objectNetworkId, bool isWall)
		{
			base.Room.BroadcastEvent<EventSiegeObjectDestroyed>(delegate(EventSiegeObjectDestroyed e)
			{
				e.BattleEntityId = this.Id;
				e.MapEventId = mapEventId;
				e.ObjectNetworkId = objectNetworkId;
				e.IsWallSegment = isWall;
			}, 3);
			BattleEntityServer.Logger.Info<int, bool, EntityId>("SiegeObject {id} destroyed (isWall={wall}) in battle {battleId}.", objectNetworkId, isWall, base.Id);
		}

		private static int CountBits(int mask)
		{
			int num = 0;
			while (mask != 0)
			{
				num += mask & 1;
				mask >>= 1;
			}
			return num;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentServer environment;
	}
}
