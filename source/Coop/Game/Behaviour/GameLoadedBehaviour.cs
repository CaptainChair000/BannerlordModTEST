using System;
using System.Linq;
using System.Reflection;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;
using TaleWorlds.Core;
using TaleWorlds.Library;
using Coop.Game.Ghost;
using Coop.Game.Persistence.World;

namespace Coop.Game.Behaviour
{
	// Token: 0x020000E8 RID: 232
	public class GameLoadedBehaviour : CampaignBehaviorBase
	{
		public static MobileParty HostGhost { get; private set; }
		public static MobileParty ClientGhost { get; private set; }

		public override void RegisterEvents()
		{
			CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(GameLoadedBehaviour.GameLoaded));
			CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnNewGameCreated));
			CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnSessionLaunched));
			CampaignEvents.TickEvent.AddNonSerializedListener(this, new Action<float>(this.OnCampaignTick));
		}

		// Token: 0x060004AF RID: 1199 RVA: 0x00002850 File Offset: 0x00000A50
		public override void SyncData(IDataStore dataStore)
		{
		}

		private static void CreateGhostParty(string partyId, Hero leaderHero, Vec2 position, bool isHostGhost)
		{
			try
			{
				var party = MobileParty.CreateParty(partyId, null);
				if (party == null)
				{
					GameLoadedBehaviour.Logger.Error("[COOP] CreateGhostParty: Failed to create party {id}", partyId);
					return;
				}

				var lordPartyType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.Name == "LordPartyComponent");

				if (lordPartyType != null)
				{
					var convertMethod = lordPartyType.GetMethod("ConvertPartyToLordParty", 
						BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
					
					if (convertMethod != null && leaderHero != null)
					{
						convertMethod.Invoke(null, new object[] { party, leaderHero, leaderHero });
						party.MemberRoster.AddToCounts(leaderHero.CharacterObject, 1, insertAtFront: true);

						try
						{
							var partyPosProp = typeof(MobileParty).GetProperty("Position2D", BindingFlags.Public | BindingFlags.Instance);
							if (partyPosProp != null)
							{
								var newVec2 = Activator.CreateInstance(position.GetType(), position.X, position.Y);
								partyPosProp.SetValue(party, newVec2);
								GameLoadedBehaviour.Logger.Info("[COOP] CreateGhostParty: {id} position set to X:{x}, Y:{y}", partyId, position.X, position.Y);
							}
						}
						catch (Exception ex)
						{
							GameLoadedBehaviour.Logger.Warn(ex, "[COOP] CreateGhostParty: Failed to set position.");
						}

						party.IsActive = true;
						GameLoadedBehaviour.Logger.Info("[COOP] CreateGhostParty: Created {id} with hero {hero} at position", partyId, leaderHero.Name);
						
						// GhostAI oluştur ve spawn et
						string ghostPlayerName = isHostGhost ? "Host" : "Client";
						var ghostAI = GhostAIManager.Instance.CreateGhostAI(ghostPlayerName);
						ghostAI.Spawn(leaderHero);

						// Ghost party'yi EntityManager'a ekle - sync için
						if (CoopServer.Instance != null && CoopServer.Instance.railServer != null)
						{
							var entityManager = CoopServer.Instance.railServer.entityManager;
							if (entityManager != null)
							{
								entityManager.RegisterGhostParty(party, isHostGhost);
								GameLoadedBehaviour.Logger.Info("[COOP] Ghost party {id} registered with EntityManager for sync", partyId);
							}
						}

						if (isHostGhost)
						{
							HostGhost = party;
							GameLoadedBehaviour.Logger.Info("[COOP] HostGhost party assigned");
						}
						else
						{
							ClientGhost = party;
							GameLoadedBehaviour.Logger.Info("[COOP] ClientGhost party assigned");
						}
					}
				}
			}
			catch (Exception ex)
			{
				GameLoadedBehaviour.Logger.Error(ex, "[COOP] CreateGhostParty: Failed to create {id}", partyId);
			}
		}

		private static void GameLoaded(CampaignGameStarter gameStarter)
		{
			try
			{
				GameLoadedBehaviour.EnsureLocalPlayerStarted("game loaded");
				GameLoadedBehaviour.Logger.Info("[COOP] GameLoadedBehaviour.GameLoaded — checking CoopClient state...");
				bool flag = CoopClient.Instance == null;
				if (flag)
				{
					GameLoadedBehaviour.Logger.Warn("[COOP] GameLoaded: CoopClient.Instance is null — skipping.");
				}
				else
				{
					bool flag2 = CoopClient.Instance.Events == null;
					if (flag2)
					{
						GameLoadedBehaviour.Logger.Warn("[COOP] GameLoaded: CoopClient.Instance.Events is null — skipping.");
					}
					else
					{
						bool flag3 = CoopClient.Instance.GameState == null;
						if (flag3)
						{
							GameLoadedBehaviour.Logger.Warn("[COOP] GameLoaded: CoopClient.Instance.GameState is null — skipping.");
						}
						else
						{
							GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: Invoking OnGameLoaded event.");
							CoopClient.Instance.Events.OnGameLoaded.Invoke();
							bool isClient = CoopClient.Instance.IsClientRole;
							if (isClient)
							{
								InformationManager.DisplayMessage(
									new InformationMessage(
										"[COOP] Campaign yüklendi! Karakter akışı hazırlanıyor...",
										Color.FromUint(0x00FF88u)));
							}
							CoopClient.Instance.ResetLoadState();
							if (CoopClient.Instance.IsClientRole && !Coop.IsServer)
							{
								GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: external client — persistence connection deferred until client character is ready.");
							}
							else
							{
								CoopClient.Instance.InitPersistenceConnection();
							}

							if (CoopClient.Instance.IsClientRole)
							{
								GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: client role — ghost creation deferred until client character is ready.");
								return;
							}

							if (Coop.IsServer)
							{
								GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: server role — client ghost creation deferred until ClientReady.");
							}
							
							bool flag4 = MobileParty.MainParty == null;
							if (flag4)
							{
								GameLoadedBehaviour.Logger.Warn("[COOP] GameLoaded: MobileParty.MainParty is null — skipping party setup.");
							}
							else
							{
								GameLoadedBehaviour.Logger.Info<TextObject>("[COOP] GameLoaded: Adding player controller party: {party}", MobileParty.MainParty.Name);
								GameLoadedBehaviour.EnsureLocalPlayerStarted("game loaded party setup");
								CoopClient.Instance.GameState.AddPlayerControllerParty(MobileParty.MainParty);
								CoopClient.Instance.Events.OnBeforePlayerPartySpawned.Invoke(MobileParty.MainParty);
								bool flag5 = Coop.IsServer && CoopClient.Instance.GameState.SecondPlayerParty == null;
								if (flag5)
								{
									GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: Searching for companion party for P2...");
									MobileParty mobileParty = MobileParty.All.FirstOrDefault((MobileParty p) => p != MobileParty.MainParty && p.LeaderHero != null && p.LeaderHero.IsPlayerCompanion);
									bool flag6 = mobileParty != null;
									if (flag6)
									{
										GameLoadedBehaviour.Logger.Info<TextObject>("[COOP] GameLoaded: Auto-assigning P2 party: {party}", mobileParty.Name);
										CoopClient.Instance.GameState.SetSecondPlayerParty(mobileParty);
									}
									else
									{
										GameLoadedBehaviour.Logger.Info("[COOP] GameLoaded: No companion party found for P2.");
									}
								}
								GameLoadedBehaviour.Logger.Info("[COOP] GameLoadedBehaviour.GameLoaded — done.");
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				GameLoadedBehaviour.Logger.Error(ex, "[COOP] GameLoadedBehaviour.GameLoaded threw an exception.");
			}
		}

		private void OnNewGameCreated(CampaignGameStarter gameStarter)
		{
			this.startupRepairTicks = Math.Max(this.startupRepairTicks, 900);
			this.startupRepairCooldown = 0f;
			GameLoadedBehaviour.EnsureLocalPlayerStarted("new game created");
		}

		private void OnSessionLaunched(CampaignGameStarter gameStarter)
		{
			this.startupRepairTicks = Math.Max(this.startupRepairTicks, 900);
			this.startupRepairCooldown = 0f;
			GameLoadedBehaviour.EnsureLocalPlayerStarted("session launched");
		}

		private void OnCampaignTick(float dt)
		{
			if (this.startupRepairTicks <= 0)
			{
				return;
			}

			this.startupRepairTicks--;
			this.startupRepairCooldown -= dt;
			if (this.startupRepairCooldown > 0f)
			{
				return;
			}

			this.startupRepairCooldown = 0.5f;
			GameLoadedBehaviour.EnsureLocalPlayerStarted("startup repair");
		}

		private static void EnsureLocalPlayerStarted(string reason)
		{
			try
			{
				MobileParty mainParty = MobileParty.MainParty;
				Hero hero = mainParty != null ? mainParty.LeaderHero : null;
				if (hero == null)
				{
					hero = Hero.MainHero;
				}
				MobileParty party = mainParty ?? hero?.PartyBelongedTo;
				if (hero == null && party != null)
				{
					hero = party.LeaderHero;
				}
				if (hero == null)
				{
					return;
				}

				int oldHitPoints = hero.HitPoints;
				int oldGold = hero.Gold;
				int fullHitPoints = ClientHeroData.GetFullHitPoints(hero);
				bool forceFullHitPoints = ShouldRepairStartupHitPoints(hero, fullHitPoints);
				ClientHeroData.ApplyStartingResources(hero, party, false, forceFullHitPoints);
				if (oldHitPoints < fullHitPoints || hero.HitPoints < fullHitPoints || oldGold < ClientHeroData.StartingGold)
				{
					GameLoadedBehaviour.Logger.Info("[COOP] Starting player state repaired ({reason}): hero={hero}, hp={hp}/{max}, gold={gold}.",
						reason,
						hero.StringId,
						hero.HitPoints,
						fullHitPoints,
						hero.Gold);
				}
			}
			catch (Exception ex)
			{
				GameLoadedBehaviour.Logger.Warn(ex, "[COOP] Failed to ensure starting player state ({reason}).", reason);
			}
		}

		private static bool ShouldRepairStartupHitPoints(Hero hero, int fullHitPoints)
		{
			if (hero == null || hero.HitPoints > 1)
			{
				return false;
			}

			string key = !string.IsNullOrEmpty(hero.StringId) ? hero.StringId : hero.GetHashCode().ToString();
			if (startupHitPointRepairs.Contains(key))
			{
				return false;
			}

			startupHitPointRepairs.Add(key);
			return fullHitPoints > 1;
		}

		// Token: 0x04000256 RID: 598
		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		private static readonly System.Collections.Generic.HashSet<string> startupHitPointRepairs = new System.Collections.Generic.HashSet<string>();

		private int startupRepairTicks;

		private float startupRepairCooldown;
	}
}
