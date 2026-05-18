using System;
using System.Collections.Generic;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Ghost
{
	/// <summary>
	/// Ghost AI Manager - Tüm Ghost AI'ların yönetiminden sorumlu.
	/// Her oyuncunun karşı taraftaki temsilcisi (Ghost) burada yönetilir.
	/// </summary>
	public class GhostAIManager
	{
		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();
		private static GhostAIManager instance;

		private readonly Dictionary<string, GhostAI> ghostAIs = new Dictionary<string, GhostAI>();

		public static GhostAIManager Instance
		{
			get
			{
				if (instance == null)
				{
					instance = new GhostAIManager();
				}
				return instance;
			}
		}

		private GhostAIManager()
		{
			Logger.Info("[GhostAIManager] Initialized");
		}

		/// <summary>
		/// Yeni bir Ghost AI oluşturur.
		/// </summary>
		public GhostAI CreateGhostAI(string playerName)
		{
			if (ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Ghost AI already exists for player: {player}", playerName);
				return ghostAIs[playerName];
			}

			var ghost = new GhostAI(playerName);
			ghostAIs[playerName] = ghost;
			Logger.Info("[GhostAIManager] Created Ghost AI for player: {player}", playerName);
			return ghost;
		}

		/// <summary>
		/// Ghost AI'ı spawn eder.
		/// </summary>
		public void SpawnGhost(string playerName, Hero referenceHero)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Error("[GhostAIManager] Cannot spawn ghost for unknown player: {player}", playerName);
				return;
			}

			ghostAIs[playerName].Spawn(referenceHero);
			Logger.Info("[GhostAIManager] Spawned ghost for {player}", playerName);
		}

		/// <summary>
		/// Ghost AI'ın hedef pozisyonunu günceller (hareket senkronizasyonu).
		/// </summary>
		public void SetGhostTargetPosition(string playerName, CampaignVec2 targetPos)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Cannot set target position for unknown player: {player}", playerName);
				return;
			}

			ghostAIs[playerName].SetTargetPosition(targetPos);
		}

		/// <summary>
		/// Tüm Ghost AI'ların hareketini günceller (her frame çağrılır).
		/// </summary>
		public void UpdateAllMovements(float dt)
		{
			foreach (var ghost in ghostAIs.Values)
			{
				ghost.UpdateMovement(dt);
			}
		}

		/// <summary>
		/// Spawn konumu hesaplama algoritması - host pozisyonunun yakınında güvenli bir nokta bulur.
		/// </summary>
		public CampaignVec2 CalculateSpawnPosition(CampaignVec2 hostPosition, int offsetIndex = 0)
		{
			// Host pozisyonunun etrafında spiral pattern ile spawn noktaları
			float baseOffset = 5f; // Temel offset mesafesi
			float angle = offsetIndex * 0.5f; // Spiral açısı
			float radius = baseOffset + offsetIndex * 2f; // Spiral yarıçapı
			
			float offsetX = (float)Math.Cos(angle) * radius;
			float offsetY = (float)Math.Sin(angle) * radius;
			
			Vec2 spawnVec2 = new Vec2(hostPosition.ToVec2().x + offsetX, hostPosition.ToVec2().y + offsetY);
			CampaignVec2 spawnPos = new CampaignVec2(spawnVec2, false);
			
			Logger.Debug("[GhostAIManager] Calculated spawn position at offset {offset}: ({x}, {y})", offsetIndex, spawnVec2.x, spawnVec2.y);
			
			return spawnPos;
		}

		/// <summary>
		/// Ghost AI'ın ordu kompozisyonunu günceller.
		/// </summary>
		public void UpdateGhostArmy(string playerName, MobileParty referenceParty)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Cannot update army for unknown player: {player}", playerName);
				return;
			}

			ghostAIs[playerName].UpdateArmyComposition(referenceParty);
		}

		/// <summary>
		/// Ghost AI'ı despawn eder (kaldırır).
		/// </summary>
		public void DespawnGhost(string playerName)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Cannot despawn ghost for unknown player: {player}", playerName);
				return;
			}

			ghostAIs[playerName].Despawn();
			ghostAIs.Remove(playerName);
			Logger.Info("[GhostAIManager] Despawned ghost for {player}", playerName);
		}

		/// <summary>
		/// Ghost AI'ı kaldırır (despawn etmeden).
		/// </summary>
		public void RemoveGhostAI(string playerName)
		{
			if (ghostAIs.ContainsKey(playerName))
			{
				ghostAIs.Remove(playerName);
				Logger.Info("[GhostAIManager] Removed Ghost AI for {player}", playerName);
			}
		}

		/// <summary>
		/// Ghost AI'ı alır.
		/// </summary>
		public GhostAI GetGhostAI(string playerName)
		{
			if (ghostAIs.ContainsKey(playerName))
			{
				return ghostAIs[playerName];
			}
			return null;
		}

		/// <summary>
		/// Tüm Ghost AI'ları temizler.
		/// </summary>
		public void ClearAllGhosts()
		{
			foreach (var ghost in ghostAIs.Values)
			{
				ghost.Despawn();
			}
			ghostAIs.Clear();
			Logger.Info("[GhostAIManager] Cleared all Ghost AIs");
		}

		/// <summary>
		/// Aktif Ghost sayısını döndürür.
		/// </summary>
		public int ActiveGhostCount
		{
			get
			{
				int count = 0;
				foreach (var ghost in ghostAIs.Values)
				{
					if (ghost.IsActive) count++;
				}
				return count;
			}
		}

		/// <summary>
		/// Tüm Ghost AI'ları günceller (her frame çağrılır).
		/// </summary>
		public void UpdateAllGhosts(float dt)
		{
			foreach (var ghost in ghostAIs.Values)
			{
				if (ghost.IsActive)
				{
					// Ghost AI update logic
					// Örn: interpolasyon, AI davranışı vb.
				}
			}
		}

		/// <summary>
		/// Bağlantı koptuğunda Ghost AI'ı uyku moduna alır.
		/// </summary>
		public void SetGhostSleepMode(string playerName, bool sleep)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Cannot set sleep mode for unknown player: {player}", playerName);
				return;
			}

			var ghost = ghostAIs[playerName];
			if (sleep)
			{
				Logger.Info("[GhostAIManager] Setting ghost sleep mode for {player}", playerName);
				// Ghost'u durdur, hareket etmeyi bırak
				ghost.SetSleepMode(true);
			}
			else
			{
				Logger.Info("[GhostAIManager] Waking ghost for {player}", playerName);
				// Ghost'u tekrar aktif et
				ghost.SetSleepMode(false);
			}
		}

		/// <summary>
		/// Ghost AI'ın temel durumunu günceller (altın, ordu boyutu vb.).
		/// </summary>
		public void UpdateGhostBasicState(string playerName, int gold, int armySize)
		{
			if (!ghostAIs.ContainsKey(playerName))
			{
				Logger.Warn("[GhostAIManager] Cannot update basic state for unknown player: {player}", playerName);
				return;
			}

			ghostAIs[playerName].UpdateBasicState(gold, armySize);
		}
	}
}
