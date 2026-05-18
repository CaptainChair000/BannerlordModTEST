using System;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	public class BattleEntityClient : RailEntityClient<BattleState>
	{
		public BattleEntityClient([NotNull] IEnvironmentClient environment)
		{
			this.environment = environment;
		}

		protected override void OnAdded()
		{
			base.State.OnPhaseChanged += this.HandlePhaseChange;
			BattleEntityClient.Logger.Info<EntityId, int>("BattleEntityClient {id} added (MapEvent {mapEvent}).", base.Id, base.State.MapEventId);
		}

		protected override void OnRemoved()
		{
			base.State.OnPhaseChanged -= this.HandlePhaseChange;
		}

		private void HandlePhaseChange()
		{
			CoopBattlePhase phase = base.State.Phase;
			bool flag = phase == this.lastPhase;
			if (!flag)
			{
				this.lastPhase = phase;
				BattleEntityClient.Logger.Debug<EntityId, CoopBattlePhase>("Battle {id} phase → {phase}.", base.Id, phase);
				switch (phase)
				{
				case CoopBattlePhase.Requested:
					this.environment.OnBattleRequested(base.State.MapEventId, base.State.InitiatorHeroId, base.State.PartnerHeroStringId);
					base.Room.RaiseEvent<EventBattleJoin>(delegate(EventBattleJoin e)
					{
						e.EntityId = base.Id;
						e.PeerIndex = this.environment.GetLocalPeerIndex();
					}, 3);
					break;
				case CoopBattlePhase.InProgress:
					this.environment.SetActiveBattleEntityId(base.Id);
					this.environment.OnBattleStarted(base.State.MapEventId);
					break;
				case CoopBattlePhase.Completed:
					this.environment.OnBattleCompleted(base.State.MapEventId, base.State.AttackerWon, base.State.ResultLabel);
					break;
				}
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;

		private CoopBattlePhase lastPhase = CoopBattlePhase.None;
	}
}
