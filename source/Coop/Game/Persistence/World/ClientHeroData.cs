using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using MBHero = TaleWorlds.CampaignSystem.Hero;

namespace Coop.Game.Persistence.World
{
	public static class ClientHeroData
	{
		public const int StartingGold = 1000;
		public const int StartingGrain = 30;
		public const int ChunkSize = 48;

		private static FieldInfo HeroHealthField;
		private static bool HeroHealthFieldResolved;

		public static string CaptureFromHero(MBHero hero)
		{
			if (hero == null)
			{
				return string.Empty;
			}

			try
			{
				StringBuilder builder = new StringBuilder();
				Append(builder, "name64", EncodeText(hero.Name != null ? hero.Name.ToString() : hero.StringId));
				Append(builder, "culture", hero.Culture != null ? hero.Culture.StringId : string.Empty);
				Append(builder, "female", hero.IsFemale ? "1" : "0");
				Append(builder, "level", hero.Level.ToString(CultureInfo.InvariantCulture));
				Append(builder, "gold", hero.Gold.ToString(CultureInfo.InvariantCulture));
				Append(builder, "hp", hero.HitPoints.ToString(CultureInfo.InvariantCulture));
				Append(builder, "body", hero.BodyProperties.ToString());
				Append(builder, "attrs", string.Join(",", Attributes.All.Select(a => a.StringId + ":" + hero.GetAttributeValue(a)).ToArray()));
				Append(builder, "skills", string.Join(",", Skills.All.Select(s => s.StringId + ":" + hero.GetSkillValue(s) + ":" + GetFocus(hero, s)).ToArray()));
				Append(builder, "traits", string.Join(",", TraitObject.All
					.Select(t => new KeyValuePair<TraitObject, int>(t, hero.GetTraitLevel(t)))
					.Where(p => p.Value != 0)
					.Select(p => p.Key.StringId + ":" + p.Value)
					.ToArray()));
				return builder.ToString();
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] ClientHeroData.CaptureFromHero failed.");
				return string.Empty;
			}
		}

		public static IEnumerable<string> SplitChunks(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				yield break;
			}

			for (int i = 0; i < value.Length; i += ChunkSize)
			{
				int length = Math.Min(ChunkSize, value.Length - i);
				yield return value.Substring(i, length);
			}
		}

		public static void ApplyToHero(MBHero hero, string data, bool applyName, bool ensureStartValues)
		{
			if (hero == null || string.IsNullOrEmpty(data))
			{
				return;
			}

			try
			{
				Dictionary<string, string> fields = ParseFields(data);
				string value;

				if (applyName && fields.TryGetValue("name64", out value))
				{
					string name = DecodeText(value);
					if (!string.IsNullOrEmpty(name))
					{
						hero.SetName(new TextObject(name, null), new TextObject(name, null));
					}
				}

				if (fields.TryGetValue("culture", out value))
				{
					CultureObject culture = ResolveCulture(value);
					if (culture != null)
					{
						hero.Culture = culture;
					}
				}

				if (fields.TryGetValue("female", out value))
				{
					hero.IsFemale = value == "1";
				}

				if (fields.TryGetValue("body", out value))
				{
					BodyProperties bodyProperties;
					if (BodyProperties.FromString(value, out bodyProperties))
					{
						hero.StaticBodyProperties = bodyProperties.StaticProperties;
						hero.Weight = bodyProperties.Weight;
						hero.Build = bodyProperties.Build;
					}
				}

				if (fields.TryGetValue("attrs", out value))
				{
					ApplyAttributes(hero, value);
				}

				if (fields.TryGetValue("skills", out value))
				{
					ApplySkills(hero, value);
				}

				if (fields.TryGetValue("traits", out value))
				{
					ApplyTraits(hero, value);
				}

				int parsed;
				if (fields.TryGetValue("level", out value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
				{
					hero.Level = Math.Max(1, parsed);
					if (hero.HeroDeveloper != null)
					{
						hero.HeroDeveloper.SetInitialLevel(hero.Level);
					}
				}

				if (fields.TryGetValue("gold", out value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
				{
					hero.Gold = ensureStartValues ? Math.Max(parsed, StartingGold) : Math.Max(0, parsed);
				}

				if (ensureStartValues)
				{
					SetHeroHitPoints(hero, GetFullHitPoints(hero));
				}
				else if (fields.TryGetValue("hp", out value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
				{
					SetHeroHitPoints(hero, Math.Max(1, Math.Min(parsed, GetFullHitPoints(hero))));
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] ClientHeroData.ApplyToHero failed for hero '{id}'.", hero.StringId);
			}
		}

		public static void ApplyStartingResources(MBHero hero, MobileParty party, bool ensureOnMap = false, bool forceFullHitPoints = true)
		{
			try
			{
				if (hero != null)
				{
					if (hero.Gold < StartingGold)
					{
						hero.ChangeHeroGold(StartingGold - hero.Gold);
					}
					hero.Gold = Math.Max(hero.Gold, StartingGold);
					if (forceFullHitPoints)
					{
						SetHeroHitPoints(hero, GetFullHitPoints(hero));
						if (!hero.IsHealthFull())
						{
							SetHeroHitPoints(hero, GetFullHitPoints(hero));
						}
					}
					if (hero.HeroState == MBHero.CharacterStates.NotSpawned || hero.HeroState == MBHero.CharacterStates.Released || hero.HeroState == MBHero.CharacterStates.Fugitive)
					{
						hero.ChangeState(MBHero.CharacterStates.Active);
					}
				}

				bool partyMatchesHero = party == null || hero == null || party.LeaderHero == null || party.LeaderHero == hero;
				if (partyMatchesHero)
				{
					EnsureHeroInParty(hero, party, forceFullHitPoints);
					if (ensureOnMap)
					{
						EnsurePartyOnMap(party);
					}
				}
				else
				{
					Logger.Debug("[COOP] Starting resources skipped party roster sync: hero={hero}, party={party}, leader={leader}.",
						hero.StringId,
						party.Name,
						party.LeaderHero != null ? party.LeaderHero.StringId : "null");
				}

				if (party != null && party.ItemRoster != null && DefaultItems.Grain != null)
				{
					int currentGrain = party.ItemRoster.GetItemNumber(DefaultItems.Grain);
					if (currentGrain < StartingGrain)
					{
						party.ItemRoster.AddToCounts(DefaultItems.Grain, StartingGrain - currentGrain);
					}
				}

				if (partyMatchesHero)
				{
					RefreshPartyIdentity(party, hero);
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] ClientHeroData.ApplyStartingResources failed.");
			}
		}

		public static void EnsureHeroInParty(MBHero hero, MobileParty party, bool repairHitPoints = true)
		{
			if (hero == null || party == null || hero.CharacterObject == null || party.MemberRoster == null)
			{
				return;
			}

			try
			{
				if (party.LeaderHero != null && party.LeaderHero != hero)
				{
					Logger.Debug("[COOP] Hero roster repair skipped: hero={hero}, party={party}, leader={leader}.",
						hero.StringId,
						party.Name,
						party.LeaderHero.StringId);
					return;
				}

				int fullHitPoints = GetFullHitPoints(hero);
				if (repairHitPoints)
				{
					if (hero.HitPoints < fullHitPoints)
					{
						SetHeroHitPoints(hero, fullHitPoints);
					}
					if (!hero.IsHealthFull())
					{
						SetHeroHitPoints(hero, fullHitPoints);
					}
				}

				int index = party.MemberRoster.FindIndexOfTroop(hero.CharacterObject);
				if (index >= 0)
				{
					int number = party.MemberRoster.GetElementNumber(index);
					int woundedNumber = party.MemberRoster.GetElementWoundedNumber(index);
					bool corrected = false;
					if (number != 1)
					{
						party.MemberRoster.SetElementNumber(index, 1);
						corrected = true;
					}
					if (woundedNumber != 0)
					{
						party.MemberRoster.SetElementWoundedNumber(index, 0);
						corrected = true;
					}
					if (corrected)
					{
						Logger.Warn("[COOP] Repaired leader roster entry for '{hero}' in '{party}': number {oldNumber}->1, wounded {oldWounded}->0.",
							hero.StringId,
							party.Name,
							number,
							woundedNumber);
					}
				}
				else
				{
					party.MemberRoster.AddToCounts(hero.CharacterObject, 1, true, 0);
					Logger.Warn("[COOP] Repaired missing leader roster entry for '{hero}' in '{party}'.", hero.StringId, party.Name);
				}

				RepairRosterCachedTotals(party.MemberRoster, party);
				if (party.LeaderHero == hero && party.Party != null)
				{
					party.Party.SetVisualAsDirty();
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] ClientHeroData.EnsureHeroInParty failed.");
			}
		}

		public static void EnsurePartyOnMap(MobileParty party)
		{
			if (party == null)
			{
				return;
			}

			try
			{
				if (party.CurrentSettlement != null)
				{
					TextObject settlementName = party.CurrentSettlement.Name;
					LeaveSettlementAction.ApplyForParty(party);
					Logger.Info("[COOP] Moved player party '{party}' out of settlement '{settlement}'.", party.Name, settlementName);
				}
				if (PlayerEncounter.Current != null && PlayerEncounter.EncounterSettlement != null)
				{
					PlayerEncounter.LeaveSettlement();
					Logger.Info("[COOP] Closed active settlement encounter for player party '{party}'.", party.Name);
				}
				party.IsActive = true;
				party.IsVisible = true;
				party.SetMoveModeHold();
				party.Party?.SetVisualAsDirty();
				if (party.Party != null)
				{
					party.Party.OnVisibilityChanged(true);
					CampaignEventDispatcher.Instance.OnMapInteractableCreated(party.Party);
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] EnsurePartyOnMap failed for '{party}'.", party.Name);
			}
		}

		public static int GetFullHitPoints(MBHero hero)
		{
			if (hero == null)
			{
				return 1;
			}
			int heroMax = hero.MaxHitPoints;
			int characterMax = hero.CharacterObject != null ? hero.CharacterObject.MaxHitPoints() : 0;
			return Math.Max(1, Math.Max(heroMax, characterMax));
		}

		public static void SetHeroHitPoints(MBHero hero, int hitPoints)
		{
			if (hero == null)
			{
				return;
			}

			int fullHitPoints = GetFullHitPoints(hero);
			int clampedHitPoints = Math.Max(1, Math.Min(hitPoints, fullHitPoints));
			try
			{
				FieldInfo healthField = GetHeroHealthField();
				if (healthField != null)
				{
					int oldHitPoints = hero.HitPoints;
					healthField.SetValue(hero, clampedHitPoints);
					if (oldHitPoints != clampedHitPoints)
					{
						Logger.Debug("[COOP] Hero HP forced directly: {hero} {old}->{current}/{max}.",
							hero.StringId,
							oldHitPoints,
							hero.HitPoints,
							fullHitPoints);
					}
					return;
				}

				hero.HitPoints = clampedHitPoints;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Direct hero HP write failed for '{hero}', falling back to property setter.", hero.StringId);
				hero.HitPoints = clampedHitPoints;
			}
		}

		private static FieldInfo GetHeroHealthField()
		{
			if (HeroHealthFieldResolved)
			{
				return HeroHealthField;
			}

			HeroHealthField = typeof(MBHero).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic)
				?? typeof(MBHero).GetField("_hitPoints", BindingFlags.Instance | BindingFlags.NonPublic);
			HeroHealthFieldResolved = true;
			if (HeroHealthField == null)
			{
				Logger.Warn("[COOP] Hero health backing field not found; HP writes will use property setter.");
			}
			return HeroHealthField;
		}

		private static void RepairRosterCachedTotals(TroopRoster roster, MobileParty party)
		{
			if (roster == null)
			{
				return;
			}

			try
			{
				int totalRegulars = 0;
				int totalWoundedRegulars = 0;
				int totalHeroes = 0;
				int totalWoundedHeroes = 0;

				for (int i = 0; i < roster.Count; i++)
				{
					TroopRosterElement element = roster.GetElementCopyAtIndex(i);
					CharacterObject character = element.Character;
					if (character == null)
					{
						continue;
					}

					int number = Math.Max(0, element.Number);
					int wounded = Math.Max(0, Math.Min(element.WoundedNumber, number));
					if (character.IsHero)
					{
						totalHeroes += number;
						if (character.HeroObject != null && character.HeroObject.IsWounded)
						{
							totalWoundedHeroes += number;
						}
					}
					else
					{
						totalRegulars += number;
						totalWoundedRegulars += wounded;
					}
				}

				int oldTotalRegulars = roster.TotalRegulars;
				int oldTotalWoundedRegulars = roster.TotalWoundedRegulars;
				int oldTotalHeroes = roster.TotalHeroes;
				int oldTotalWoundedHeroes = roster.TotalWoundedHeroes;
				bool changed = oldTotalRegulars != totalRegulars
					|| oldTotalWoundedRegulars != totalWoundedRegulars
					|| oldTotalHeroes != totalHeroes
					|| oldTotalWoundedHeroes != totalWoundedHeroes;

				SetTroopRosterField(roster, "_totalRegulars", totalRegulars);
				SetTroopRosterField(roster, "_totalWoundedRegulars", totalWoundedRegulars);
				SetTroopRosterField(roster, "_totalHeroes", totalHeroes);
				SetTroopRosterField(roster, "_totalWoundedHeroes", totalWoundedHeroes);

				if (changed)
				{
					roster.UpdateVersion();
					Logger.Warn("[COOP] Rebuilt roster totals for '{party}': regs {oldRegs}->{regs}, woundedRegs {oldWRegs}->{wRegs}, heroes {oldHeroes}->{heroes}, woundedHeroes {oldWHeroes}->{wHeroes}, healthy={healthy}.",
						party != null ? party.Name.ToString() : "unknown",
						oldTotalRegulars,
						totalRegulars,
						oldTotalWoundedRegulars,
						totalWoundedRegulars,
						oldTotalHeroes,
						totalHeroes,
						oldTotalWoundedHeroes,
						totalWoundedHeroes,
						roster.TotalHealthyCount);
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Failed to rebuild roster cached totals.");
			}
		}

		private static void SetTroopRosterField(TroopRoster roster, string fieldName, int value)
		{
			FieldInfo field = typeof(TroopRoster).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
			if (field != null)
			{
				field.SetValue(roster, value);
			}
		}

		public static void RefreshPartyIdentity(MobileParty party, MBHero hero)
		{
			if (party == null || hero == null)
			{
				return;
			}

			try
			{
				TextObject partyName = null;
				if (hero.CharacterObject != null)
				{
					partyName = GameTexts.FindText("str_lord_party_name");
					if (partyName != null)
					{
						partyName.SetCharacterProperties("TROOP", hero.CharacterObject);
						partyName.SetTextVariable("IS_LORDPARTY", 1);
					}
				}

				if (party.Party != null)
				{
					party.Party.SetCustomName(partyName ?? hero.Name ?? new TextObject("Coop Player", null));
					party.Party.SetVisualAsDirty();
				}
				if (party.PartyComponent != null)
				{
					party.PartyComponent.ClearCachedName();
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] ClientHeroData.RefreshPartyIdentity failed.");
			}
		}

		private static void Append(StringBuilder builder, string key, string value)
		{
			builder.Append(key);
			builder.Append('=');
			builder.Append(value ?? string.Empty);
			builder.Append('\n');
		}

		private static Dictionary<string, string> ParseFields(string data)
		{
			Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
			string[] lines = data.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				int index = lines[i].IndexOf('=');
				if (index <= 0)
				{
					continue;
				}
				result[lines[i].Substring(0, index)] = lines[i].Substring(index + 1);
			}
			return result;
		}

		private static void ApplyAttributes(MBHero hero, string value)
		{
			if (hero.HeroDeveloper == null || string.IsNullOrEmpty(value))
			{
				return;
			}

			foreach (string entry in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] parts = entry.Split(':');
				int parsed;
				if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
				{
					continue;
				}

				CharacterAttribute attribute = Attributes.All.FirstOrDefault(a => string.Equals(a.StringId, parts[0], StringComparison.OrdinalIgnoreCase));
				if (attribute == null)
				{
					continue;
				}

				int current = hero.GetAttributeValue(attribute);
				if (current < parsed)
				{
					hero.HeroDeveloper.AddAttribute(attribute, parsed - current, false);
				}
				else if (current > parsed)
				{
					hero.HeroDeveloper.RemoveAttribute(attribute, current - parsed);
				}
			}
		}

		private static void ApplySkills(MBHero hero, string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return;
			}

			foreach (string entry in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] parts = entry.Split(':');
				int skillValue;
				if (parts.Length < 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out skillValue))
				{
					continue;
				}

				SkillObject skill = Skills.All.FirstOrDefault(s => string.Equals(s.StringId, parts[0], StringComparison.OrdinalIgnoreCase));
				if (skill == null)
				{
					continue;
				}

				hero.SetSkillValue(skill, skillValue);
				if (hero.HeroDeveloper != null)
				{
					hero.HeroDeveloper.InitializeSkillXp(skill);
				}

				int focusValue;
				if (parts.Length >= 3 && hero.HeroDeveloper != null && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out focusValue))
				{
					int currentFocus = hero.HeroDeveloper.GetFocus(skill);
					if (currentFocus < focusValue)
					{
						hero.HeroDeveloper.AddFocus(skill, focusValue - currentFocus, false);
					}
					else if (currentFocus > focusValue)
					{
						hero.HeroDeveloper.RemoveFocus(skill, currentFocus - focusValue);
					}
				}
			}
		}

		private static void ApplyTraits(MBHero hero, string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return;
			}

			foreach (string entry in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] parts = entry.Split(':');
				int parsed;
				if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
				{
					continue;
				}

				TraitObject trait = TraitObject.All.FirstOrDefault(t => string.Equals(t.StringId, parts[0], StringComparison.OrdinalIgnoreCase));
				if (trait != null)
				{
					hero.SetTraitLevel(trait, parsed);
				}
			}
		}

		private static int GetFocus(MBHero hero, SkillObject skill)
		{
			return hero != null && hero.HeroDeveloper != null ? hero.HeroDeveloper.GetFocus(skill) : 0;
		}

		private static CultureObject ResolveCulture(string cultureStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(cultureStringId))
			{
				return null;
			}

			try
			{
				return Campaign.Current.ObjectManager.GetObject<CultureObject>(cultureStringId);
			}
			catch
			{
				return null;
			}
		}

		private static string EncodeText(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				value = "Coop Player";
			}
			return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
		}

		private static string DecodeText(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}
			try
			{
				return Encoding.UTF8.GetString(Convert.FromBase64String(value));
			}
			catch
			{
				return string.Empty;
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
