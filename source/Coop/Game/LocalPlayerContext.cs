using System;
using System.Reflection;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Coop.Game
{
	internal static class LocalPlayerContext
	{
		public static void ApplyClientHeroAndParty(Hero hero, MobileParty party, bool showMessage = true)
		{
			if (hero == null)
			{
				throw new ArgumentNullException("hero");
			}
			if (party == null)
			{
				throw new ArgumentNullException("party");
			}
			if (TaleWorlds.Core.Game.Current == null || Campaign.Current == null)
			{
				Logger.Warn("[COOP] Local player context skipped: game or campaign is not ready.");
				return;
			}
			if (hero.CharacterObject == null)
			{
				Logger.Warn("[COOP] Local player context skipped: hero '{id}' has no CharacterObject.", hero.StringId);
				return;
			}

			TaleWorlds.Core.Game.Current.PlayerTroop = hero.CharacterObject;
			MarkAsHumanPlayerCharacter(hero);
			SetCampaignMainParty(party);
			if (party.Party != null)
			{
				party.Party.SetAsCameraFollowParty();
				party.Party.SetVisualAsDirty();
			}

			Logger.Info("[COOP] Local player context applied: hero={hero}, party={party}.", hero.StringId, party.Name);
			if (showMessage)
			{
				InformationManager.DisplayMessage(new InformationMessage(
					string.Format("[COOP] Local player party ready: {0}", party.Name),
					Color.FromUint(0x00FF88u)));
			}
		}

		private static void SetCampaignMainParty(MobileParty party)
		{
			Campaign campaign = Campaign.Current;
			if (campaign.MainParty == party)
			{
				return;
			}

			PropertyInfo property = typeof(Campaign).GetProperty("MainParty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			MethodInfo setter = property != null ? property.GetSetMethod(true) : null;
			if (setter != null)
			{
				setter.Invoke(campaign, new object[] { party });
				return;
			}

			FieldInfo backingField = typeof(Campaign).GetField("<MainParty>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
			if (backingField != null)
			{
				backingField.SetValue(campaign, party);
				return;
			}

			throw new MissingFieldException(typeof(Campaign).FullName, "MainParty");
		}

		private static void MarkAsHumanPlayerCharacter(Hero hero)
		{
			try
			{
				FieldInfo isHumanField = hero.CharacterObject.GetType().GetField("_isHumanPlayerCharacter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
				if (isHumanField != null)
				{
					isHumanField.SetValue(hero.CharacterObject, true);
				}
			}
			catch (Exception ex)
			{
				Logger.Debug(ex, "[COOP] Local player context could not mark CharacterObject as human player.");
			}
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
