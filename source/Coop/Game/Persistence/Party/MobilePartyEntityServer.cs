using System;
using Coop.Game.Ghost;
using Coop.Game.Persistence.World;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;
using RailgunNet.System.Types;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Coop.Game.Persistence.Party
{
	public class MobilePartyEntityServer : RailEntityServer<MobilePartyState>
	{
		public MobilePartyEntityServer([NotNull] IEnvironmentServer environment)
		{
		}

		protected override void OnControllerChanged()
		{
			bool flag = base.Controller == null;
			if (flag)
			{
				this.Register();
			}
			else
			{
				this.Unregister();
			}
		}

		protected override void OnAdded()
		{
			this.Register();
		}

		protected override void OnRemoved()
		{
			this.Unregister();
		}

		public override void PreUpdate()
		{
			if (base.Controller != null)
			{
				return;
			}

			if (this.instance == null)
			{
				this.Register();
			}

			if (this.instance != null)
			{
				this.PublishCurrentMovement();
			}
		}

		public void ApplyControlledMovement(MovementState movement)
		{
			if (movement == null)
			{
				return;
			}

			base.State.Movement = movement;
			GameLoopRunner.RunOnMainThread(delegate
			{
				this.ApplyControlledMovementOnMainThread(movement);
			}, false);
		}

		private void ApplyControlledMovementOnMainThread(MovementState movement)
		{
			if (Campaign.Current == null)
			{
				return;
			}

			MobileParty party = this.ResolveInstance();
			if (party == null)
			{
				MobilePartyEntityServer.Logger.Warn("[COOP] Controlled movement target party not found: party='{party}', leader='{leader}', index={index}.", base.State.PartyStringId, base.State.LeaderHeroStringId, base.State.PartyId);
				return;
			}

			try
			{
				ClientHeroData.EnsurePartyOnMap(party);
				ClientHeroData.RefreshPartyIdentity(party, party.LeaderHero);
				this.ApplyMovementCommand(party, movement);
				this.RefreshMapVisual(party);
				MobilePartyEntityServer.Logger.Trace("[COOP] Applied controlled party movement on host: party={party}, movement={movement}.", party.Name, movement);
			}
			catch (Exception ex)
			{
				MobilePartyEntityServer.Logger.Warn(ex, "[COOP] Failed to apply controlled party movement on host for '{party}'.", party.Name);
			}
		}

		private void Register()
		{
			bool flag = this.instance == null && base.Controller == null;
			if (flag)
			{
				this.instance = this.ResolveInstance();
				bool flag2 = this.instance == null;
				if (flag2)
				{
					throw new Exception(string.Format("Mobile party '{0}' / leader '{1}' / index {2} not found.", base.State.PartyStringId, base.State.LeaderHeroStringId, base.State.PartyId));
				}
			}
		}

		private MobileParty ResolveInstance()
		{
			if (this.instance != null)
			{
				return this.instance;
			}
			this.instance = MobilePartyIdentity.Resolve(base.State.PartyStringId, base.State.LeaderHeroStringId, base.State.PartyId);
			return this.instance;
		}

		private void Unregister()
		{
			bool flag = this.instance != null;
			if (flag)
			{
				this.instance = null;
			}
		}

		private void PublishCurrentMovement()
		{
			MovementState movement = MobilePartyIdentity.CreateMovementState(this.instance);
			if (!movement.Equals(base.State.Movement))
			{
				MobilePartyEntityServer.Logger.Trace<Tick, EntityId, MovementState>("[{tick}] Server published entity move {id} to '{position}'.", base.Room.Tick, base.Id, movement);
				base.State.Movement = movement;
			}
		}

		private void ApplyMovementCommand(MobileParty party, MovementState movement)
		{
			TaleWorlds.CampaignSystem.Settlements.Settlement targetSettlement = MobilePartyIdentity.ResolveSettlement(movement.TargetSettlementStringId);
			MobileParty targetParty = MobilePartyIdentity.Resolve(
				movement.TargetPartyStringId,
				movement.TargetPartyLeaderHeroStringId,
				movement.TargetPartyIndex);

			if (targetSettlement != null)
			{
				party.SetMoveGoToSettlement(targetSettlement, party.NavigationCapability, movement.IsTargetingPort);
				return;
			}

			switch (movement.DefaultBehavior)
			{
				case AiBehavior.Hold:
					party.SetMoveModeHold();
					return;
				case AiBehavior.EngageParty:
					if (targetParty != null)
					{
						party.SetMoveEngageParty(targetParty, party.NavigationCapability);
						return;
					}
					break;
				case AiBehavior.EscortParty:
					if (targetParty != null)
					{
						party.SetMoveEscortParty(targetParty, party.NavigationCapability, movement.IsTargetingPort);
						return;
					}
					break;
			}

			CampaignVec2 targetPosition = new CampaignVec2(movement.Position, party.Position.IsOnLand);
			if (targetPosition == CampaignVec2.Invalid)
			{
				party.SetMoveModeHold();
				return;
			}
			party.SetMoveGoToPoint(targetPosition, party.NavigationCapability);
		}

		private void RefreshMapVisual(MobileParty party)
		{
			if (party == null)
			{
				return;
			}

			party.IsActive = true;
			RemotePlayerMirror.EnsureVisible(party);
			CampaignVec2 reference = MobileParty.MainParty != null ? MobileParty.MainParty.Position : party.Position;
			party.Party?.UpdateVisibilityAndInspected(reference, 1000f);
			party.IsVisible = true;
			party.Party?.SetVisualAsDirty();
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		[CanBeNull]
		private MobileParty instance;
	}
}
