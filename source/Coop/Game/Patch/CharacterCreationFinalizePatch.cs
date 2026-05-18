using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Coop.Game.Behaviour;
using HarmonyLib;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Coop.Game.Patch
{
	[HarmonyPatch(typeof(CharacterCreationState), "FinalizeCharacterCreationState")]
	public static class CharacterCreationFinalizePatch
	{
		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
		private static readonly HashSet<CharacterCreationState> PendingStates = new HashSet<CharacterCreationState>();
		private static readonly object PendingLock = new object();

		internal static bool IsDeferredFinalizeActive
		{
			get
			{
				lock (PendingLock)
				{
					return PendingStates.Count > 0;
				}
			}
		}

		[HarmonyPrefix]
		private static bool Prefix(CharacterCreationState __instance)
		{
			try
			{
				if (!ShouldUseCoopFinalize(__instance))
				{
					return true;
				}

				lock (PendingLock)
				{
					if (PendingStates.Contains(__instance))
					{
						Logger.Warn("[COOP-CC] FinalizeCharacterCreationState already pending; skipping duplicate native finalize.");
						return false;
					}

					PendingStates.Add(__instance);
				}

				Logger.Info("[COOP-CC] Intercepted client CharacterCreation finalize; deferring MapState push to a clean tick.");
				TryEnableLoadingWindow();
				QueueOnMainThread(() => PrepareCharacterCreationExit(__instance));
				return false;
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Finalize patch failed before scheduling; falling back to native finalize.");
				return true;
			}
		}

		private static bool ShouldUseCoopFinalize(CharacterCreationState state)
		{
			try
			{
				return state != null
					&& CoopClient.Instance != null
					&& CoopClient.Instance.IsClientRole
					&& CoopCharacterCreationBehavior.Instance != null;
			}
			catch
			{
				return false;
			}
		}

		private static void PrepareCharacterCreationExit(CharacterCreationState state)
		{
			try
			{
				GameStateManager gameStateManager = TaleWorlds.Core.Game.Current?.GameStateManager ?? GameStateManager.Current;
				if (gameStateManager == null)
				{
					Logger.Error("[COOP-CC] Safe finalize failed: GameStateManager is null.");
					ForgetPending(state);
					return;
				}

				Logger.Info("[COOP-CC] Safe finalize step 1: notify handlers and close CharacterCreationState.");
				gameStateManager.UnregisterActiveStateDisableRequest(state);

				NotifyCharacterCreationFinalized(state);

				if (TryPopCharacterCreationAndResumeExistingMap(gameStateManager, state))
				{
					Logger.Info("[COOP-CC] Existing MapState resume path selected; skipping ScreenManager.CleanScreens to keep the resumed MapScreen alive.");
					ScheduleOnMainThread(450, () => CompleteAfterExistingMapResume(state));
					return;
				}

				FinalizeAndRemoveCharacterCreationState(gameStateManager, state);
				TryCleanScreenManager();
				TaleWorlds.Library.Common.MemoryCleanupGC();
				ScheduleOnMainThread(250, () => PushMapStateAfterCharacterCreation(state));
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Safe finalize step 1 failed.");
				ForgetPending(state);
			}
		}

		private static void NotifyCharacterCreationFinalized(CharacterCreationState state)
		{
			try
			{
				state.Handler?.OnCharacterCreationFinalized();
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Character creation handler finalize failed.");
			}
		}

		private static bool TryPopCharacterCreationAndResumeExistingMap(GameStateManager gameStateManager, CharacterCreationState state)
		{
			try
			{
				if (!HasExistingMapStateBelow(gameStateManager, state))
				{
					Logger.Warn("[COOP-CC] No reusable MapState below CharacterCreationState; falling back to delayed MapState creation.");
					return false;
				}

				Logger.Info("[COOP-CC] Safe finalize step 1b: popping CharacterCreationState to resume existing MapState.");
				gameStateManager.PopState(state.Level);
				return true;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] Existing MapState resume failed; falling back to delayed MapState creation.");
				return false;
			}
		}

		private static bool HasExistingMapStateBelow(GameStateManager gameStateManager, CharacterCreationState state)
		{
			FieldInfo gameStatesField = AccessTools.Field(typeof(GameStateManager), "_gameStates");
			var gameStates = gameStatesField?.GetValue(gameStateManager) as System.Collections.IList;
			if (gameStates == null)
			{
				return false;
			}

			int stateIndex = gameStates.IndexOf(state);
			if (stateIndex <= 0)
			{
				return false;
			}

			for (int i = stateIndex - 1; i >= 0; i--)
			{
				object candidate = gameStates[i];
				if (candidate != null && candidate.GetType().Name == "MapState")
				{
					return true;
				}
			}

			return false;
		}

		private static void CompleteAfterExistingMapResume(CharacterCreationState state)
		{
			try
			{
				TryDisableLoadingWindow();
				PartyBase.MainParty?.SetVisualAsDirty();
				CampaignEventDispatcher.Instance.OnCharacterCreationIsOver();
				Logger.Info("[COOP-CC] Safe finalize completed; existing MapState resumed.");
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Existing MapState resume completion failed.");
			}
			finally
			{
				ForgetPending(state);
			}
		}

		private static void PushMapStateAfterCharacterCreation(CharacterCreationState state)
		{
			try
			{
				GameStateManager gameStateManager = TaleWorlds.Core.Game.Current?.GameStateManager ?? GameStateManager.Current;
				if (gameStateManager == null)
				{
					Logger.Error("[COOP-CC] Safe finalize failed: GameStateManager is null before MapState push.");
					return;
				}

				Logger.Info("[COOP-CC] Safe finalize step 2: creating MapState after CharacterCreationState cleanup.");
				MapState mapState = gameStateManager.CreateState<MapState>();
				gameStateManager.PushState(mapState, 0);
				TryDisableLoadingWindow();
				PartyBase.MainParty?.SetVisualAsDirty();
				CampaignEventDispatcher.Instance.OnCharacterCreationIsOver();
				Logger.Info("[COOP-CC] Safe finalize completed; MapState pushed.");
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Safe finalize MapState push failed.");
			}
			finally
			{
				ForgetPending(state);
			}
		}

		private static void ScheduleOnMainThread(int delayMs, Action action)
		{
			Task.Run(async delegate
			{
				if (delayMs > 0)
				{
					await Task.Delay(delayMs).ConfigureAwait(false);
				}
				GameLoopRunner.RunOnMainThread(action, false);
			});
		}

		private static void QueueOnMainThread(Action action)
		{
			Task.Run(delegate
			{
				GameLoopRunner.RunOnMainThread(action, false);
			});
		}

		private static void FinalizeAndRemoveCharacterCreationState(GameStateManager gameStateManager, CharacterCreationState state)
		{
			try
			{
				if (gameStateManager.ActiveState != state)
				{
					Logger.Warn("[COOP-CC] CharacterCreationState is no longer active during safe finalize. activeState={state}",
						gameStateManager.ActiveState?.GetType().Name ?? "null");
				}

				MethodInfo handleDeactivate = AccessTools.Method(typeof(GameState), "HandleDeactivate");
				MethodInfo handleFinalize = AccessTools.Method(typeof(GameState), "HandleFinalize");
				if (state.Activated)
				{
					handleDeactivate?.Invoke(state, null);
				}

				handleFinalize?.Invoke(state, null);

				FieldInfo gameStatesField = AccessTools.Field(typeof(GameStateManager), "_gameStates");
				var gameStates = gameStatesField?.GetValue(gameStateManager) as System.Collections.IList;
				if (gameStates != null && gameStates.Contains(state))
				{
					gameStates.Remove(state);
					Logger.Info("[COOP-CC] CharacterCreationState removed from GameStateManager before MapState creation.");
				}
				else
				{
					Logger.Warn("[COOP-CC] CharacterCreationState was not found in GameStateManager stack during cleanup.");
				}
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-CC] Failed to finalize/remove CharacterCreationState before MapState creation.");
				throw;
			}
		}

		private static void TryCleanScreenManager()
		{
			try
			{
				Type screenManagerType = AccessTools.TypeByName("TaleWorlds.ScreenSystem.ScreenManager");
				MethodInfo cleanScreens = AccessTools.Method(screenManagerType, "CleanScreens");
				cleanScreens?.Invoke(null, null);
				Logger.Info("[COOP-CC] ScreenManager.CleanScreens invoked before MapState creation.");
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] ScreenManager.CleanScreens failed; continuing with delayed MapState push.");
			}
		}

		private static void TryEnableLoadingWindow()
		{
			try
			{
				Type loadingWindowType = AccessTools.TypeByName("TaleWorlds.Engine.LoadingWindow")
					?? AccessTools.TypeByName("TaleWorlds.MountAndBlade.View.LoadingWindow");
				MethodInfo enableMethod = AccessTools.Method(loadingWindowType, "EnableGlobalLoadingWindow");
				enableMethod?.Invoke(null, null);
			}
			catch (Exception ex)
			{
				Logger.Debug(ex, "[COOP-CC] EnableGlobalLoadingWindow failed.");
			}
		}

		private static void TryDisableLoadingWindow()
		{
			try
			{
				Type loadingWindowType = AccessTools.TypeByName("TaleWorlds.Engine.LoadingWindow")
					?? AccessTools.TypeByName("TaleWorlds.MountAndBlade.View.LoadingWindow");
				MethodInfo disableMethod = AccessTools.Method(loadingWindowType, "DisableGlobalLoadingWindow");
				disableMethod?.Invoke(null, null);
			}
			catch (Exception ex)
			{
				Logger.Debug(ex, "[COOP-CC] DisableGlobalLoadingWindow failed.");
			}
		}

		private static void ForgetPending(CharacterCreationState state)
		{
			lock (PendingLock)
			{
				PendingStates.Remove(state);
			}
		}
	}
}
