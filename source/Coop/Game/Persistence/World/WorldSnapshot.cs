using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Ghost;
using Coop.Game.Persistence.Party;
using Coop.Network;
using Helpers;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using MBHero = TaleWorlds.CampaignSystem.Hero;
using MBSettlement = TaleWorlds.CampaignSystem.Settlements.Settlement;

namespace Coop.Game.Persistence.World
{
	internal static class WorldSnapshot
	{
		public static byte[] Serialize()
		{
			ByteWriter writer = new ByteWriter();
			writer.Binary.Write((int)ECommand.WorldSnapshot);
			writer.Binary.Write((int)Campaign.Current.TimeControlMode);
			List<MobileParty> parties = MobileParty.All
				.Where(IsSnapshotParty)
				.ToList();
			writer.Binary.Write(parties.Count);
			foreach (MobileParty party in parties)
			{
				WriteString(writer, party.StringId);
				WriteString(writer, party.LeaderHero != null ? party.LeaderHero.StringId : string.Empty);
				writer.Binary.Write(party.Party != null ? party.Party.Index : -1);
				writer.Binary.Write(party.Position.X);
				writer.Binary.Write(party.Position.Y);
				writer.Binary.Write(party.Position.IsOnLand);
				writer.Binary.Write(party.TargetPosition.X);
				writer.Binary.Write(party.TargetPosition.Y);
				writer.Binary.Write(party.TargetPosition.IsOnLand);
				writer.Binary.Write((int)party.DefaultBehavior);
				WriteString(writer, party.TargetSettlement != null ? party.TargetSettlement.StringId : string.Empty);
				writer.Binary.Write(party.IsTargetingPort);
				writer.Binary.Write(party.IsActive);
				writer.Binary.Write(party.IsVisible);
				writer.Binary.Write(party.LeaderHero != null ? party.LeaderHero.HitPoints : 0);
				writer.Binary.Write(party.LeaderHero != null ? party.LeaderHero.Gold : 0);
			}
			return writer.ToArray();
		}

		public static void Apply(ArraySegment<byte> rawData)
		{
			ByteReader reader = new ByteReader(rawData);
			ECommand command = (ECommand)reader.Binary.ReadInt32();
			if (command != ECommand.WorldSnapshot)
			{
				return;
			}

			GameLoopRunner.RunOnMainThread(delegate
			{
				try
				{
					ApplyOnMainThread(reader);
				}
				catch (Exception ex)
				{
					Logger.Warn(ex, "[COOP] WorldSnapshot apply failed.");
				}
			}, true);
		}

		private static void ApplyOnMainThread(ByteReader reader)
		{
			if (Campaign.Current == null)
			{
				return;
			}

			CampaignTimeControlMode mode = CoopRuntimeGuards.NormalizeNoPause((CampaignTimeControlMode)reader.Binary.ReadInt32());
			if (Campaign.Current.TimeControlMode != mode)
			{
				Campaign.Current.TimeControlMode = mode;
			}

			int count = reader.Binary.ReadInt32();
			int applied = 0;
			for (int i = 0; i < count; i++)
			{
				PartySnapshot snapshot = PartySnapshot.Read(reader);
				if (ApplyParty(snapshot))
				{
					applied++;
				}
			}

			CoopRuntimeGuards.ForceNoPause(Campaign.Current);
			Logger.Trace<int, int>("[COOP] Applied world snapshot parties={applied}/{count}.", applied, count);
		}

		private static bool ApplyParty(PartySnapshot snapshot)
		{
			MobileParty party = ResolveParty(snapshot);
			if (party == null && SyncStringId.IsValid(snapshot.LeaderHeroStringId))
			{
				MBHero hero = MBHero.AllAliveHeroes.FirstOrDefault(h => h.StringId == snapshot.LeaderHeroStringId);
				if (hero != null && hero.PartyBelongedTo == null)
				{
					party = MobilePartyHelper.SpawnLordParty(hero, snapshot.Position, 0f);
				}
			}
			if (party == null)
			{
				return false;
			}

			bool isLocalPlayerParty = IsPlayerParty(party);
			bool isRemotePlayerParty = IsRemotePlayerParty(party);
			if (!isLocalPlayerParty)
			{
				party.Position = snapshot.Position;
				party.IsActive = snapshot.IsActive;
				ApplyMovement(party, snapshot);
			}
			else
			{
				party.IsActive = true;
			}
			party.Party?.UpdateVisibilityAndInspected(MobileParty.MainParty != null ? MobileParty.MainParty.Position : snapshot.Position, 1000f);
			party.IsVisible = snapshot.IsVisible || isLocalPlayerParty || isRemotePlayerParty;
			party.Party?.SetVisualAsDirty();

			MBHero leader = party.LeaderHero;
			if (leader != null)
			{
				ClientHeroData.RefreshPartyIdentity(party, leader);
				if (snapshot.LeaderHitPoints > 0 && leader.HitPoints != snapshot.LeaderHitPoints)
				{
					ClientHeroData.SetHeroHitPoints(leader, Math.Max(1, Math.Min(snapshot.LeaderHitPoints, ClientHeroData.GetFullHitPoints(leader))));
					ClientHeroData.EnsureHeroInParty(leader, party, false);
				}
				if (snapshot.LeaderGold > leader.Gold)
				{
					leader.Gold = snapshot.LeaderGold;
				}
			}
			if (isRemotePlayerParty)
			{
				RemotePlayerMirror.PreventIndependentAi(party);
				RemotePlayerMirror.EnsureVisible(party);
			}
			return true;
		}

		private static void ApplyMovement(MobileParty party, PartySnapshot snapshot)
		{
			if (!snapshot.IsActive)
			{
				party.SetMoveModeHold();
				return;
			}

			MBSettlement settlement = MobilePartyIdentity.ResolveSettlement(snapshot.TargetSettlementStringId);
			if (settlement != null)
			{
				party.SetMoveGoToSettlement(settlement, party.NavigationCapability, snapshot.IsTargetingPort);
				return;
			}

			if (snapshot.DefaultBehavior == AiBehavior.Hold || snapshot.TargetPosition == CampaignVec2.Invalid)
			{
				party.SetMoveModeHold();
				return;
			}

			party.SetMoveGoToPoint(snapshot.TargetPosition, party.NavigationCapability);
		}

		private static MobileParty ResolveParty(PartySnapshot snapshot)
		{
			MobileParty party = MobilePartyIdentity.Resolve(snapshot.PartyStringId, snapshot.LeaderHeroStringId, snapshot.PartyIndex);
			if (party != null)
			{
				return party;
			}

			if (SyncStringId.IsValid(snapshot.LeaderHeroStringId))
			{
				return MobileParty.All.FirstOrDefault(p => p.LeaderHero != null && p.LeaderHero.StringId == snapshot.LeaderHeroStringId);
			}
			return null;
		}

		private static bool IsSnapshotParty(MobileParty party)
		{
			if (party == null || party.Party == null)
			{
				return false;
			}
			if (party == MobileParty.MainParty)
			{
				return true;
			}
			CoopGameState state = CoopClient.Instance?.GameState;
			if (state != null && state.IsPlayerControlledParty(party))
			{
				return true;
			}
			return IsCoopHero(party.LeaderHero);
		}

		private static bool IsCoopHero(MBHero hero)
		{
			if (hero == null || string.IsNullOrEmpty(hero.StringId))
			{
				return false;
			}
			return hero.StringId.StartsWith("coop_p", StringComparison.Ordinal)
				|| hero.StringId.StartsWith("ghost_", StringComparison.Ordinal);
		}

		private static bool IsPlayerParty(MobileParty party)
		{
			CoopGameState state = CoopClient.Instance?.GameState;
			return party != null && state != null && state.IsPlayerControlledParty(party);
		}

		private static bool IsRemotePlayerParty(MobileParty party)
		{
			CoopGameState state = CoopClient.Instance?.GameState;
			return party != null && state != null && state.IsRemotePlayerParty(party);
		}

		private static void WriteString(ByteWriter writer, string value)
		{
			writer.Binary.Write(value ?? string.Empty);
		}

		private sealed class PartySnapshot
		{
			public string PartyStringId;
			public string LeaderHeroStringId;
			public int PartyIndex;
			public CampaignVec2 Position;
			public CampaignVec2 TargetPosition;
			public AiBehavior DefaultBehavior;
			public string TargetSettlementStringId;
			public bool IsTargetingPort;
			public bool IsActive;
			public bool IsVisible;
			public int LeaderHitPoints;
			public int LeaderGold;

			public static PartySnapshot Read(ByteReader reader)
			{
				PartySnapshot snapshot = new PartySnapshot();
				snapshot.PartyStringId = reader.Binary.ReadString();
				snapshot.LeaderHeroStringId = reader.Binary.ReadString();
				snapshot.PartyIndex = reader.Binary.ReadInt32();
				snapshot.Position = ReadPosition(reader);
				snapshot.TargetPosition = ReadPosition(reader);
				snapshot.DefaultBehavior = (AiBehavior)reader.Binary.ReadInt32();
				snapshot.TargetSettlementStringId = reader.Binary.ReadString();
				snapshot.IsTargetingPort = reader.Binary.ReadBoolean();
				snapshot.IsActive = reader.Binary.ReadBoolean();
				snapshot.IsVisible = reader.Binary.ReadBoolean();
				snapshot.LeaderHitPoints = reader.Binary.ReadInt32();
				snapshot.LeaderGold = reader.Binary.ReadInt32();
				return snapshot;
			}

			private static CampaignVec2 ReadPosition(ByteReader reader)
			{
				float x = reader.Binary.ReadSingle();
				float y = reader.Binary.ReadSingle();
				bool isOnLand = reader.Binary.ReadBoolean();
				return new CampaignVec2(new Vec2(x, y), isOnLand);
			}
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
