using System;
using System.Linq;
using System.Reflection;
using Helpers;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Coop.Game;
using Coop.Game.Ghost;
using Coop.Game.Persistence.World;

namespace Coop.Game.Behaviour
{
	// Token: 0x020000F2 RID: 242
	public class CoopCharacterCreationBehavior : CampaignBehaviorBase, ICharacterCreationStateHandler
	{
		public static CoopCharacterCreationBehavior Instance { get; private set; }

		// Token: 0x060004EA RID: 1258 RVA: 0x00011124 File Offset: 0x0000F324
		public override void RegisterEvents()
		{
			Instance = this;
			CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnGameLoaded));
		}

		// Token: 0x060004EB RID: 1259 RVA: 0x00002850 File Offset: 0x00000A50
		public override void SyncData(IDataStore dataStore)
		{
		}

		// Token: 0x060004EC RID: 1260 RVA: 0x00011140 File Offset: 0x0000F340
		private void OnGameLoaded(CampaignGameStarter starter)
		{
			try
			{
				// Sadece client rolündeyse (save transfer ile bağlanan) karakter oluşturma ekranı aç
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] OnGameLoaded: IsClientRole={r}", CoopClient.Instance.IsClientRole);
				if (!CoopClient.Instance.IsClientRole)
				{
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] OnGameLoaded: IsClientRole=false — karakter oluşturma atlanıyor (host modu).");
					return;
				}
				// Client rol: Save loaded via native Bannerlord flow
				// Karakter oluşturma ekranını native oyun başlatma akışı yönetiyor
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] OnGameLoaded: Client save loaded — native game flow continues.");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] OnGameLoaded failed.");
			}
		}

		// Token: 0x060004ED RID: 1261 RVA: 0x000111B0 File Offset: 0x0000F3B0
		public void DoPushCharacterCreation() => this.PushCharacterCreation();

		public void OpenOrResumeClientCharacter()
		{
			try
			{
				Hero existingHero = CoopCharacterCreationBehavior.FindExistingClientHero();
				if (existingHero != null)
				{
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Existing coop hero found — resuming without character creation.");
					this.pendingHero = existingHero;
					this.originalMainHeroData = null;
					this.CompleteClientHeroSetup(existingHero, null, true);
					return;
				}
				this.PushCharacterCreation();
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] OpenOrResumeClientCharacter failed.");
			}
		}

		private void PushCharacterCreation()
		{
			try
			{
				global::Coop.Game.Patch.CharacterCreationUiTickPatch.EnsureApplied();
				this.DisableChatUntilCharacterCreationFinishes();
				this.originalMainHeroData = ClientHeroData.CaptureFromHero(Hero.MainHero);

				Hero hero = CoopCharacterCreationBehavior.CreatePendingClientHero();
				if (hero == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] PushCharacterCreation: could not create pending client hero.");
					return;
				}
				this.pendingHero = hero;

				GameStateManager gsm = TaleWorlds.Core.Game.Current?.GameStateManager ?? GameStateManager.Current;
				if (gsm == null)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] GameStateManager.Current is null!");
					return;
				}
				CharacterCreationState characterCreationState = gsm.CreateState<CharacterCreationState>();
				ICharacterCreationStateHandler nativeScreenHandler = characterCreationState.Handler;
				characterCreationState.Handler = new CoopCharacterCreationStateHandler(nativeScreenHandler, this);
				this.activeCharacterCreationState = characterCreationState;
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] CharacterCreation handler chained. nativeHandler={handler}",
					nativeScreenHandler?.GetType().FullName ?? "null");
				
				// Client save already has a valid MapState. Keep it under character creation so
				// finalization can pop back to the existing map instead of constructing MapScreen again.
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Push CharacterCreationState over existing map state...");
				gsm.PushState(characterCreationState, 0);
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] CharacterCreationState pushed over existing map state.");
				CoopCharacterCreationBehavior.ForceCharacterCreationVisible();
				
				// Debug: check active state after push
				var activeState = GameStateManager.Current?.ActiveState;
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] ActiveState after push: {type}", activeState?.GetType().Name ?? "null");
				
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] CharacterCreation pushed.");
				
				// Schedule another check after a short delay to see if the screen finally appears
				GameLoopRunner.RunOnMainThread(delegate
				{
					var currentActive = GameStateManager.Current?.ActiveState;
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Delayed check - ActiveState: {type}", currentActive?.GetType().Name ?? "null");
					CoopCharacterCreationBehavior.ForceCharacterCreationVisible();
				}, false);
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] PushCharacterCreation failed.");
				this.RestoreChatSetting();
			}
		}

		// Token: 0x060004EE RID: 1262 RVA: 0x00011294 File Offset: 0x0000F494
		public void OnCharacterCreationFinalized()
		{
			CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Character creation finalized — preparing client hero.");
			try
			{
				CharacterCreationContent activeContent = this.activeCharacterCreationState != null
					? this.activeCharacterCreationState.CharacterCreationManager.CharacterCreationContent
					: CoopCharacterCreationBehavior.GetActiveContent();
				Hero hero = this.pendingHero ?? Hero.MainHero;
				if (hero == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] Finalized but no pending hero/MainHero is available.");
				}
				else
				{
					this.CompleteClientHeroSetup(hero, activeContent, true);
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] OnCharacterCreationFinalized failed.");
			}
			finally
			{
				this.activeCharacterCreationState = null;
				this.RestoreChatSetting();
			}
		}

		private void DisableChatUntilCharacterCreationFinishes()
		{
			try
			{
				if (!this.originalChatBoxSetting.HasValue)
				{
					this.originalChatBoxSetting = TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox;
				}
				TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox = false;
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Multiplayer chat box disabled while character creation is active.");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Failed to disable multiplayer chat box.");
			}
		}

		private void RestoreChatSetting()
		{
			try
			{
				if (!this.originalChatBoxSetting.HasValue)
				{
					return;
				}
				TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox = this.originalChatBoxSetting.Value;
				this.originalChatBoxSetting = null;
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Multiplayer chat box setting restored.");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Failed to restore multiplayer chat box setting.");
			}
		}

		private static void ForceCharacterCreationVisible()
		{
			CoopCharacterCreationBehavior.DisableLoadingOverlay();
			CoopCharacterCreationBehavior.ForceTopScreenActiveAndFocused();
			System.Threading.Tasks.Task.Run(async () =>
			{
				for (int i = 0; i < 12; i++)
				{
					await System.Threading.Tasks.Task.Delay(250);
					GameLoopRunner.RunOnMainThread(delegate
					{
						try
						{
							CoopCharacterCreationBehavior.DisableLoadingOverlay();
							string screenDiagnostics = CoopCharacterCreationBehavior.ForceTopScreenActiveAndFocused();
							var activeState = GameStateManager.Current?.ActiveState;
							CoopCharacterCreationBehavior.Logger.Debug("[COOP-CC] Visibility pulse {i}: activeState={state}, topScreen={screen}, loadingWindow={loading}, {diag}",
								i,
								activeState?.GetType().Name ?? "null",
								CoopCharacterCreationBehavior.GetTopScreenName(),
								CoopCharacterCreationBehavior.IsLoadingWindowActive(),
								screenDiagnostics);
						}
						catch (Exception ex)
						{
							CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Visibility pulse failed.");
						}
					}, false);
				}
			});
		}

		public static string FocusActiveCharacterCreationScreenForDebug()
		{
			try
			{
				CoopCharacterCreationBehavior.DisableLoadingOverlay();
				string diagnostics = CoopCharacterCreationBehavior.ForceTopScreenActiveAndFocused();
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Manual focus request: {diag}", diagnostics);
				return "[COOP-CC] Focus request applied: " + diagnostics;
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Manual focus request failed.");
				return "[COOP-CC] Focus request failed: " + ex.Message;
			}
		}

		private static string ForceTopScreenActiveAndFocused()
		{
			try
			{
				var screenManagerType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.ScreenSystem.ScreenManager");
				if (screenManagerType == null)
				{
					return "screenManager=null";
				}

				var topScreenProp = screenManagerType.GetProperty("TopScreen", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				object topScreen = topScreenProp?.GetValue(null);
				if (topScreen == null)
				{
					return "topScreen=null";
				}

				string topScreenName = topScreen.GetType().Name;
				if (!topScreenName.Contains("CharacterCreation"))
				{
					return "topScreen=" + topScreenName + " (skip-focus)";
				}

				topScreen.GetType().GetMethod("ActivateAllLayers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(topScreen, null);
				CoopCharacterCreationBehavior.TrySetProperty(topScreen, "MouseVisible", true);
				screenManagerType.GetMethod("SetMouseVisible", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, new object[] { true });

				object focusLayer = null;
				int layerCount = 0;
				string focusedLayerNameBefore = CoopCharacterCreationBehavior.GetFocusedLayerName(screenManagerType);
				var layersProp = topScreen.GetType().GetProperty("Layers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				var layers = layersProp?.GetValue(topScreen) as System.Collections.IEnumerable;
				if (layers != null)
				{
					foreach (object layer in layers)
					{
						if (layer == null)
						{
							continue;
						}

						layerCount++;
						CoopCharacterCreationBehavior.TrySetProperty(layer, "IsActive", true);
						screenManagerType.GetMethod("SetSuspendLayer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, new object[] { layer, false });

						bool isFocusLayer = false;
						try
						{
							object focusValue = layer.GetType().GetProperty("IsFocusLayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(layer);
							isFocusLayer = focusValue is bool && (bool)focusValue;
						}
						catch
						{
							isFocusLayer = false;
						}

						if (isFocusLayer)
						{
							focusLayer = layer;
						}
					}
				}

				if (focusLayer != null)
				{
					screenManagerType.GetMethod("TrySetFocus", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, new object[] { focusLayer });
				}

				screenManagerType.GetMethod("SetSortedLayersDirty", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, null);
				screenManagerType.GetMethod("RefreshGlobalOrder", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, null);
				screenManagerType.GetMethod("UpdateLayout", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, null);

				object isWindowFocused = screenManagerType.GetProperty("IsWindowFocused", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
				return string.Format(
					"topScreen={0}, screenActive={1}, screenPaused={2}, mouseVisible={3}, layerCount={4}, focusedBefore={5}, focusedAfter={6}, windowFocused={7}",
					topScreenName,
					CoopCharacterCreationBehavior.GetBoolProperty(topScreen, "IsActive"),
					CoopCharacterCreationBehavior.GetBoolProperty(topScreen, "IsPaused"),
					CoopCharacterCreationBehavior.GetBoolProperty(topScreen, "MouseVisible"),
					layerCount,
					focusedLayerNameBefore,
					CoopCharacterCreationBehavior.GetFocusedLayerName(screenManagerType),
					isWindowFocused ?? "null");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] ForceTopScreenActiveAndFocused failed.");
				return "focus-failed: " + ex.Message;
			}
		}

		private static string GetFocusedLayerName(Type screenManagerType)
		{
			try
			{
				object focusedLayer = screenManagerType.GetProperty("FocusedLayer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
				if (focusedLayer == null)
				{
					return "null";
				}

				object name = focusedLayer.GetType().GetProperty("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(focusedLayer);
				return (name as string) ?? focusedLayer.GetType().Name;
			}
			catch
			{
				return "unknown";
			}
		}

		private static string GetBoolProperty(object target, string propertyName)
		{
			try
			{
				object value = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(target);
				return value is bool ? ((bool)value).ToString() : "null";
			}
			catch
			{
				return "unknown";
			}
		}

		private static bool TrySetProperty(object target, string propertyName, object value)
		{
			try
			{
				if (target == null)
				{
					return false;
				}

				var property = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				var setter = property?.GetSetMethod(true);
				if (setter == null)
				{
					return false;
				}

				setter.Invoke(target, new object[] { value });
				return true;
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Debug(ex, "[COOP-CC] TrySetProperty failed for {property}.", propertyName);
				return false;
			}
		}

		private sealed class CoopCharacterCreationStateHandler : ICharacterCreationStateHandler
		{
			private readonly ICharacterCreationStateHandler nativeScreenHandler;
			private readonly CoopCharacterCreationBehavior coopHandler;

			public CoopCharacterCreationStateHandler(ICharacterCreationStateHandler nativeScreenHandler, CoopCharacterCreationBehavior coopHandler)
			{
				this.nativeScreenHandler = nativeScreenHandler;
				this.coopHandler = coopHandler;
			}

			public void OnCharacterCreationFinalized()
			{
				try
				{
					this.nativeScreenHandler?.OnCharacterCreationFinalized();
				}
				catch (Exception ex)
				{
					CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Native character creation finalize handler failed.");
				}

				this.coopHandler.OnCharacterCreationFinalized();
			}

			public void OnRefresh()
			{
				try
				{
					this.nativeScreenHandler?.OnRefresh();
				}
				catch (Exception ex)
				{
					CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Native character creation refresh handler failed.");
				}

				this.coopHandler.OnRefresh();
			}

			public void OnStageCreated(CharacterCreationStageBase stage)
			{
				try
				{
					this.nativeScreenHandler?.OnStageCreated(stage);
				}
				catch (Exception ex)
				{
					CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] Native character creation stage handler failed.");
				}

				this.coopHandler.OnStageCreated(stage);
			}
		}

		private static void DisableLoadingOverlay()
		{
			try
			{
				var loadingWindowType = CoopCharacterCreationBehavior.FindLoadingWindowType();
				var disableMethod = loadingWindowType?.GetMethod("DisableGlobalLoadingWindow", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (disableMethod != null)
				{
					disableMethod.Invoke(null, null);
				}

				var utilitiesType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.Engine.Utilities");
				var utilitiesDisableMethod = utilitiesType?.GetMethod("DisableGlobalLoadingWindow", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (utilitiesDisableMethod != null)
				{
					utilitiesDisableMethod.Invoke(null, null);
				}
				var setScreenTextRenderingStateMethod = utilitiesType?.GetMethod("SetScreenTextRenderingState", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (setScreenTextRenderingStateMethod != null)
				{
					setScreenTextRenderingStateMethod.Invoke(null, new object[] { true });
				}
				var setLoadingScreenPercentageMethod = utilitiesType?.GetMethod("SetLoadingScreenPercentage", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (setLoadingScreenPercentageMethod != null)
				{
					setLoadingScreenPercentageMethod.Invoke(null, new object[] { 1f });
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] DisableLoadingOverlay failed.");
			}
		}

		private static bool IsLoadingWindowActive()
		{
			try
			{
				var loadingWindowType = CoopCharacterCreationBehavior.FindLoadingWindowType();
				var isActiveProp = loadingWindowType?.GetProperty("IsLoadingWindowActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
					?? loadingWindowType?.GetProperty("IsActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				object value = isActiveProp?.GetValue(null);
				return value is bool && (bool)value;
			}
			catch
			{
				return false;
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

		private static string GetTopScreenName()
		{
			try
			{
				var screenManagerType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.ScreenSystem.ScreenManager");
				var topScreenProp = screenManagerType?.GetProperty("TopScreen", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				object topScreen = topScreenProp?.GetValue(null);
				return topScreen?.GetType().Name ?? "null";
			}
			catch
			{
				return "unknown";
			}
		}

		private static Hero CreatePendingClientHero()
		{
			try
			{
				string stringId = ("coop_p2_" + Guid.NewGuid().ToString("N")).Substring(0, 20);
				CultureObject culture = Hero.MainHero?.Culture ?? Clan.PlayerClan?.Culture;
				CharacterObject template = CharacterObject.PlayerCharacter ?? Hero.MainHero?.CharacterObject ?? culture?.BasicTroop;
				if (template == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] CreatePendingClientHero: no character template available.");
					return null;
				}

				CharacterObject heroCharacter = CharacterObject.CreateFrom(template);
				Hero hero = new Hero(stringId, heroCharacter, CampaignTime.YearsFromNow(-30f), CampaignTime.Never);
				CoopCharacterCreationBehavior.AssignClan(hero);
				hero.SetNewOccupation(Occupation.Lord);
				ClientHeroData.SetHeroHitPoints(hero, ClientHeroData.GetFullHitPoints(hero));
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Pending client hero created: {id}", hero.StringId);
				return hero;
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] CreatePendingClientHero failed.");
				return null;
			}
		}

		private void CompleteClientHeroSetup(Hero hero, CharacterCreationContent content, bool notifyHost)
		{
			try
			{
				Hero creationSourceHero = content != null ? Hero.MainHero : null;
				if (creationSourceHero != null && creationSourceHero != hero)
				{
					string createdHeroData = ClientHeroData.CaptureFromHero(creationSourceHero);
					ClientHeroData.ApplyToHero(hero, createdHeroData, true, true);
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Character creation result copied from temporary MainHero to coop hero '{id}'.", hero.StringId);
				}

				if (content != null)
				{
					if (!string.IsNullOrEmpty(content.MainCharacterName))
					{
						hero.SetName(new TextObject(content.MainCharacterName, null), new TextObject(content.MainCharacterName, null));
					}
					if (content.SelectedCulture != null)
					{
						hero.Culture = content.SelectedCulture;
					}
					CoopCharacterCreationBehavior.ApplyAge(hero, content);
					CoopCharacterCreationBehavior.ApplyBanner(hero, content);
				}

				CoopCharacterCreationBehavior.AssignClan(hero);
				ClientHeroData.SetHeroHitPoints(hero, ClientHeroData.GetFullHitPoints(hero));

				MobileParty mainParty = MobileParty.MainParty;
				if (mainParty == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] CompleteClientHeroSetup: MainParty is null.");
					return;
				}
				MobileParty hostMirrorParty = mainParty;
				Hero hostMirrorHero = hostMirrorParty.LeaderHero;

				MobileParty clientParty = hero.PartyBelongedTo;
				if (clientParty == null)
				{
					clientParty = MobilePartyHelper.SpawnLordParty(hero, mainParty.Position, 1f);
				}
				if (clientParty == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] CompleteClientHeroSetup: SpawnLordParty returned null.");
					return;
				}

				clientParty.Position = CoopCharacterCreationBehavior.GetClientSpawnPosition(mainParty.Position);
				ClientHeroData.ApplyStartingResources(hero, clientParty, true);
				CoopClient.Instance.GameState.SetSecondPlayerParty(clientParty);
				CoopClient.Instance.GameState.SetSecondPlayerHero(hero);
				this.RestoreOriginalMainHero(creationSourceHero);
				CoopCharacterCreationBehavior.TrySetClientMainHero(hero);
				RemotePlayerMirror.Register(hostMirrorHero, hostMirrorParty, "host");
				if (notifyHost)
				{
					CoopClient.Instance.NotifyClientReady(hero);
				}
				CoopCharacterCreationBehavior.Logger.Info<TextObject>("[COOP-CC] Client party '{p}' ready at host position.", clientParty.Name);
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] CompleteClientHeroSetup failed.");
			}
			finally
			{
				this.pendingHero = null;
			}
		}

		private void RestoreOriginalMainHero(Hero creationSourceHero)
		{
			if (creationSourceHero == null || string.IsNullOrEmpty(this.originalMainHeroData))
			{
				return;
			}

			try
			{
				ClientHeroData.ApplyToHero(creationSourceHero, this.originalMainHeroData, true, false);
				ClientHeroData.RefreshPartyIdentity(creationSourceHero.PartyBelongedTo, creationSourceHero);
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Original loaded MainHero restored after copying character creation result.");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] RestoreOriginalMainHero failed.");
			}
			finally
			{
				this.originalMainHeroData = null;
			}
		}

		private static CampaignVec2 GetClientSpawnPosition(CampaignVec2 hostPosition)
		{
			try
			{
				return new CampaignVec2(new Vec2(hostPosition.X + 2.5f, hostPosition.Y + 1.25f), hostPosition.IsOnLand);
			}
			catch
			{
				return hostPosition;
			}
		}

		// Token: 0x060004EF RID: 1263 RVA: 0x00002850 File Offset: 0x00000A50
		public void OnRefresh()
		{
		}

		// Token: 0x060004F0 RID: 1264 RVA: 0x00011500 File Offset: 0x0000F700
		public void OnStageCreated(CharacterCreationStageBase stage)
		{
			CoopCharacterCreationBehavior.Logger.Debug("[COOP-CC] Stage created: {s}", (stage != null) ? stage.GetType().Name : null);
		}

		// Token: 0x060004F1 RID: 1265 RVA: 0x00011524 File Offset: 0x0000F724
		private static CharacterCreationContent GetActiveContent()
		{
			GameStateManager gameStateManager = GameStateManager.Current;
			CharacterCreationState characterCreationState = ((gameStateManager != null) ? gameStateManager.ActiveState : null) as CharacterCreationState;
			CharacterCreationContent characterCreationContent;
			if (characterCreationState == null)
			{
				characterCreationContent = null;
			}
			else
			{
				CharacterCreationManager characterCreationManager = characterCreationState.CharacterCreationManager;
				characterCreationContent = ((characterCreationManager != null) ? characterCreationManager.CharacterCreationContent : null);
			}
			return characterCreationContent;
		}

		// Token: 0x060004F2 RID: 1266 RVA: 0x00011568 File Offset: 0x0000F768
		private static void PopCreationState()
		{
			try
			{
				GameStateManager gameStateManager = GameStateManager.Current;
				bool flag = ((gameStateManager != null) ? gameStateManager.ActiveState : null) is CharacterCreationState;
				if (flag)
				{
					GameStateManager.Current.PopState(0);
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] CharacterCreationState popped.");
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] PopCreationState failed.");
			}
		}

		// Token: 0x060004F3 RID: 1267 RVA: 0x000115DC File Offset: 0x0000F7DC
		private static void ApplyAge(Hero hero, CharacterCreationContent content)
		{
			try
			{
				FieldInfo field = content.GetType().GetField("StartingAge", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				bool flag = field == null;
				if (flag)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] StartingAge field not found on CharacterCreationContent.");
				}
				else
				{
					int num = (int)field.GetValue(content);
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Applying age {a} to hero.", num);
					FieldInfo field2 = typeof(Hero).GetField("_birthDay", BindingFlags.Instance | BindingFlags.NonPublic);
					bool flag2 = field2 != null;
					if (flag2)
					{
						CampaignTime campaignTime = CampaignTime.YearsFromNow((float)(-(float)num));
						field2.SetValue(hero, campaignTime);
						CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Hero birth day set (age ≈ {a}).", num);
					}
					else
					{
						CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] _birthDay field not found on Hero.");
					}
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] ApplyAge failed.");
			}
		}

		// Token: 0x060004F4 RID: 1268 RVA: 0x000116CC File Offset: 0x0000F8CC
		private static void ApplyBodyProperties(Hero hero)
		{
			try
			{
				Hero mainHero = Hero.MainHero;
				bool flag = mainHero == null;
				if (flag)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] MainHero is null — cannot copy body properties.");
				}
				else
				{
					hero.StaticBodyProperties = mainHero.StaticBodyProperties;
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Body properties copied from MainHero to companion hero.");
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] ApplyBodyProperties failed.");
			}
		}

		// Token: 0x060004F5 RID: 1269 RVA: 0x00011744 File Offset: 0x0000F944
		private static void ApplyStatsAndSkills(Hero hero, CharacterCreationContent content)
		{
			try
			{
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] ApplyStatsAndSkills starting for hero '{id}'...", hero.StringId);

				// Bannerlord'un kendi metodunu kullan — tüm background seçim bonuslarını doğru uygular
				MethodInfo applyEffects = content.GetType().GetMethod(
					"ApplyFinalEffects",
					BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
					null, new Type[] { typeof(TaleWorlds.CampaignSystem.Hero) }, null);

				bool statsApplied = false;
				if (applyEffects != null)
				{
					try
					{
						applyEffects.Invoke(content, new object[] { hero });
						CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] ApplyFinalEffects invoked — stats/skills applied from character creation choices.");
						statsApplied = true;
					}
					catch (Exception invokeEx)
					{
						CoopCharacterCreationBehavior.Logger.Warn(invokeEx, "[COOP-CC] ApplyFinalEffects invocation failed.");
					}
				}
				else
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] ApplyFinalEffects method not found — will try fallbacks.");
				}

				// Fallback 1: InitializeHeroEquipment metodunu dene
				if (!statsApplied)
				{
					MethodInfo initEquip = content.GetType().GetMethod(
						"InitializeHeroEquipment",
						BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (initEquip != null)
					{
						try
						{
							initEquip.Invoke(content, new object[] { hero });
							CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] InitializeHeroEquipment invoked as fallback.");
							statsApplied = true;
						}
						catch (Exception fallbackEx)
						{
							CoopCharacterCreationBehavior.Logger.Warn(fallbackEx, "[COOP-CC] InitializeHeroEquipment fallback failed.");
						}
					}
				}

				// Fallback 2: ApplyEquipment metodunu dene
				if (!statsApplied)
				{
					MethodInfo applyEquip = content.GetType().GetMethod(
						"ApplyEquipment",
						BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (applyEquip != null)
					{
						try
						{
							applyEquip.Invoke(content, new object[] { hero });
							CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] ApplyEquipment invoked as fallback.");
							statsApplied = true;
						}
						catch (Exception fallbackEx)
						{
							CoopCharacterCreationBehavior.Logger.Warn(fallbackEx, "[COOP-CC] ApplyEquipment fallback failed.");
						}
					}
				}

				// CRITICAL: Stat'ların başarıyla uygulandığını doğrula
				// Eğer temel attribute'lar hâlâ 0 veya çok düşükse, fallback çalıştır
				int vigorValue = GetAttributeSafe(hero, "Vigor");
				bool needsFallback = !statsApplied || vigorValue <= 0;
				
				if (needsFallback)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] Stats may not be properly applied (Vigor={vigor}) — applying base stats fallback.", vigorValue);
					ApplyBaseStatsFallback(hero);
				}
				
				LogHeroStats(hero, "after ApplyStatsAndSkills");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] ApplyStatsAndSkills failed — applying emergency base stats.");
				ApplyBaseStatsFallback(hero);
			}
		}

		/// <summary>
		/// Reflection başarısız olursa uygulanacak acil durum temel stat'ları.
		/// Hero'nun oynanabilir olmasını sağlar.
		/// </summary>
		private static void ApplyBaseStatsFallback(Hero hero)
		{
			try
			{
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Applying base stats fallback...");
				
				// Temel attribute'lar — reflection ile safe erişim
				SetAttributeSafe(hero, "Vigor", 3);
				SetAttributeSafe(hero, "Control", 3);
				SetAttributeSafe(hero, "Endurance", 3);
				SetAttributeSafe(hero, "Cunning", 3);
				SetAttributeSafe(hero, "Social", 3);
				SetAttributeSafe(hero, "Intelligence", 3);

				// Temel skill'ler — reflection ile safe set
				SetSkillSafe(hero, DefaultSkills.OneHanded, 50);
				SetSkillSafe(hero, DefaultSkills.TwoHanded, 50);
				SetSkillSafe(hero, DefaultSkills.Polearm, 50);
				SetSkillSafe(hero, DefaultSkills.Bow, 50);
				SetSkillSafe(hero, DefaultSkills.Crossbow, 50);
				SetSkillSafe(hero, DefaultSkills.Throwing, 50);
				SetSkillSafe(hero, DefaultSkills.Riding, 50);
				SetSkillSafe(hero, DefaultSkills.Athletics, 50);

				// Focus points dağıt — reflection ile safe
				AddFocusSafe(hero, DefaultSkills.OneHanded, 1);
				AddFocusSafe(hero, DefaultSkills.Riding, 1);
				AddFocusSafe(hero, DefaultSkills.Leadership, 1);
				AddFocusSafe(hero, DefaultSkills.Tactics, 1);

				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Base stats fallback applied.");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] ApplyBaseStatsFallback failed — hero may have zero stats.");
			}
		}

		/// <summary>
		/// Hero attribute'unu reflection ile güvenli şekilde set eder.
		/// </summary>
		private static void SetAttributeSafe(Hero hero, string attributeName, int value)
		{
			try
			{
				var enumType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.Name == "CharacterAttributesEnum");
				
				if (enumType == null) return;
				
				object enumValue = null;
				try { enumValue = Enum.Parse(enumType, attributeName); } catch { return; }
				
				var method = typeof(Hero).GetMethod("SetAttributeValue", new[] { enumType, typeof(int) });
				if (method != null)
				{
					method.Invoke(hero, new object[] { enumValue, value });
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] SetAttributeSafe failed for {attr}", attributeName);
			}
		}

		/// <summary>
		/// Hero skill'ini reflection ile güvenli şekilde set eder.
		/// </summary>
		private static void SetSkillSafe(Hero hero, SkillObject skill, int value)
		{
			try
			{
				var heroDeveloper = hero.HeroDeveloper;
				if (heroDeveloper == null) return;
				
				// Method isimlerini dene: SetSkillLevel, ChangeSkillLevel, vb.
				var methods = new[] { "SetSkillLevel", "ChangeSkillLevel", "SetSkillValue", "AddSkillXp" };
				foreach (var methodName in methods)
				{
					var method = heroDeveloper.GetType().GetMethod(methodName, new[] { typeof(SkillObject), typeof(int) });
					if (method != null)
					{
						method.Invoke(heroDeveloper, new object[] { skill, value });
						return;
					}
				}
				
				// Fallback: doğrudan Hero üzerinden set dene
				var heroMethod = typeof(Hero).GetMethod("SetSkillValue", new[] { typeof(SkillObject), typeof(int) });
				if (heroMethod != null)
				{
					heroMethod.Invoke(hero, new object[] { skill, value });
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] SetSkillSafe failed for {skill}", skill?.Name?.ToString() ?? "null");
			}
		}

		/// <summary>
		/// Focus point'i reflection ile güvenli şekilde ekler.
		/// </summary>
		private static void AddFocusSafe(Hero hero, SkillObject skill, int count)
		{
			try
			{
				var heroDeveloper = hero.HeroDeveloper;
				if (heroDeveloper == null) return;
				
				var method = heroDeveloper.GetType().GetMethod("AddFocus", new[] { typeof(SkillObject), typeof(int) });
				if (method != null)
				{
					method.Invoke(heroDeveloper, new object[] { skill, count });
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] AddFocusSafe failed for {skill}", skill?.Name?.ToString() ?? "null");
			}
		}

		/// <summary>
		/// Hero'nun mevcut stat ve skill seviyelerini loglar (debug için).
		/// </summary>
		private static void LogHeroStats(Hero hero, string context)
		{
			try
			{
				var sb = new System.Text.StringBuilder();
				sb.AppendLine($"[COOP-CC] Hero stats {context}:");
				sb.AppendLine($"  Name: {hero.Name}");
				sb.AppendLine($"  Level: {hero.Level}");
				sb.AppendLine($"  HitPoints: {hero.HitPoints}/{hero.CharacterObject.MaxHitPoints()}");
				sb.AppendLine($"  Age: {hero.Age}");
				sb.AppendLine($"  Gold: {hero.Gold}");
				
				// Attribute'lar — reflection ile safe erişim (versiyon farklılıkları için)
				sb.AppendLine($"  Vigor: {GetAttributeSafe(hero, "Vigor")}");
				sb.AppendLine($"  Control: {GetAttributeSafe(hero, "Control")}");
				sb.AppendLine($"  Endurance: {GetAttributeSafe(hero, "Endurance")}");
				sb.AppendLine($"  Cunning: {GetAttributeSafe(hero, "Cunning")}");
				sb.AppendLine($"  Social: {GetAttributeSafe(hero, "Social")}");
				sb.AppendLine($"  Intelligence: {GetAttributeSafe(hero, "Intelligence")}");

				// Temel skill'ler — GetSkillValue doğrudan int döndürür
				sb.AppendLine($"  OneHanded: {hero.GetSkillValue(DefaultSkills.OneHanded)}");
				sb.AppendLine($"  Riding: {hero.GetSkillValue(DefaultSkills.Riding)}");
				sb.AppendLine($"  Leadership: {hero.GetSkillValue(DefaultSkills.Leadership)}");
				sb.AppendLine($"  Steward: {hero.GetSkillValue(DefaultSkills.Steward)}");
				sb.AppendLine($"  Trade: {hero.GetSkillValue(DefaultSkills.Trade)}");
				sb.AppendLine($"  Medicine: {hero.GetSkillValue(DefaultSkills.Medicine)}");
				sb.AppendLine($"  Engineering: {hero.GetSkillValue(DefaultSkills.Engineering)}");
				sb.AppendLine($"  Tactics: {hero.GetSkillValue(DefaultSkills.Tactics)}");

				CoopCharacterCreationBehavior.Logger.Info(sb.ToString());
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] LogHeroStats failed (non-critical).");
			}
		}

		private static void ApplyBanner(Hero hero, CharacterCreationContent content)
		{
			try
			{
				Banner selectedBanner = content.SelectedBanner;
				bool flag = selectedBanner == null;
				if (flag)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] SelectedBanner is null — skipping banner apply.");
				}
				else
				{
					Clan clan = hero.Clan;
					bool flag2 = clan == null;
					if (flag2)
					{
						CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] Hero has no clan — cannot apply banner.");
					}
					else
					{
						clan.Banner = selectedBanner;
						CoopCharacterCreationBehavior.Logger.Info<TextObject>("[COOP-CC] Banner applied to clan '{c}'.", clan.Name);
					}
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] ApplyBanner failed.");
			}
		}

		// Token: 0x060004F6 RID: 1270 RVA: 0x000117E0 File Offset: 0x0000F9E0
		private static void AssignClan(Hero hero)
		{
			try
			{
				Clan playerClan = Clan.PlayerClan;
				bool flag = playerClan != null;
				if (flag)
				{
					hero.Clan = playerClan;
					CoopCharacterCreationBehavior.Logger.Info<TextObject>("[COOP-CC] Hero assigned to player clan '{c}'.", playerClan.Name);
				}
				else
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] Clan.PlayerClan is null — hero has no clan.");
				}
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] AssignClan failed.");
			}
		}

		/// <summary>
		/// Client process'inde yarattığımız hero'yu Hero.MainHero ve CharacterObject.PlayerCharacter olarak set eder.
		/// Bu değişiklik SADECE client'ın kendi process'ini etkiler — sync edilmez.
		/// Böylece client kendi UI'ını, inventory'sini, stat ekranını kendi hero'suyla görür.
		/// </summary>
		private static void TrySetClientMainHero(Hero hero, bool showMessage = true)
		{
			try
			{
				if (hero == null)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] MainHero swap skipped: hero is null.");
					return;
				}
				MobileParty party = hero.PartyBelongedTo;
				if (party == null)
				{
					CoopCharacterCreationBehavior.Logger.Warn("[COOP-CC] MainHero swap skipped: hero '{id}' has no party.", hero.StringId);
					return;
				}
				LocalPlayerContext.ApplyClientHeroAndParty(hero, party, showMessage);
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] TrySetClientMainHero failed.");
			}
		}

		/// <summary>
		/// Hero'yu host'un yanında spawn et. SandBoxGameManager karakter oluşturma ekranını açtıktan sonra çağrılır.
		/// </summary>
		public void SpawnHeroNearHost(Hero hero)
		{
			try
			{
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] SpawnHeroNearHost: Moving hero '{hero}' near host...", hero.Name);
				
				// Host pozisyonunu bul (şimdilik MainParty pozisyonunu kullan)
				var mainParty = MobileParty.MainParty;
				if (mainParty == null)
				{
					CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] MainParty is null — cannot spawn near host.");
					return;
				}
				
				// Hero'nun party'sini host'un yanına taşı
				var heroParty = hero.PartyBelongedTo;
				if (heroParty != null)
				{
					heroParty.Position = mainParty.Position;
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Hero party moved to host position: {pos}", mainParty.Position);
				}
				else
				{
					// Hero party'si yoksa oluştur
					CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] Creating new party for hero at host position...");
					var newParty = MobilePartyHelper.SpawnLordParty(hero, mainParty.Position, 1f);
					if (newParty != null)
					{
						CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] New party created at host position.");
					}
					else
					{
						CoopCharacterCreationBehavior.Logger.Error("[COOP-CC] Failed to create party for hero.");
					}
				}
				
				// Hero'yu main hero olarak set et
				TrySetClientMainHero(hero);
				
				TaleWorlds.Library.InformationManager.DisplayMessage(
					new TaleWorlds.Library.InformationMessage(
						$"[COOP] {hero.Name} host'un yanında spawn oldu!",
						TaleWorlds.Library.Color.FromUint(0x00FF88u)));
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Error(ex, "[COOP-CC] SpawnHeroNearHost failed.");
			}
		}

		/// <summary>
		/// Save içinde önceki oturumdan kalan coop client hero'sunu arar.
		/// Bulunarsa karakter oluşturma ekranı açılmaz — mevcut hero doğrudan kullanılır.
		/// </summary>
		private static TaleWorlds.CampaignSystem.Hero FindExistingClientHero()
		{
			try
			{
				foreach (var hero in TaleWorlds.CampaignSystem.Hero.AllAliveHeroes)
				{
					if (hero.StringId != null && hero.StringId.StartsWith("coop_p2_"))
					{
						CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] FindExistingClientHero: '{id}' bulundu.", hero.StringId);
						return hero;
					}
				}
				CoopCharacterCreationBehavior.Logger.Info("[COOP-CC] FindExistingClientHero: coop_p2_ hero bulunamadı (ilk katılım).");
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] FindExistingClientHero hata verdi.");
			}
			return null;
		}

		/// <summary>
		/// Hero attribute değerini reflection ile güvenli şekilde alır.
		/// CharacterAttributesEnum versiyon farklılıklarına karşı koruma sağlar.
		/// </summary>
		private static int GetAttributeSafe(Hero hero, string attributeName)
		{
			try
			{
				// 1. CharacterAttributesEnum tipini bul
				var enumType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.Name == "CharacterAttributesEnum");
				
				if (enumType == null)
				{
					return -1; // Enum tipi bulunamadı
				}
				
				// 2. Enum değerini parse et (örn: Vigor)
				object enumValue = null;
				try
				{
					enumValue = Enum.Parse(enumType, attributeName);
				}
				catch
				{
					return -2; // Enum değeri bulunamadı
				}
				
				// 3. Hero.GetAttributeValue metodunu reflection ile çağır
				var method = typeof(Hero).GetMethod("GetAttributeValue", new[] { enumType });
				if (method != null)
				{
					var result = method.Invoke(hero, new[] { enumValue });
					return result != null ? (int)result : -3;
				}
				
				return -4; // Metod bulunamadı
			}
			catch (Exception ex)
			{
				CoopCharacterCreationBehavior.Logger.Warn(ex, "[COOP-CC] GetAttributeSafe failed for {attr}", attributeName);
				return -99;
			}
		}

		// Token: 0x04000275 RID: 629
		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		private CharacterCreationState activeCharacterCreationState;

		private Hero pendingHero;

		private string originalMainHeroData;

		private bool? originalChatBoxSetting;
	}
}
