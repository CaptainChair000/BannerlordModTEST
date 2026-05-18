using System;
using System.Reflection;
using HarmonyLib;
using NLog;

namespace Coop.Game.Patch
{
	public static class CharacterCreationUiTickPatch
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
		private static readonly object ApplyLock = new object();
		private static readonly object LogLock = new object();
		private static bool OptionsStageTickPatched;
		private static bool StageViewEscapeMenuPatched;
		private static DateTime LastSkipLogUtc = DateTime.MinValue;

		public static void EnsureApplied()
		{
			Apply(new Harmony("com.TaleWorlds.MountAndBlade.Bannerlord.Coop.CharacterCreationUiTickPatch"));
		}

		public static void Apply(Harmony harmony)
		{
			lock (ApplyLock)
			{
				if (OptionsStageTickPatched && StageViewEscapeMenuPatched)
				{
					return;
				}

				int patchedCount = 0;
				PatchOptionsStageTick(harmony, ref patchedCount);
				PatchStageViewEscapeMenu(harmony, ref patchedCount);

				if (patchedCount > 0)
				{
					Logger.Info("[COOP-CC] CharacterCreation UI finalize tick guards applied. patchedCount={count}", patchedCount);
				}
				else if (!OptionsStageTickPatched || !StageViewEscapeMenuPatched)
				{
					Logger.Warn("[COOP-CC] CharacterCreation UI finalize tick guards are incomplete; missing targets will be retried later.");
				}
			}
		}

		private static void PatchOptionsStageTick(Harmony harmony, ref int patchedCount)
		{
			try
			{
				if (OptionsStageTickPatched)
				{
					return;
				}

				Type optionsStageViewType = AccessTools.TypeByName("SandBox.GauntletUI.CharacterCreation.CharacterCreationOptionsStageView");
				if (optionsStageViewType == null)
				{
					Logger.Warn("[COOP-CC] CharacterCreationOptionsStageView type not found; Tick guard skipped.");
					return;
				}

				MethodInfo tickMethod = AccessTools.Method(optionsStageViewType, "Tick", new[] { typeof(float) });
				if (tickMethod == null)
				{
					Logger.Warn("[COOP-CC] CharacterCreationOptionsStageView.Tick(float) not found; Tick guard skipped.");
					return;
				}

				HarmonyMethod prefix = new HarmonyMethod(typeof(CharacterCreationUiTickPatch), nameof(PrefixOptionsStageTick));
				harmony.Patch(tickMethod, prefix: prefix);
				OptionsStageTickPatched = true;
				patchedCount++;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] Failed to patch CharacterCreationOptionsStageView.Tick.");
			}
		}

		private static void PatchStageViewEscapeMenu(Harmony harmony, ref int patchedCount)
		{
			try
			{
				if (StageViewEscapeMenuPatched)
				{
					return;
				}

				Type stageViewBaseType = AccessTools.TypeByName("SandBox.View.CharacterCreation.CharacterCreationStageViewBase");
				if (stageViewBaseType == null)
				{
					Logger.Warn("[COOP-CC] CharacterCreationStageViewBase type not found; HandleEscapeMenu guard skipped.");
					return;
				}

				MethodInfo escapeMenuMethod = AccessTools.Method(stageViewBaseType, "HandleEscapeMenu");
				if (escapeMenuMethod == null)
				{
					Logger.Warn("[COOP-CC] CharacterCreationStageViewBase.HandleEscapeMenu not found; guard skipped.");
					return;
				}

				HarmonyMethod prefix = new HarmonyMethod(typeof(CharacterCreationUiTickPatch), nameof(PrefixHandleEscapeMenu));
				harmony.Patch(escapeMenuMethod, prefix: prefix);
				StageViewEscapeMenuPatched = true;
				patchedCount++;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] Failed to patch CharacterCreationStageViewBase.HandleEscapeMenu.");
			}
		}

		private static bool PrefixOptionsStageTick(object __instance)
		{
			try
			{
				if (!ShouldGuardFinalizedUi())
				{
					return true;
				}

				object characterLayer = GetMemberValue(__instance, "CharacterLayer")
					?? GetMemberValue(__instance, "<CharacterLayer>k__BackingField")
					?? GetMemberValue(__instance, "_characterLayer");
				if (characterLayer != null)
				{
					return true;
				}

				LogSkippedTick("[COOP-CC] Skipping CharacterCreationOptionsStageView.Tick because CharacterLayer is null during deferred finalize.");
				return false;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] CharacterCreationOptionsStageView.Tick guard failed; allowing native tick.");
				return true;
			}
		}

		private static bool PrefixHandleEscapeMenu(object[] __args)
		{
			try
			{
				if (!ShouldGuardFinalizedUi())
				{
					return true;
				}

				object screenLayer = __args != null && __args.Length > 1 ? __args[1] : null;
				if (screenLayer != null)
				{
					return true;
				}

				LogSkippedTick("[COOP-CC] Skipping CharacterCreationStageViewBase.HandleEscapeMenu because screenLayer is null during deferred finalize.");
				return false;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP-CC] CharacterCreationStageViewBase.HandleEscapeMenu guard failed; allowing native method.");
				return true;
			}
		}

		private static bool ShouldGuardFinalizedUi()
		{
			return CharacterCreationFinalizePatch.IsDeferredFinalizeActive;
		}

		private static object GetMemberValue(object instance, string memberName)
		{
			if (instance == null)
			{
				return null;
			}

			Type type = instance.GetType();
			PropertyInfo property = AccessTools.Property(type, memberName);
			if (property != null)
			{
				return property.GetValue(instance, null);
			}

			FieldInfo field = AccessTools.Field(type, memberName);
			return field != null ? field.GetValue(instance) : null;
		}

		private static void LogSkippedTick(string message)
		{
			lock (LogLock)
			{
				DateTime now = DateTime.UtcNow;
				if ((now - LastSkipLogUtc).TotalMilliseconds < 1000)
				{
					return;
				}

				LastSkipLogUtc = now;
				Logger.Debug(message);
			}
		}
	}
}
