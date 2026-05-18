using System;
using System.Collections.Generic;
using Coop.Game.Patch;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Save;

namespace Coop.Game
{
	// Token: 0x02000070 RID: 112
	public static class Extensions
	{
		// Token: 0x060001F8 RID: 504 RVA: 0x00007F48 File Offset: 0x00006148
		public static T GetGameModel<T>(this TaleWorlds.Core.Game game) where T : GameModel
		{
			foreach (GameModel gameModel in game.BasicModels.GetGameModels())
			{
				T t = gameModel as T;
				bool flag = t != null;
				if (flag)
				{
					return t;
				}
			}
			return default(T);
		}

		// Token: 0x060001F9 RID: 505 RVA: 0x00007FD0 File Offset: 0x000061D0
		public static bool IsPlayerControlled(this MobileParty party)
		{
			return CoopClient.Instance.GameState.IsPlayerControlledParty(party);
		}

		// Token: 0x060001FA RID: 506 RVA: 0x00007FF4 File Offset: 0x000061F4
		public static string ToFriendlyString(this SaveOutput save)
		{
			bool successful = save.Successful;
			string text;
			if (successful)
			{
				text = "Successful save.";
			}
			else
			{
				string text2 = "Errors during save:";
				for (int i = 0; i < save.Errors.Length; i++)
				{
					text2 = text2 + Environment.NewLine + string.Format("[{0}] {1}", i, save.Errors[i]);
				}
				text = text2;
			}
			return text;
		}

		// Token: 0x060001FB RID: 507 RVA: 0x00008060 File Offset: 0x00006260
		public static string ToFriendlyString(this LoadGameResult loadResult)
		{
			bool flag = !loadResult.LoadResult.Successful;
			string text;
			if (flag)
			{
				text = "Error during load.";
			}
			else
			{
				string text2 = "Loading successful.";
				bool flag2 = loadResult.ModuleCheckResults.Count > 0;
				if (flag2)
				{
					text2 += "Module missmatches in loaded file:";
					for (int i = 0; i < loadResult.ModuleCheckResults.Count; i++)
					{
						ModuleCheckResult moduleCheckResult = loadResult.ModuleCheckResults[i];
						text2 = text2 + Environment.NewLine + string.Format("[{0}] {1}: {2}.", i, moduleCheckResult.ModuleName, moduleCheckResult.Type);
					}
				}
				text = text2;
			}
			return text;
		}

		// Token: 0x060001FC RID: 508 RVA: 0x00008114 File Offset: 0x00006314
		public static byte[] GetBuffer(this InMemDriver driver)
		{
			return Utils.GetPrivateField<byte[]>(typeof(InMemDriver), "_data", driver);
		}

		// Token: 0x060001FD RID: 509 RVA: 0x0000813B File Offset: 0x0000633B
		public static void SetBuffer(this InMemDriver driver, byte[] buffer)
		{
			Utils.SetPrivateField(typeof(InMemDriver), "_data", driver, buffer);
		}

		// Token: 0x060001FE RID: 510 RVA: 0x00008158 File Offset: 0x00006358
		public static TValue Assert<TKey, TValue>(this IDictionary<TKey, TValue> dict, TKey key) where TValue : new()
		{
			TValue tvalue;
			bool flag = dict.TryGetValue(key, out tvalue);
			TValue tvalue2;
			if (flag)
			{
				tvalue2 = tvalue;
			}
			else
			{
				tvalue = new TValue();
				dict.Add(key, tvalue);
				tvalue2 = tvalue;
			}
			return tvalue2;
		}
	}
}
