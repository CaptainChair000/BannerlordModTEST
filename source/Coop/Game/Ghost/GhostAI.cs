using System;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem.Roster;
using Helpers;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Ghost
{
	/// <summary>
	/// Ghost AI - Gerçek oyuncunun karşı tarafta yapay zeka tarafından temsil edilmesi.
	/// Ghost AI, gerçek oyuncunun davranışlarını taklit eder ve haritada görünür.
	/// </summary>
	public class GhostAI
	{
		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();

		public string PlayerName { get; set; }
		public Hero GhostHero { get; private set; }
		public MobileParty GhostParty { get; private set; }
		public bool IsActive { get; private set; }
		public GhostBehaviorProfile BehaviorProfile { get; private set; }

		// Hareket senkronizasyonu için interpolasyon
		private CampaignVec2 currentTargetPosition;
		private bool isMoving;

		// Görsel temsil
		public float Opacity { get; set; } = 0.7f; // Yarı saydam (0.7 = %70 opaklık)
		public bool ShowNameLabel { get; set; } = true; // Oyuncu adı etiketi göster

		public GhostAI(string playerName)
		{
			PlayerName = playerName;
			IsActive = false;
			BehaviorProfile = new GhostBehaviorProfile();
			Logger.Info("[GhostAI] Created for player: {player}", playerName);
		}

		public void Spawn(Hero referenceHero)
		{
			try
			{
				Logger.Info("[GhostAI] Spawning ghost for {player}", PlayerName);
				
				// Ghost hero oluştur
				GhostHero = CreateGhostHero(referenceHero);
				
				// Ghost party oluştur
				if (GhostHero != null && MobileParty.MainParty != null)
				{
					GhostParty = MobilePartyHelper.SpawnLordParty(GhostHero, MobileParty.MainParty.Position, 1f);
					if (GhostParty != null)
					{
						Logger.Info("[GhostAI] Ghost party created for {player}", PlayerName);
					}
					else
					{
						Logger.Warn("[GhostAI] Failed to create ghost party for {player}", PlayerName);
					}
				}
				
				IsActive = true;
				isMoving = false;
				
				Logger.Info("[GhostAI] Ghost spawned successfully for {player}", PlayerName);
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[GhostAI] Failed to spawn ghost for {player}", PlayerName);
			}
		}

		public void SetTargetPosition(CampaignVec2 targetPos)
		{
			if (!IsActive || GhostParty == null) return;
			
			Logger.Debug("[GhostAI] Setting target position for {player}", PlayerName);
			
			currentTargetPosition = targetPos;
			isMoving = true;
			
			// Bannerlord AI sistemi ile hareketi tetikle
			GhostParty.SetMoveGoToPoint(targetPos, MobileParty.NavigationType.Default);
		}

		public void UpdateMovement(float dt)
		{
			if (!IsActive || !isMoving || GhostParty == null) return;
			
			// Bannerlord AI sistemi hareketi otomatik olarak yönetiyor
			// SetMoveGoToPoint çağrısı yapıldığında AI hareketi gerçekleştirir
			// Hedefe ulaşıldığında isMoving false yapılır
			Vec2 currentPos = GhostParty.GetPosition2D;
			Vec2 targetPos = currentTargetPosition.ToVec2();
			Vec2 diff = currentPos - targetPos;
			if (diff.LengthSquared < 1f)
			{
				isMoving = false;
				Logger.Debug("[GhostAI] {player} reached target position", PlayerName);
			}
			
			Logger.Debug("[GhostAI] {player} movement update", PlayerName);
		}

		public void Despawn()
		{
			if (!IsActive) return;
			
			Logger.Info("[GhostAI] Despawning ghost for {player}", PlayerName);
			
			GhostHero = null;
			GhostParty = null;
			IsActive = false;
			isMoving = false;
		}

		private Hero CreateGhostHero(Hero referenceHero)
		{
			Logger.Info("[GhostAI] Creating ghost hero based on {hero}", referenceHero?.Name.ToString() ?? "null");
			
			if (referenceHero == null)
			{
				Logger.Error("[GhostAI] referenceHero is null, cannot create ghost hero");
				return null;
			}
			
			// Ghost hero için benzersiz bir stringId oluştur
			string ghostId = "ghost_" + PlayerName.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
			
			// HeroCreator kullanarak yeni hero oluştur
			Hero ghostHero = null;
			bool success = HeroCreator.CreateBasicHero(ghostId, referenceHero.CharacterObject, out ghostHero, true);
			
			if (!success || ghostHero == null)
			{
				Logger.Error("[GhostAI] Failed to create ghost hero using HeroCreator");
				return null;
			}
			
			// Hero özelliklerini kopyala
			ghostHero.SetName(referenceHero.Name, referenceHero.Name);
			ghostHero.Clan = referenceHero.Clan;
			ghostHero.StaticBodyProperties = referenceHero.StaticBodyProperties;
			
			Logger.Info("[GhostAI] Ghost hero created: {id}", ghostHero.StringId);
			return ghostHero;
		}

		public void UpdateBehavior(GhostBehaviorType behaviorType)
		{
			BehaviorProfile.LastBehaviorType = behaviorType;
			Logger.Debug("[GhostAI] Updated behavior to {behavior} for {player}", behaviorType, PlayerName);
		}

		public void UpdateArmyComposition(MobileParty referenceParty)
		{
			if (!IsActive || GhostParty == null || referenceParty == null) return;
			
			// Ordu kompozisyonunu kopyala
			try
			{
				// TroopRoster'ı temizle
				GhostParty.MemberRoster.Clear();
				
				// Reference party'den troop'ları kopyala
				foreach (TroopRosterElement troop in referenceParty.MemberRoster.GetTroopRoster())
				{
					GhostParty.MemberRoster.AddToCounts(troop.Character, troop.Number, false, troop.WoundedNumber, troop.Xp);
				}
				
				Logger.Debug("[GhostAI] Updated army composition for {player}", PlayerName);
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[GhostAI] Failed to update army composition for {player}", PlayerName);
			}
		}

		public void SetSleepMode(bool sleep)
		{
			if (!IsActive) return;
			
			isMoving = !sleep; // Uyku modunda hareket durur
			
			if (sleep)
			{
				Logger.Info("[GhostAI] {player} entering sleep mode", PlayerName);
			}
			else
			{
				Logger.Info("[GhostAI] {player} waking from sleep mode", PlayerName);
			}
		}

		public void UpdateBasicState(int gold, int armySize)
		{
			if (!IsActive) return;
			
			// Temel durum bilgilerini güncelle
			// Bu bilgiler Ghost AI'ın davranışını etkileyebilir
			Logger.Debug("[GhostAI] Updated basic state for {player}: Gold={gold}, ArmySize={size}", PlayerName, gold, armySize);
		}
	}

	/// <summary>
	/// Ghost AI davranış profili - gerçek oyuncunun savaş tarzını öğrenir.
	/// </summary>
	public class GhostBehaviorProfile
	{
		public GhostBehaviorType LastBehaviorType { get; set; }
		public float AggressionLevel { get; set; } = 0.5f; // 0 = savunmacı, 1 = agresif
		public int PreferredTroopType { get; set; } // 0 = piyade, 1 = süvari, 2 = okçu
		public bool UsesFlanking { get; set; } = false;
		public int TotalBattles { get; set; }
		public int Wins { get; set; }
		public float WinRate => TotalBattles > 0 ? (float)Wins / TotalBattles : 0f;

		public void RecordBattle(bool won, GhostBehaviorType behaviorType)
		{
			TotalBattles++;
			if (won) Wins++;
			LastBehaviorType = behaviorType;
			
			// Aggression level güncelle
			if (behaviorType == GhostBehaviorType.AggressiveAttack)
			{
				AggressionLevel = Math.Min(1f, AggressionLevel + 0.1f);
			}
			else if (behaviorType == GhostBehaviorType.DefensiveHold)
			{
				AggressionLevel = Math.Max(0f, AggressionLevel - 0.1f);
			}
		}
	}

	/// <summary>
	/// Ghost AI davranış tipleri.
	/// </summary>
	public enum GhostBehaviorType
	{
		Idle,
		MovingToTarget,
		AggressiveAttack,
		DefensiveHold,
		Flanking,
		Retreat,
		FollowingPlayer
	}
}
