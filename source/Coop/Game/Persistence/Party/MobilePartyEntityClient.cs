using System;
using Coop.Game.Ghost;
using Coop.Game.Persistence.World;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Coop.Game.Persistence.Party
{
	public class MobilePartyEntityClient : RailEntityClient<MobilePartyState>
	{
		public MobilePartyEntityClient([NotNull] IEnvironmentClient environment)
		{
			this.environment = environment;
		}

		private void GoToPosition(object val)
		{
			MovementData data = val as MovementData;
			bool flag = data == null;
			if (flag)
			{
				throw new ArgumentException("data");
			}
			MobilePartyEntityClient.Logger.Trace<Tick, EntityId, MovementData>("[{tick}] Request move entity {id} to '{position}'.", base.Room.Tick, base.Id, data);
			base.Room.RaiseEvent<EventPartyMoveTo>(delegate(EventPartyMoveTo e)
			{
				e.EntityId = this.Id;
				MovementState movementState = new MovementState();
				movementState.DefaultBehavior = data.DefaultBehaviour;
				movementState.Position = data.TargetPosition.ToVec2();
				movementState.IsTargetingPort = data.IsTargetingPort;
				MobilePartyIdentity.FillTarget(movementState, data.TargetParty);
				MobilePartyIdentity.FillTargetSettlement(movementState, data.TargetSettlement);
				e.Movement = movementState;
			}, 3);
		}

		private void UpdateLocalMovement()
		{
			MobileParty mobilePartyByIndex = this.ResolveParty();
			bool flag = mobilePartyByIndex == null;
			if (!flag)
			{
				MobilePartyEntityClient.Logger.Trace("[{tick}] Received move entity {id} ('{party}') to '{position}'.", new object[]
				{
					base.Room.Tick,
					base.Id,
					mobilePartyByIndex,
					base.State.Movement
				});
				this.RefreshRemoteMirror(mobilePartyByIndex);
				CampaignVec2 targetPosition = new CampaignVec2(base.State.Movement.Position, mobilePartyByIndex.Position.IsOnLand);
				if (mobilePartyByIndex.Position.DistanceSquared(targetPosition) > 9f)
				{
					mobilePartyByIndex.Position = targetPosition;
					mobilePartyByIndex.Party?.SetVisualAsDirty();
					MobilePartyEntityClient.Logger.Info("[COOP] Snapped party '{party}' to server position {position}.", mobilePartyByIndex.Name, targetPosition);
				}
				this.environment.TargetPosition.SetTyped(mobilePartyByIndex, new MovementData
				{
					DefaultBehaviour = base.State.Movement.DefaultBehavior,
					TargetPosition = targetPosition,
					TargetSettlement = MobilePartyIdentity.ResolveSettlement(base.State.Movement.TargetSettlementStringId),
					IsTargetingPort = base.State.Movement.IsTargetingPort,
					TargetParty = MobilePartyIdentity.Resolve(
						base.State.Movement.TargetPartyStringId,
						base.State.Movement.TargetPartyLeaderHeroStringId,
						base.State.Movement.TargetPartyIndex)
				});
			}
		}

		private void RefreshRemoteMirror(MobileParty party)
		{
			CoopGameState state = CoopClient.Instance?.GameState;
			if (party == null || state == null || !state.IsRemotePlayerParty(party) || state.IsPlayerControlledParty(party))
			{
				return;
			}

			ClientHeroData.RefreshPartyIdentity(party, party.LeaderHero);
			RemotePlayerMirror.PreventIndependentAi(party);
			RemotePlayerMirror.EnsureVisible(party);
		}

		protected override void OnControllerChanged()
		{
			if (Campaign.Current == null) return;
			if (base.Controller != null)
			{
				this.Register();
			}
			else
			{
				this.UnregisterControlHandler();
			}
		}

		protected override void OnAdded()
		{
			if (Campaign.Current == null) return;
			this.Register();
		}

		public override void PreUpdate()
		{
			if (this.instance == null && Campaign.Current != null)
			{
				this.Register();
			}
			else if (base.Controller != null && !this.syncHandlerRegistered)
			{
				this.Register();
			}
		}

		protected override void OnRemoved()
		{
			this.Unregister();
		}

		private void Register()
		{
			if (this.instance == null)
			{
				this.instance = this.ResolveParty();
				if (this.instance == null)
				{
					if (!this.warnLogged)
					{
						if (string.IsNullOrWhiteSpace(base.State.PartyStringId) && string.IsNullOrWhiteSpace(base.State.LeaderHeroStringId) && base.State.PartyId < 0)
						{
							MobilePartyEntityClient.Logger.Debug("Mobile party identity is empty on client; entity will wait for a valid state.");
						}
						else
						{
							MobilePartyEntityClient.Logger.Warn("Mobile party '{partyId}' / leader '{leader}' / index {index} not found on client.", base.State.PartyStringId, base.State.LeaderHeroStringId, base.State.PartyId);
						}
						this.warnLogged = true;
					}
					return;
				}
				this.warnLogged = false;
			}
			if (!this.movementHandlerRegistered)
			{
				base.State.OnMovementChanged += this.UpdateLocalMovement;
				this.movementHandlerRegistered = true;
			}
			if (base.Controller != null && !this.syncHandlerRegistered)
			{
				this.environment.TargetPosition.SetSyncHandler(this.instance, new Action<object>(this.GoToPosition));
				this.syncHandlerRegistered = true;
			}
		}

		private MobileParty ResolveParty()
		{
			return MobilePartyIdentity.Resolve(base.State.PartyStringId, base.State.LeaderHeroStringId, base.State.PartyId);
		}

		private void Unregister()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.UnregisterControlHandler();
				if (this.movementHandlerRegistered)
				{
					base.State.OnMovementChanged -= this.UpdateLocalMovement;
					this.movementHandlerRegistered = false;
				}
				this.instance = null;
			}
		}

		private void UnregisterControlHandler()
		{
			if (this.instance != null && this.syncHandlerRegistered)
			{
				this.environment.TargetPosition.RemoveSyncHandler(this.instance);
				this.syncHandlerRegistered = false;
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[NotNull]
		private readonly IEnvironmentClient environment;

		[CanBeNull]
		private MobileParty instance;

		private bool warnLogged;

		private bool movementHandlerRegistered;

		private bool syncHandlerRegistered;
	}
}
