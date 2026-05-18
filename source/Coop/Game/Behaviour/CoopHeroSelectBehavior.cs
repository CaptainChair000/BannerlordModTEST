using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Coop.Game;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.InputSystem;
using TaleWorlds.Localization;

namespace Coop.Game.Behaviour
{
	public class CoopHeroSelectBehavior : CampaignBehaviorBase
	{
		private bool pendingHeroSelect;
		private bool clientConnectedListenerRegistered;
		private bool clientCharacterCreationStarted;

		public override void RegisterEvents()
		{
			CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.RegisterMenu));
			CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnGameLoaded));
		}

		public override void SyncData(IDataStore dataStore)
		{
		}

		private void OnGameLoaded(CampaignGameStarter starter)
		{
			RegisterMenu(starter);
			
			// Client rolü kontrolü ve hero select menüsü açma
			if (CoopClient.Instance != null && CoopClient.Instance.IsClientRole)
			{
				// Host loopback kontrolü
				if (CoopServer.Instance != null && CoopServer.Instance.Current != null)
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] OnGameLoaded: host loopback — hero select skipped.");
				}
				else
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] OnGameLoaded: client role — scheduling character creation after loading.");
					this.clientCharacterCreationStarted = false;
					// GameLoadingState bitmesini bekle
					GameLoopRunner.RunOnMainThread(delegate
					{
						TryOpenCharacterCreationDelayed();
					}, false);
				}
			}
			else if (pendingHeroSelect)
			{
				pendingHeroSelect = false;
				CoopHeroSelectBehavior.Logger.Info("[COOP] OnGameLoaded: pending hero select — scheduling menu after loading.");
				GameLoopRunner.RunOnMainThread(delegate
				{
					TryOpenHeroSelectMenuDelayed();
				}, false);
			}
		}

		private void TryOpenHeroSelectMenuDelayed()
		{
			try
			{
				// GameLoadingState bitmesini bekle
				int maxAttempts = 100; // 10 saniye (100 * 100ms)
				int attempts = 0;
				
				System.Threading.Tasks.Task.Run(async () =>
				{
					while (attempts < maxAttempts)
					{
						await System.Threading.Tasks.Task.Delay(100);
						
						bool shouldTryOpen = false;
						GameLoopRunner.RunOnMainThread(delegate
						{
							try
							{
								var gameStateManager = TaleWorlds.Core.GameStateManager.Current;
								if (gameStateManager != null)
								{
									var activeState = gameStateManager.ActiveState;
									if (activeState != null && activeState.GetType().Name != "GameLoadingState")
									{
										shouldTryOpen = true;
										CoopHeroSelectBehavior.Logger.Info("[COOP] Game loading finished (state: {state}), opening hero select menu.", activeState.GetType().Name);
									}
								}
							}
							catch (Exception ex)
							{
								CoopHeroSelectBehavior.Logger.Warn(ex, "[COOP] Failed to check game state.");
							}
						}, true);

						if (shouldTryOpen)
						{
							GameLoopRunner.RunOnMainThread(delegate
							{
								try
								{
									CoopHeroSelectBehavior.Logger.Info("[COOP] Activating coop_hero_select menu.");
									GameMenu.ActivateGameMenu("coop_hero_select");
								}
								catch (Exception ex)
								{
									CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] Failed to activate hero select menu.");
								}
							}, false);
							break;
						}

						attempts++;
					}

					if (attempts >= maxAttempts)
					{
						CoopHeroSelectBehavior.Logger.Warn("[COOP] Timed out waiting for game loading to finish.");
					}
				});
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] TryOpenHeroSelectMenuDelayed failed.");
			}
		}

		private void TryOpenCharacterCreationDelayed()
		{
			try
			{
				if (this.clientCharacterCreationStarted)
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] TryOpenCharacterCreationDelayed: character creation already started.");
					return;
				}
				// CampaignEvents.OnGameLoadedEvent save data yüklendiğinde gelir; native load ekranı
				// SandBoxGameManager.OnLoadFinished() çalışana kadar bitmiş sayılmaz.
				int maxAttempts = 300; // 30 saniye (300 * 100ms)
				int attempts = 0;
				
				CoopHeroSelectBehavior.Logger.Info("[COOP] TryOpenCharacterCreationDelayed: Starting loading state detection (max {maxAttempts} attempts)...", maxAttempts);
				
				System.Threading.Tasks.Task.Run(async () =>
				{
					while (attempts < maxAttempts)
					{
						await System.Threading.Tasks.Task.Delay(100);
						
						bool shouldTryOpen = false;
						string activeStateName = "unknown";
						bool loadingWindowActive = false;
						bool managerLoaded = false;
						bool campaignObjectsReady = false;
						
						GameLoopRunner.RunOnMainThread(delegate
						{
							try
							{
								var gameStateManager = TaleWorlds.Core.Game.Current?.GameStateManager ?? TaleWorlds.Core.GameStateManager.Current;
								if (gameStateManager != null)
								{
									var activeState = gameStateManager.ActiveState;
									activeStateName = activeState?.GetType().Name ?? "null";
									
									// GameLoadingState kontrolü
									bool isLoadingState = activeStateName == "GameLoadingState" || 
													    activeStateName.Contains("Loading");
									campaignObjectsReady = Campaign.Current != null && MobileParty.MainParty != null;
									managerLoaded = CoopHeroSelectBehavior.IsNativeGameLoadFinished();
									
									loadingWindowActive = CoopHeroSelectBehavior.IsLoadingWindowActive();

									if (managerLoaded && !isLoadingState && activeState != null)
									{
										bool isCampaignReady = activeStateName.Contains("Map") ||
														   activeStateName.Contains("Campaign") ||
														   activeStateName.Contains("GameMenu");
										if (isCampaignReady || campaignObjectsReady)
										{
											CoopHeroSelectBehavior.DisableLoadingWindow();
											shouldTryOpen = true;
											CoopHeroSelectBehavior.Logger.Info("[COOP] Native game load finished (state: {state}, loadingWindow: {lw}) — ready for character creation.",
												activeStateName, loadingWindowActive);
										}
									}
									else if (attempts >= 100 && campaignObjectsReady && isLoadingState)
									{
										bool forced = CoopHeroSelectBehavior.TryFinishNativeGameLoading(attempts >= 200);
										if (forced)
										{
											CoopHeroSelectBehavior.Logger.Warn("[COOP] Native loading finalize was invoked; waiting for MapState before character creation.");
										}
									}
									
									// Debug logging her 10 denemede bir
									if (attempts % 10 == 0)
									{
										CoopHeroSelectBehavior.Logger.Debug("[COOP] Loading check #{attempt}: state={state}, loadingWindow={lw}, managerLoaded={ml}, campaignReady={cr}", 
											attempts, activeStateName, loadingWindowActive, managerLoaded, campaignObjectsReady);
									}
								}
							}
							catch (Exception ex)
							{
								CoopHeroSelectBehavior.Logger.Warn(ex, "[COOP] Failed to check game state.");
							}
						}, true);

						if (shouldTryOpen)
						{
							GameLoopRunner.RunOnMainThread(delegate
							{
								try
								{
									if (this.clientCharacterCreationStarted)
									{
										return;
									}
									this.clientCharacterCreationStarted = true;
									CoopHeroSelectBehavior.Logger.Info("[COOP] Launching character creation state.");
									CoopHeroSelectBehavior.DisableLoadingWindow();
									
									CoopCharacterCreationBehavior behavior = CoopCharacterCreationBehavior.Instance;
									if (behavior == null)
									{
										CoopHeroSelectBehavior.Logger.Error("[COOP] CoopCharacterCreationBehavior is not registered; character creation cannot start.");
										return;
									}
									behavior.OpenOrResumeClientCharacter();
									CoopHeroSelectBehavior.Logger.Info("[COOP] Coop character creation flow launched successfully.");
								}
								catch (Exception ex)
								{
									CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] Failed to launch character creation state.");
								}
							}, false);
							break;
						}
						attempts++;
					}
					
					if (attempts >= maxAttempts)
					{
						CoopHeroSelectBehavior.Logger.Error("[COOP] CRITICAL: Timed out waiting for game loading to finish after {maxAttempts} attempts. Character creation may not open correctly.", maxAttempts);
						GameLoopRunner.RunOnMainThread(delegate
						{
							try
							{
								if (this.clientCharacterCreationStarted)
								{
									return;
								}
								if (Campaign.Current == null || MobileParty.MainParty == null)
								{
									CoopHeroSelectBehavior.Logger.Error("[COOP] Character creation fallback skipped: campaign or main party is not ready.");
									return;
								}
								if (!CoopHeroSelectBehavior.IsNativeGameLoadFinished())
								{
									if (!CoopHeroSelectBehavior.TryFinishNativeGameLoading(true))
									{
										CoopHeroSelectBehavior.Logger.Error("[COOP] Character creation fallback skipped: native game load is still not finished.");
										return;
									}
								}
								CoopHeroSelectBehavior.DisableLoadingWindow();
								CoopCharacterCreationBehavior behavior = CoopCharacterCreationBehavior.Instance;
								if (behavior == null)
								{
									CoopHeroSelectBehavior.Logger.Error("[COOP] Character creation fallback failed: behavior is not registered.");
									return;
								}
								this.clientCharacterCreationStarted = true;
								CoopHeroSelectBehavior.Logger.Warn("[COOP] Forcing character creation after loading timeout; campaign objects are ready.");
								behavior.OpenOrResumeClientCharacter();
							}
							catch (Exception ex)
							{
								CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] Character creation fallback failed.");
							}
						}, false);
					}
				});
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] TryOpenCharacterCreationDelayed failed.");
			}
		}

		private static bool IsNativeGameLoadFinished()
		{
			try
			{
				var manager = TaleWorlds.MountAndBlade.MBGameManager.Current;
				return manager != null && manager.IsLoaded;
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Warn(ex, "[COOP] IsNativeGameLoadFinished failed.");
				return false;
			}
		}

		private static bool TryFinishNativeGameLoading(bool forceOnLoadFinished)
		{
			try
			{
				var manager = TaleWorlds.MountAndBlade.MBGameManager.Current;
				if (manager == null)
				{
					return false;
				}
				if (manager.IsLoaded)
				{
					return true;
				}

				bool loadingComplete = false;
				for (int i = 0; i < 8 && !loadingComplete; i++)
				{
					loadingComplete = manager.DoLoadingForGameManager();
				}

				if (!loadingComplete && !forceOnLoadFinished)
				{
					return false;
				}

				if (!loadingComplete)
				{
					CoopHeroSelectBehavior.Logger.Warn("[COOP] Native game manager did not report loading complete; forcing OnLoadFinished because campaign objects are ready.");
				}

				manager.OnLoadFinished();
				CoopHeroSelectBehavior.DisableLoadingWindow();
				return true;
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Warn(ex, "[COOP] TryFinishNativeGameLoading failed.");
				return false;
			}
		}

		private static bool IsLoadingWindowActive()
		{
			try
			{
				var loadingWindowType = CoopHeroSelectBehavior.FindLoadingWindowType();
				if (loadingWindowType == null)
				{
					return false;
				}
				var isActiveProp = loadingWindowType.GetProperty("IsLoadingWindowActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
					?? loadingWindowType.GetProperty("IsActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (isActiveProp == null)
				{
					return false;
				}
				object value = isActiveProp.GetValue(null);
				return value is bool && (bool)value;
			}
			catch
			{
				return false;
			}
		}

		private static void DisableLoadingWindow()
		{
			try
			{
				var loadingWindowType = CoopHeroSelectBehavior.FindLoadingWindowType();
				if (loadingWindowType == null)
				{
					return;
				}
				var disableMethod = loadingWindowType.GetMethod("DisableGlobalLoadingWindow", BindingFlags.Static | BindingFlags.Public);
				if (disableMethod != null)
				{
					disableMethod.Invoke(null, null);
					CoopHeroSelectBehavior.Logger.Info("[COOP] DisableGlobalLoadingWindow called.");
				}

				var utilitiesType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.Engine.Utilities");
				var utilitiesDisableMethod = utilitiesType?.GetMethod("DisableGlobalLoadingWindow", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (utilitiesDisableMethod != null)
				{
					utilitiesDisableMethod.Invoke(null, null);
					CoopHeroSelectBehavior.Logger.Info("[COOP] Utilities.DisableGlobalLoadingWindow called.");
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Warn(ex, "[COOP] DisableLoadingWindow failed.");
			}
		}

		private static Type FindLoadingWindowType()
		{
			return AppDomain.CurrentDomain.GetAssemblies()
				.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
				.FirstOrDefault(t => t.FullName == "TaleWorlds.Engine.LoadingWindow")
				?? AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.MountAndBlade.View.LoadingWindow");
		}

		private void RegisterMenu(CampaignGameStarter starter)
		{
			try
			{
				CoopHeroSelectBehavior.Logger.Info("[COOP] CoopHeroSelectBehavior: registering coop_hero_select menu.");
				starter.AddGameMenu("coop_hero_select", "{=coop_select_hero_title}[COOP] Select your character", new OnInitDelegate(CoopHeroSelectBehavior.HeroSelectInit), 0, 0, null);
				for (int i = 0; i < 8; i++)
				{
					int slotIndex = i;
					starter.AddGameMenuOption("coop_hero_select", string.Format("coop_hero_slot_{0}", i), string.Format("{{=coop_hero_slot_{0}}}...", i), (MenuCallbackArgs args) => CoopHeroSelectBehavior.HeroSlotCondition(args, slotIndex), delegate(MenuCallbackArgs args)
					{
						CoopHeroSelectBehavior.HeroSlotConsequence(args, slotIndex);
					}, false, i, false, null);
				}
				starter.AddGameMenuOption("coop_hero_select", "coop_hero_cancel", "{=coop_hero_cancel}Join as spectator (no party control)", delegate(MenuCallbackArgs args)
				{
					args.optionLeaveType = (GameMenuOption.LeaveType)16;
					return true;
				}, new GameMenuOption.OnConsequenceDelegate(CoopHeroSelectBehavior.CancelConsequence), true, 9, false, null);
				CoopHeroSelectBehavior.Logger.Info("[COOP] coop_hero_select menu registered.");
				if (!this.clientConnectedListenerRegistered)
				{
					CoopClient.Instance.Events.OnClientConnectedToServer.AddNonSerializedListener(this, new Action(this.OnClientConnected));
					this.clientConnectedListenerRegistered = true;
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] CoopHeroSelectBehavior.RegisterMenu failed.");
			}
		}

		private static void HeroSelectInit(MenuCallbackArgs args)
		{
			try
			{
				CoopHeroSelectBehavior.s_AvailableParties = MobileParty.All.Where((MobileParty p) => p != MobileParty.MainParty && p.LeaderHero != null && !p.LeaderHero.IsHumanPlayerCharacter).OrderBy(delegate(MobileParty p)
				{
					Hero leaderHero = p.LeaderHero;
					string text;
					if (leaderHero == null)
					{
						text = null;
					}
					else
					{
						TextObject name = leaderHero.Name;
						text = ((name != null) ? name.ToString() : null);
					}
					return text ?? "";
				}).Take(8)
					.ToList<MobileParty>();
				CoopHeroSelectBehavior.Logger.Info("[COOP] Hero select menu opened — {n} parties available.", CoopHeroSelectBehavior.s_AvailableParties.Count);
				bool flag = CoopHeroSelectBehavior.s_AvailableParties.Count == 0;
				if (flag)
				{
					args.MenuTitle = new TextObject("[COOP] No companion parties found in this save.", null);
					CoopHeroSelectBehavior.Logger.Warn("[COOP] No companion parties found for hero selection.");
				}
				else
				{
					args.MenuTitle = new TextObject("{=coop_select_hero_title}[COOP] Select your character to play as:", null);
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] HeroSelectInit failed.");
			}
		}

		private static bool HeroSlotCondition(MenuCallbackArgs args, int slotIndex)
		{
			bool flag2;
			try
			{
				bool flag = slotIndex >= CoopHeroSelectBehavior.s_AvailableParties.Count;
				if (flag)
				{
					flag2 = false;
				}
				else
				{
					MobileParty mobileParty = CoopHeroSelectBehavior.s_AvailableParties[slotIndex];
					Hero leaderHero = mobileParty.LeaderHero;
					string text;
					if (leaderHero == null)
					{
						text = null;
					}
					else
					{
						TextObject name = leaderHero.Name;
						text = ((name != null) ? name.ToString() : null);
					}
					string text2 = text ?? "Unknown";
					TextObject name2 = mobileParty.Name;
					string text3 = ((name2 != null) ? name2.ToString() : null) ?? "Unknown Party";
					args.optionLeaveType = (GameMenuOption.LeaveType)17;
					args.Text = new TextObject(text2 + "  -  " + text3, null);
					args.IsEnabled = true;
					flag2 = true;
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] HeroSlotCondition slot={i} failed.", new object[] { slotIndex });
				flag2 = false;
			}
			return flag2;
		}

		private static void HeroSlotConsequence(MenuCallbackArgs args, int slotIndex)
		{
			try
			{
				bool flag = slotIndex >= CoopHeroSelectBehavior.s_AvailableParties.Count;
				if (flag)
				{
					CoopHeroSelectBehavior.Logger.Warn("[COOP] HeroSlotConsequence: slot {i} out of range.", slotIndex);
				}
				else
				{
					MobileParty mobileParty = CoopHeroSelectBehavior.s_AvailableParties[slotIndex];
					Logger logger = CoopHeroSelectBehavior.Logger;
					string text = "[COOP] Client selected hero: {hero} / party: {party}";
					Hero leaderHero = mobileParty.LeaderHero;
					logger.Info<TextObject, TextObject>(text, (leaderHero != null) ? leaderHero.Name : null, mobileParty.Name);
					CoopClient.Instance.GameState.SetSecondPlayerParty(mobileParty);
					CoopClient.Instance.GameState.SetSecondPlayerHero(leaderHero);
					CoopHeroSelectBehavior.Logger.Info<TextObject>("[COOP] SecondPlayerParty set to: {party}", mobileParty.Name);
					CoopHeroSelectBehavior.Logger.Info<TextObject>("[COOP] SecondPlayerHero set to: {hero}", leaderHero.Name);
					CoopHeroSelectBehavior.TeleportToHost(mobileParty);
					LocalPlayerContext.ApplyClientHeroAndParty(leaderHero, mobileParty, true);
					GameMenu.ExitToLast();
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] HeroSlotConsequence slot={i} failed.", new object[] { slotIndex });
			}
		}

		private static void CancelConsequence(MenuCallbackArgs args)
		{
			CoopHeroSelectBehavior.Logger.Info("[COOP] Client chose spectator mode — no party assigned.");
			GameMenu.ExitToLast();
		}

		private static void TeleportToHost(MobileParty clientParty)
		{
			try
			{
				MobileParty mainParty = MobileParty.MainParty;
				bool flag = mainParty == null;
				if (flag)
				{
					CoopHeroSelectBehavior.Logger.Warn("[COOP] TeleportToHost: MainParty is null.");
				}
				else
				{
					clientParty.Position = mainParty.Position;
					CoopHeroSelectBehavior.Logger.Info<TextObject, CampaignVec2>("[COOP] Teleported '{party}' to host position {pos}.", clientParty.Name, mainParty.Position);
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] TeleportToHost failed for party {p}.", new object[] { (clientParty != null) ? clientParty.Name : null });
			}
		}

		private void OnClientConnected()
		{
			try
			{
				// Host loopback bağlantısında hero select açma
				if (CoopServer.Instance.Current != null)
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] OnClientConnected: host loopback — hero select skipped.");
					return;
				}
				if (CoopClient.Instance != null && CoopClient.Instance.IsClientRole)
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] OnClientConnected: save-transfer client — waiting for save load and character creation.");
					pendingHeroSelect = false;
					return;
				}
				if (Campaign.Current == null)
				{
					CoopHeroSelectBehavior.Logger.Warn("[COOP] OnClientConnected: Campaign.Current is null — deferring hero select until game loaded.");
					pendingHeroSelect = true;
				}
				else
				{
					CoopHeroSelectBehavior.Logger.Info("[COOP] Client connected — opening hero selection menu.");
					GameLoopRunner.RunOnMainThread(delegate
					{
						GameMenu.ActivateGameMenu("coop_hero_select");
					}, false);
				}
			}
			catch (Exception ex)
			{
				CoopHeroSelectBehavior.Logger.Error(ex, "[COOP] OnClientConnected: failed to open hero select menu.");
			}
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		private static List<MobileParty> s_AvailableParties = new List<MobileParty>();
	}
}
