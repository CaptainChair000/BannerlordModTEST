using System;
using System.Reflection;
using HarmonyLib;
using NLog;

namespace Coop.Game.Patch
{
	/// <summary>
	/// Crash açıklaması:
	///   MPChatVM.UpdateObjects(Game game, Mission mission) içinde:
	///     ChatBox gameHandler = _game.GetGameHandler&lt;ChatBox&gt;();
	///   → Game.GetGameHandler&lt;T&gt;() : return _gameEntitySystem.GetComponent&lt;T&gt;();
	///   → _gameEntitySystem null ise → NullReferenceException (IL offset 0x0060)
	///
	/// Neden olur:
	///   Save yükleme sırasında "Game.Current = this" constructor'da set edilir,
	///   ancak Game.Initialize() henüz çağrılmamıştır. Bu yüzden _gameEntitySystem null'dır.
	///   GauntletChatLogView global layer olarak her frame tik alır ve bu süreçte
	///   MPChatVM.UpdateObjects(Game.Current, Mission.Current) çağırır → crash.
	///
	/// Fix:
	///   UpdateObjects'e Harmony Prefix ekle: _gameEntitySystem null ise metodu skip et.
	/// </summary>
	public static class MPChatVMPatch
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		// Game._gameEntitySystem private field — Game.Initialize() sonrası set edilir
		private static FieldInfo s_gameEntitySystemField;

		public static void Apply(Harmony harmony)
		{
			try
			{
				var targetType = AccessTools.TypeByName(
					"TaleWorlds.MountAndBlade.ViewModelCollection.Multiplayer.MPChatVM");
				if (targetType == null)
				{
					Logger.Warn("[MPChatVMPatch] MPChatVM tipi bulunamadı — patch atlanıyor.");
					return;
				}

				var method = AccessTools.Method(targetType, "UpdateObjects",
					new[] { typeof(TaleWorlds.Core.Game), typeof(TaleWorlds.MountAndBlade.Mission) });
				if (method == null)
				{
					Logger.Warn("[MPChatVMPatch] UpdateObjects(Game, Mission) metodu bulunamadı — patch atlanıyor.");
					return;
				}

				s_gameEntitySystemField = typeof(TaleWorlds.Core.Game).GetField(
					"_gameEntitySystem",
					BindingFlags.Instance | BindingFlags.NonPublic);

				if (s_gameEntitySystemField == null)
				{
					Logger.Warn("[MPChatVMPatch] Game._gameEntitySystem field bulunamadı — try-catch fallback aktif.");
				}

				var prefix = new HarmonyMethod(typeof(MPChatVMPatch), nameof(Prefix_UpdateObjects));
				harmony.Patch(method, prefix: prefix);
				Logger.Info("[MPChatVMPatch] MPChatVM.UpdateObjects null-guard patch edildi.");
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[MPChatVMPatch] Patch uygulanamadı — mod devam ediyor.");
			}
		}

		/// <summary>
		/// Returns false = skip original, true = run original.
		/// Game._gameEntitySystem null ise (Game.Initialize() çağrılmamış) → skip.
		/// </summary>
		private static bool Prefix_UpdateObjects(TaleWorlds.Core.Game game, TaleWorlds.MountAndBlade.Mission mission)
		{
			if (game == null)
				return true; // null game, orijinal kod yönetir

			// Reflection ile kontrol: _gameEntitySystem null → Initialize() çağrılmamış
			if (s_gameEntitySystemField != null)
			{
				try
				{
					if (s_gameEntitySystemField.GetValue(game) == null)
					{
						Logger.Debug("[MPChatVMPatch] Game._gameEntitySystem null (save loading) — UpdateObjects skip edildi.");
						return false;
					}
				}
				catch (Exception ex)
				{
					Logger.Warn(ex, "[MPChatVMPatch] _gameEntitySystem kontrol edilemedi — orijinal devam ediyor.");
				}
				return true;
			}

			// Fallback: field bulunamadıysa try-catch ile güvenli çalıştır
			// (orijinal metodu çalıştırmak yerine prefix'te try-catch koyamayız,
			//  bu nedenle skip edip sonraki frame'e bırakıyoruz)
			Logger.Debug("[MPChatVMPatch] Fallback: field null, frame skip.");
			return false;
		}
	}
}
