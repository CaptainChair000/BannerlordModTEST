using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Ghost;
using Coop.Game.Persistence.Battle;
using Coop.Game.Persistence.Hero;
using Coop.Game.Persistence.Kingdom;
using Coop.Game.Persistence.Party;
using Coop.Game.Persistence.Settlement;
using Coop.Game.Persistence.World;
using Helpers;
using NLog;
using RailgunNet.Connection.Server;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Coop.Game.Persistence
{
	public class EntityManager
	{
		public EntityManager(RailServer server)
		{
			if (server == null)
			{
				throw new ArgumentNullException("server");
			}
			this.server = server;
			this.room = this.server.StartRoom();
			this.InitRoom(this.room);
			this.server.ClientAdded += this.OnClientAdded;
			this.server.ClientRemoved += this.OnClientRemoved;
		}

		private void InitRoom(RailServerRoom room)
		{
			EntityManager.Logger.Info("[COOP] EntityManager.InitRoom — starting entity registration.");
			try
			{
				room.AddNewEntity<WorldEntityServer>(null);
				EntityManager.Logger.Info("[COOP] WorldEntityServer registered.");
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Error(ex, "[COOP] InitRoom: failed to add WorldEntityServer.");
			}
			bool flag = Campaign.Current == null;
			if (flag)
			{
				EntityManager.Logger.Info("[COOP] No Campaign loaded — skipping party/hero/faction/settlement entity init (Sandbox/CustomBattle mode).");
			}
			else
			{
				EntityManager.Logger.Info("[COOP] Campaign loaded — registering campaign entities.");
				int num = 0;
				int skippedParties = 0;
				using (List<MobileParty>.Enumerator enumerator = Campaign.Current.MobileParties.GetEnumerator())
				{
					while (enumerator.MoveNext())
					{
						MobileParty party = enumerator.Current;
					if (!EntityManager.ShouldSyncParty(party)) { skippedParties++; continue; }
						try
						{
							MobilePartyEntityServer mobilePartyEntityServer = room.AddNewEntity<MobilePartyEntityServer>(delegate(MobilePartyEntityServer e)
							{
								MobilePartyIdentity.Fill(e.State, party);
							});
							this.parties.Add(party, mobilePartyEntityServer);
							num++;
						}
						catch (Exception ex2)
						{
							NLog.Logger logger = EntityManager.Logger;
							Exception ex3 = ex2;
							string text = "[COOP] InitRoom: failed to add MobilePartyEntityServer for party {p}.";
							object[] array = new object[1];
							int num2 = 0;
							MobileParty party2 = party;
							array[num2] = ((party2 != null) ? party2.Name : null);
							logger.Error(ex3, text, array);
						}
					}
				}
				EntityManager.Logger.Info("[COOP] Registered {n} mobile party entities. (skipped {s} bandit/militia/garrison/villager parties)", num, skippedParties);
				int num3 = 0;
				int skippedHeroes = 0;
				foreach (TaleWorlds.CampaignSystem.Hero hero in TaleWorlds.CampaignSystem.Hero.AllAliveHeroes)
				{
					if (!EntityManager.ShouldSyncHero(hero)) { skippedHeroes++; continue; }
					if (!EntityManager.IsValidStringId(hero.StringId))
					{
						EntityManager.Logger.Debug("[COOP] InitRoom: Hero with invalid StringId skipped.");
						skippedHeroes++;
						continue;
					}
					try
					{
						TaleWorlds.CampaignSystem.Hero heroCaptured = hero;
						ClientHeroData.ApplyStartingResources(heroCaptured, heroCaptured.PartyBelongedTo);
						HeroEntityServer heroEntityServer = room.AddNewEntity<HeroEntityServer>(delegate(HeroEntityServer e)
						{
							e.State.HeroStringId = heroCaptured.StringId;
							EntityManager.InitializeHeroEntityState(e, heroCaptured);
						});
						this.heroes.Add(hero, heroEntityServer);
						num3++;
					}
					catch (Exception ex4)
					{
						EntityManager.Logger.Error(ex4, "[COOP] InitRoom: failed to add HeroEntityServer for hero {h}.", new object[] { (hero != null) ? hero.Name : null });
					}
				}
				EntityManager.Logger.Info("[COOP] Registered {n} hero entities. (skipped {s} wanderer/prisoner heroes)", num3, skippedHeroes);
				int num4 = 0;
				HashSet<string> registeredStanceKeys = new HashSet<string>(StringComparer.Ordinal);
				foreach (IFaction faction in Campaign.Current.Factions)
				{
					IEnumerable<StanceLink> enumerable = null;
					try
					{
						enumerable = FactionHelper.GetStances(faction);
					}
					catch (Exception ex5)
					{
						EntityManager.Logger.Error(ex5, "[COOP] InitRoom: FactionHelper.GetStances failed for faction {f}.", new object[] { (faction != null) ? faction.Name : null });
						continue;
					}
					foreach (StanceLink stanceLink in enumerable)
					{
						try
						{
							bool flag2 = !this.stanceLinks.ContainsKey(stanceLink);
							if (flag2)
							{
								// Faction null/empty/"NULL" StringId ise sync etme — client'ta 'NULL'/'NULL' flood uyarısına neden olur
								bool f1Null = stanceLink.Faction1 == null;
								bool f2Null = stanceLink.Faction2 == null;
								string f1Id = SyncStringId.LogValue(stanceLink.Faction1?.StringId);
								string f2Id = SyncStringId.LogValue(stanceLink.Faction2?.StringId);
								bool f1Valid = EntityManager.IsValidStringId(stanceLink.Faction1?.StringId);
								bool f2Valid = EntityManager.IsValidStringId(stanceLink.Faction2?.StringId);

								if (!f1Valid || !f2Valid)
								{
									EntityManager.Logger.Debug("[COOP] InitRoom: Stancelink skipped (invalid faction: '{f1}'/'{f2}') - f1Null={f1n}, f2Null={f2n}, f1Valid={f1v}, f2Valid={f2v} - not adding to RailgunNet.", f1Id, f2Id, f1Null, f2Null, f1Valid, f2Valid);
									continue;
								}
								string f1 = stanceLink.Faction1.StringId;
								string f2 = stanceLink.Faction2.StringId;
								string stanceKey = EntityManager.GetStanceKey(f1, f2);
								if (!registeredStanceKeys.Add(stanceKey))
								{
									continue;
								}
								KingdomDiplomacyEntityServer kingdomDiplomacyEntityServer = room.AddNewEntity<KingdomDiplomacyEntityServer>(delegate(KingdomDiplomacyEntityServer e)
								{
									e.State.Faction1StringId = f1;
									e.State.Faction2StringId = f2;
								});
								this.stanceLinks.Add(stanceLink, kingdomDiplomacyEntityServer);
								num4++;
							}
						}
						catch (Exception ex6)
						{
							EntityManager.Logger.Error(ex6, "[COOP] InitRoom: failed to add KingdomDiplomacyEntityServer for stance {s}.", new object[] { stanceLink });
						}
					}
				}
				EntityManager.Logger.Info("[COOP] Registered {n} diplomacy stance entities.", num4);
				int num5 = 0;
				HashSet<string> registeredSettlementIds = new HashSet<string>(StringComparer.Ordinal);
				foreach (TaleWorlds.CampaignSystem.Settlements.Settlement settlement in Campaign.Current.Settlements)
				{
					try
					{
						string sid = settlement.StringId;
						if (!EntityManager.IsValidStringId(sid))
						{
							EntityManager.Logger.Debug("[COOP] InitRoom: Settlement skipped (invalid StringId: '{sid}') - not adding to RailgunNet.", SyncStringId.LogValue(sid));
							continue;
						}
						if (!registeredSettlementIds.Add(sid))
						{
							EntityManager.Logger.Debug("[COOP] InitRoom: Settlement skipped (duplicate StringId: '{sid}').", sid);
							continue;
						}
						TaleWorlds.CampaignSystem.Settlements.Settlement captured = settlement;
						SettlementEntityServer settlementEntityServer = room.AddNewEntity<SettlementEntityServer>(delegate(SettlementEntityServer e)
						{
							e.State.SettlementStringId = sid;
						});
						this.settlements[settlement] = settlementEntityServer;
						num5++;
					}
					catch (Exception ex7)
					{
						EntityManager.Logger.Error(ex7, "[COOP] InitRoom: failed to add SettlementEntityServer for {s}.", new object[] { (settlement != null) ? settlement.Name : null });
					}
				}
				EntityManager.Logger.Info("[COOP] Registered {n} settlement entities.", num5);
				try
				{
					CampaignEvents.OnPartyDisbandedEvent.AddNonSerializedListener(this, new Action<MobileParty, TaleWorlds.CampaignSystem.Settlements.Settlement>(this.OnPartyRemoved));
					CampaignEvents.MobilePartyCreated.AddNonSerializedListener(this, new Action<MobileParty>(this.OnPartyAdded));
					CampaignEvents.HeroCreated.AddNonSerializedListener(this, new Action<TaleWorlds.CampaignSystem.Hero, bool>(this.OnHeroCreated));
					CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, new Action<TaleWorlds.CampaignSystem.Hero, TaleWorlds.CampaignSystem.Hero, KillCharacterAction.KillCharacterActionDetail, bool>(this.OnHeroKilled));
					EntityManager.Logger.Info("[COOP] Campaign event listeners registered.");
				}
				catch (Exception ex8)
				{
					EntityManager.Logger.Error(ex8, "[COOP] InitRoom: failed to register campaign event listeners.");
				}
				EntityManager.Logger.Info("[COOP] EntityManager.InitRoom — complete. Parties={p} Heroes={h} Stances={s} Settlements={set}", new object[] { num, num3, num4, num5 });
			}
		}

		private void OnPartyRemoved(MobileParty party, TaleWorlds.CampaignSystem.Settlements.Settlement relatedSettlement)
		{
			this.QueueRailThreadAction(delegate
			{
				this.RemovePartyEntityIfPresent(party);
			});
		}

		private void OnPartyAdded(MobileParty party)
		{
			if (!EntityManager.ShouldSyncParty(party)) return;
			this.QueueRailThreadAction(delegate
			{
				this.AddPartyEntityIfMissing(party);
			});
		}

		private void OnHeroCreated(TaleWorlds.CampaignSystem.Hero hero, bool isByPlayerCharacter)
		{
			if (!EntityManager.ShouldSyncHero(hero) || !EntityManager.IsValidStringId(hero.StringId))
			{
				EntityManager.Logger.Debug("[COOP] OnHeroCreated: Hero skipped because StringId is invalid.");
				return;
			}
			this.QueueRailThreadAction(delegate
			{
				this.AddHeroEntityIfMissing(hero);
			});
		}

		private void OnHeroKilled(TaleWorlds.CampaignSystem.Hero hero, TaleWorlds.CampaignSystem.Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
		{
			this.QueueRailThreadAction(delegate
			{
				this.RemoveHeroEntityIfPresent(hero);
			});
		}

		private void OnClientAdded(RailServerPeer peer)
		{
			EntityManager.Logger.Info("[COOP] Rail peer added: {peer}. Waiting for client-ready hero payload before granting party control.", peer);
		}

		public void ClientReady(RailController sender, string heroStringId, string heroName, string cultureStringId, bool isFemale)
		{
			RailServerPeer peer = sender as RailServerPeer;
			if (peer == null)
			{
				EntityManager.Logger.Warn("[COOP] ClientReady ignored: sender is not a RailServerPeer.");
				return;
			}
			GameLoopRunner.RunOnMainThread(delegate
			{
				this.ClientReadyOnMainThread(peer, heroStringId, heroName, cultureStringId, isFemale);
			}, true);
		}

		public void ReceiveClientHeroDataChunk(RailController sender, string heroStringId, byte chunkIndex, byte chunkCount, string dataChunk)
		{
			heroStringId = this.ResolveClientHeroStringIdAlias(heroStringId);
			if (string.IsNullOrEmpty(heroStringId) || chunkCount == 0 || chunkIndex >= chunkCount)
			{
				EntityManager.Logger.Warn("[COOP] ClientHeroData chunk ignored: hero={hero}, index={index}, count={count}.", heroStringId, chunkIndex, chunkCount);
				return;
			}

			string completedPayload = null;
			lock (this.clientHeroDataLock)
			{
				ClientHeroDataBuffer buffer;
				if (!this.clientHeroDataBuffers.TryGetValue(heroStringId, out buffer) || buffer.ChunkCount != chunkCount)
				{
					buffer = new ClientHeroDataBuffer(chunkCount);
					this.clientHeroDataBuffers[heroStringId] = buffer;
				}
				buffer.Add(chunkIndex, dataChunk ?? string.Empty);
				EntityManager.Logger.Debug("[COOP] ClientHeroData chunk stored: hero={hero}, complete={complete}.", heroStringId, buffer.IsComplete);
				if (buffer.IsComplete)
				{
					completedPayload = buffer.Payload;
				}
			}

			if (completedPayload != null)
			{
				GameLoopRunner.RunOnMainThread(delegate
				{
					this.TryApplyCompletedClientHeroData(heroStringId, completedPayload);
				}, true);
			}
		}

		private void ClientReadyOnMainThread(RailServerPeer peer, string heroStringId, string heroName, string cultureStringId, bool isFemale)
		{
			try
			{
				if (Campaign.Current == null || MobileParty.MainParty == null)
				{
					EntityManager.Logger.Warn("[COOP] ClientReady: campaign or main party is not ready.");
					return;
				}

				string receivedHeroStringId = heroStringId;
				heroStringId = EntityManager.NormalizeClientHeroStringId(heroStringId);
				if (!string.Equals(receivedHeroStringId, heroStringId, StringComparison.Ordinal))
				{
					EntityManager.Logger.Warn("[COOP] ClientReady hero id normalized: received='{old}', using='{id}'.", SyncStringId.LogValue(receivedHeroStringId), heroStringId);
					lock (this.clientHeroDataLock)
					{
						this.clientHeroIdAliases[receivedHeroStringId ?? string.Empty] = heroStringId;
					}
				}

				string heroData = this.GetClientHeroData(receivedHeroStringId);
				TaleWorlds.CampaignSystem.Hero hero = this.FindOrCreateClientHero(heroStringId, heroName, cultureStringId, isFemale, heroData);
				if (hero == null)
				{
					EntityManager.Logger.Warn("[COOP] ClientReady: could not create/find client hero '{id}'.", heroStringId);
					return;
				}

				MobileParty party = hero.PartyBelongedTo;
				if (party == null)
				{
					party = MobilePartyHelper.SpawnLordParty(hero, MobileParty.MainParty.Position, 1f);
				}
				if (party == null)
				{
					EntityManager.Logger.Warn("[COOP] ClientReady: could not create party for hero '{id}'.", hero.StringId);
					return;
				}

				ClientHeroData.ApplyStartingResources(TaleWorlds.CampaignSystem.Hero.MainHero, MobileParty.MainParty);
				this.PositionClientPartyNearHost(party, MobileParty.MainParty);
				ClientHeroData.ApplyStartingResources(hero, party, true);
				ClientHeroData.RefreshPartyIdentity(party, hero);
				CoopClient.Instance.GameState.SetSecondPlayerHero(hero);
				CoopClient.Instance.GameState.SetSecondPlayerParty(party);
				RemotePlayerMirror.Register(hero, party, "client");
				this.QueueRailThreadAction(delegate
				{
					this.RegisterClientPartyOnRailThread(peer, party);
				});

				EntityManager.Logger.Info("[COOP] Client ghost mirror registered on host.");
				Campaign.Current.TimeControlMode = CampaignTimeControlMode.UnstoppablePlay;
				InformationManager.DisplayMessage(new InformationMessage(
					string.Format("[COOP] {0} joined. Coop time is locked to play.", hero.Name),
					Color.FromUint(0x00FF88u)));
				EntityManager.Logger.Info("[COOP] ClientReady complete: hero={hero}, party={party}, peer={peer}; rail registration queued.", hero.StringId, party.Name, peer);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Error(ex, "[COOP] ClientReady failed.");
			}
		}

		private TaleWorlds.CampaignSystem.Hero FindOrCreateClientHero(string heroStringId, string heroName, string cultureStringId, bool isFemale, string heroData)
		{
			heroStringId = EntityManager.NormalizeClientHeroStringId(heroStringId);

			TaleWorlds.CampaignSystem.Hero hero = TaleWorlds.CampaignSystem.Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == heroStringId)
				?? TaleWorlds.CampaignSystem.Hero.DeadOrDisabledHeroes.FirstOrDefault(h => h.StringId == heroStringId);
			if (hero != null)
			{
				this.ApplyClientHeroIdentity(hero, heroName, cultureStringId, isFemale, heroData);
				return hero;
			}

			CultureObject culture = null;
			try
			{
				culture = !string.IsNullOrEmpty(cultureStringId)
					? Campaign.Current.ObjectManager.GetObject<CultureObject>(cultureStringId)
					: null;
			}
			catch
			{
			}
			culture = culture ?? TaleWorlds.CampaignSystem.Hero.MainHero?.Culture ?? CharacterObject.PlayerCharacter?.Culture;
			CharacterObject template = CharacterObject.PlayerCharacter ?? TaleWorlds.CampaignSystem.Hero.MainHero?.CharacterObject ?? culture?.BasicTroop;
			if (template == null)
			{
				EntityManager.Logger.Warn("[COOP] FindOrCreateClientHero: no template character available.");
				return null;
			}

			CharacterObject heroCharacter = CharacterObject.CreateFrom(template);
			hero = new TaleWorlds.CampaignSystem.Hero(heroStringId, heroCharacter, CampaignTime.YearsFromNow(-30f), CampaignTime.Never);

			this.ApplyClientHeroIdentity(hero, heroName, cultureStringId, isFemale, heroData);
			if (Clan.PlayerClan != null)
			{
				hero.Clan = Clan.PlayerClan;
			}
			hero.SetNewOccupation(Occupation.Lord);
			ClientHeroData.SetHeroHitPoints(hero, ClientHeroData.GetFullHitPoints(hero));
			EntityManager.Logger.Info("[COOP] Host created client hero '{id}' ({name}).", hero.StringId, hero.Name);
			return hero;
		}

		private static string NormalizeClientHeroStringId(string heroStringId)
		{
			bool isMainHeroId = TaleWorlds.CampaignSystem.Hero.MainHero != null
				&& string.Equals(heroStringId, TaleWorlds.CampaignSystem.Hero.MainHero.StringId, StringComparison.Ordinal);
			bool isClientHeroId = SyncStringId.IsValid(heroStringId)
				&& heroStringId.StartsWith("coop_p", StringComparison.Ordinal)
				&& !isMainHeroId;
			if (isClientHeroId)
			{
				return heroStringId;
			}

			return ("coop_p2_" + Guid.NewGuid().ToString("N")).Substring(0, 20);
		}

		private void ApplyClientHeroIdentity(TaleWorlds.CampaignSystem.Hero hero, string heroName, string cultureStringId, bool isFemale, string heroData)
		{
			if (hero == null)
			{
				return;
			}

			if (!string.IsNullOrEmpty(heroData))
			{
				ClientHeroData.ApplyToHero(hero, heroData, true, true);
			}

			hero.IsFemale = isFemale;
			CultureObject culture = null;
			try
			{
				culture = !string.IsNullOrEmpty(cultureStringId)
					? Campaign.Current.ObjectManager.GetObject<CultureObject>(cultureStringId)
					: null;
			}
			catch
			{
			}
			if (culture != null)
			{
				hero.Culture = culture;
			}
			if (!string.IsNullOrEmpty(heroName))
			{
				hero.SetName(new TextObject(heroName, null), new TextObject(heroName, null));
			}
			if (Clan.PlayerClan != null)
			{
				hero.Clan = Clan.PlayerClan;
			}
			hero.SetNewOccupation(Occupation.Lord);
			ClientHeroData.SetHeroHitPoints(hero, ClientHeroData.GetFullHitPoints(hero));
			ClientHeroData.RefreshPartyIdentity(hero.PartyBelongedTo, hero);
		}

		private void TryApplyCompletedClientHeroData(string heroStringId, string heroData)
		{
			if (string.IsNullOrEmpty(heroStringId) || string.IsNullOrEmpty(heroData) || Campaign.Current == null)
			{
				return;
			}

			TaleWorlds.CampaignSystem.Hero hero = TaleWorlds.CampaignSystem.Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == heroStringId)
				?? TaleWorlds.CampaignSystem.Hero.DeadOrDisabledHeroes.FirstOrDefault(h => h.StringId == heroStringId);
			if (hero == null)
			{
				return;
			}

			try
			{
				ClientHeroData.ApplyToHero(hero, heroData, true, true);
				MobileParty party = hero.PartyBelongedTo;
				ClientHeroData.ApplyStartingResources(hero, party, true);
				ClientHeroData.RefreshPartyIdentity(party, hero);
				party?.Party?.SetVisualAsDirty();
				this.RemoveClientHeroDataBuffer(heroStringId, heroData);
				EntityManager.Logger.Info("[COOP] ClientHeroData applied after ClientReady: hero={hero}.", heroStringId);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Warn(ex, "[COOP] ClientHeroData late apply failed for '{hero}'.", heroStringId);
			}
		}

		private void RemoveClientHeroDataBuffer(string heroStringId, string heroData)
		{
			lock (this.clientHeroDataLock)
			{
				ClientHeroDataBuffer buffer;
				if (this.clientHeroDataBuffers.TryGetValue(heroStringId, out buffer)
					&& buffer.IsComplete
					&& string.Equals(buffer.Payload, heroData, StringComparison.Ordinal))
				{
					this.clientHeroDataBuffers.Remove(heroStringId);
				}
			}
		}

		private string GetClientHeroData(string heroStringId)
		{
			if (string.IsNullOrEmpty(heroStringId))
			{
				return string.Empty;
			}

			lock (this.clientHeroDataLock)
			{
				ClientHeroDataBuffer buffer;
				if (!this.clientHeroDataBuffers.TryGetValue(heroStringId, out buffer))
				{
					return string.Empty;
				}
				if (!buffer.IsComplete)
				{
					EntityManager.Logger.Warn("[COOP] ClientHeroData incomplete for '{hero}'; continuing with basic identity.", heroStringId);
					return string.Empty;
				}
				this.clientHeroDataBuffers.Remove(heroStringId);
				return buffer.Payload;
			}
		}

		private string ResolveClientHeroStringIdAlias(string heroStringId)
		{
			lock (this.clientHeroDataLock)
			{
				string mapped;
				return this.clientHeroIdAliases.TryGetValue(heroStringId ?? string.Empty, out mapped) ? mapped : heroStringId;
			}
		}

		private void PositionClientPartyNearHost(MobileParty clientParty, MobileParty hostParty)
		{
			if (clientParty == null || hostParty == null)
			{
				return;
			}

			try
			{
				ClientHeroData.EnsurePartyOnMap(clientParty);
				int offsetIndex = Math.Max(1, this.GetPlayerPartyCount() + 1);
				CampaignVec2 spawnPosition = CalculateRemotePlayerSpawnPosition(hostParty.Position, offsetIndex);
				try
				{
					clientParty.InitializeMobilePartyAtPosition(spawnPosition);
				}
				catch (Exception ex)
				{
					EntityManager.Logger.Warn(ex, "[COOP] InitializeMobilePartyAtPosition failed for remote client party; falling back to direct position set.");
					clientParty.Position = spawnPosition;
				}
				clientParty.IsActive = true;
				clientParty.Party?.UpdateVisibilityAndInspected(hostParty.Position, 1000f);
				clientParty.IsVisible = true;
				clientParty.SetMoveModeHold();
				ClientHeroData.EnsurePartyOnMap(clientParty);
				clientParty.Position = spawnPosition;
				clientParty.Party?.SetVisualAsDirty();
				if (clientParty.Party != null)
				{
					clientParty.Party.OnVisibilityChanged(true);
					CampaignEventDispatcher.Instance.OnMapInteractableCreated(clientParty.Party);
				}
				InformationManager.DisplayMessage(new InformationMessage(
					string.Format("[COOP] Remote party spawned: {0} ({1:0.0},{2:0.0})", clientParty.Name, spawnPosition.X, spawnPosition.Y),
					Color.FromUint(0x00FF88u)));
				EntityManager.Logger.Info("[COOP] Client party positioned near host and forced visible at {x},{y}; members={members}, healthy={healthy}.", spawnPosition.X, spawnPosition.Y, clientParty.MemberRoster.TotalManCount, clientParty.MemberRoster.TotalHealthyCount);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Warn(ex, "[COOP] PositionClientPartyNearHost failed; falling back to host position.");
				clientParty.Position = hostParty.Position;
				clientParty.IsActive = true;
				clientParty.IsVisible = true;
				clientParty.Party?.SetVisualAsDirty();
				clientParty.Party?.OnVisibilityChanged(true);
			}
		}

		private static CampaignVec2 CalculateRemotePlayerSpawnPosition(CampaignVec2 hostPosition, int offsetIndex)
		{
			float radius = 2.5f + offsetIndex;
			float angle = offsetIndex * 0.9f;
			Vec2 hostVec = hostPosition.ToVec2();
			Vec2 spawnVec = new Vec2(
				hostVec.x + (float)Math.Cos(angle) * radius,
				hostVec.y + (float)Math.Sin(angle) * radius);
			return new CampaignVec2(spawnVec, hostPosition.IsOnLand);
		}

		private RailEntityServer EnsurePartyEntity(MobileParty party)
		{
			if (party == null)
			{
				return null;
			}
			RailEntityServer entity;
			if (this.parties.TryGetValue(party, out entity))
			{
				return entity;
			}
			if (!this.isProcessingRailThreadActions)
			{
				this.QueueRailThreadAction(delegate
				{
					this.AddPartyEntityIfMissing(party);
				});
				return null;
			}
			return this.AddPartyEntityIfMissing(party);
		}

		private RailEntityServer AddPartyEntityIfMissing(MobileParty party)
		{
			if (!EntityManager.ShouldSyncParty(party))
			{
				return null;
			}
			RailEntityServer entity;
			if (this.parties.TryGetValue(party, out entity))
			{
				return entity;
			}
			MobilePartyEntityServer mobilePartyEntityServer = this.room.AddNewEntity<MobilePartyEntityServer>(delegate(MobilePartyEntityServer e)
			{
				MobilePartyIdentity.Fill(e.State, party);
				e.State.Movement = MobilePartyIdentity.CreateMovementState(party);
			});
			this.parties[party] = mobilePartyEntityServer;
			return mobilePartyEntityServer;
		}

		private void RemovePartyEntityIfPresent(MobileParty party)
		{
			RailEntityServer railEntityServer;
			if (party != null && this.parties.TryGetValue(party, out railEntityServer))
			{
				this.parties.Remove(party);
				EntityManager.Logger.Info("[COOP] Party entity detached without Railgun removal packet: {party}.", party.Name);
			}
		}

		private void RegisterClientPartyOnRailThread(RailServerPeer peer, MobileParty party)
		{
			if (peer == null || party == null)
			{
				return;
			}

			this.EnsureHeroEntity(party.LeaderHero);
			RailEntityServer entity = this.EnsurePartyEntity(party);
			if (entity == null)
			{
				EntityManager.Logger.Warn("[COOP] ClientReady: could not register party entity for '{party}'.", party.Name);
				return;
			}

			lock (this.playerPartiesLock)
			{
				MobileParty previousParty;
				if (this.playerParties.TryGetValue(peer, out previousParty) && previousParty != party)
				{
					RailEntityServer previousEntity;
					if (this.parties.TryGetValue(previousParty, out previousEntity) && previousEntity.Controller == peer)
					{
						peer.RevokeControl(previousEntity);
					}
				}

				this.playerParties[peer] = party;
			}

			if (entity.Controller == null)
			{
				MobilePartyEntityServer partyEntity = entity as MobilePartyEntityServer;
				if (partyEntity != null)
				{
					partyEntity.State.Movement = MobilePartyIdentity.CreateMovementState(party);
				}
				peer.GrantControl(entity);
				EntityManager.Logger.Info("[COOP] ClientReady rail registration complete: party={party}, peer={peer}.", party.Name, peer);
			}
			else if (entity.Controller != peer)
			{
				EntityManager.Logger.Warn("[COOP] ClientReady: party '{party}' already has another controller.", party.Name);
			}

			this.BroadcastTimeControlToClients(CampaignTimeControlMode.UnstoppablePlay);
			CoopServer.Instance.MarkClientGameplayReady();
		}

		public void QueueBroadcastTimeControlToClients(CampaignTimeControlMode mode)
		{
			this.QueueRailThreadAction(delegate
			{
				this.BroadcastTimeControlToClients(mode);
			});
		}

		private void BroadcastTimeControlToClients(CampaignTimeControlMode mode)
		{
			try
			{
				this.room.BroadcastEvent<EventTimeControl>(delegate(EventTimeControl e)
				{
					e.RequestedTimeControlMode = mode;
				}, 3);
				EntityManager.Logger.Info<CampaignTimeControlMode>("[COOP] Broadcast host time control mode from EntityManager: {mode}.", mode);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Warn(ex, "[COOP] Failed to broadcast host time control mode from EntityManager.");
			}
		}

		private void SpawnGhostAIForClient(MobileParty clientParty, MobileParty hostParty)
		{
			try
			{
				string playerName = clientParty.LeaderHero?.Name.ToString() ?? "Unknown";
				
				EntityManager.Logger.Info("[COOP] Spawning Ghost AI for client {player}", playerName);
				
				// Spawn konumu hesapla
				int playerIndex = this.GetPlayerPartyCount();
				CampaignVec2 spawnPosition = GhostAIManager.Instance.CalculateSpawnPosition(hostParty.Position, playerIndex);
				
				var ghostAI = GhostAIManager.Instance.CreateGhostAI(playerName);
				ghostAI.Spawn(clientParty.LeaderHero);
				ghostAI.SetTargetPosition(spawnPosition);
				
				EntityManager.Logger.Info("[COOP] Ghost AI spawned successfully for {player}", playerName);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Error(ex, "[COOP] Failed to spawn Ghost AI for client party");
			}
		}

		private void OnClientRemoved(RailServerPeer peer)
		{
			MobileParty mobileParty;
			bool flag;
			lock (this.playerPartiesLock)
			{
				flag = this.playerParties.TryGetValue(peer, out mobileParty);
			}
			if (flag)
			{
				RailEntityServer railEntityServer;
				bool flag2 = this.parties.TryGetValue(mobileParty, out railEntityServer);
				if (flag2)
				{
					peer.RevokeControl(railEntityServer);
					EntityManager.Logger.Info(string.Format("Control revoked from {0} for {1}.", peer, mobileParty));
				}
				lock (this.playerPartiesLock)
				{
					this.playerParties.Remove(peer);
				}
			}
			bool flag3 = this.arbiter == peer;
			if (flag3)
			{
				lock (this.playerPartiesLock)
				{
					this.arbiter = this.playerParties.Keys.FirstOrDefault<RailServerPeer>();
				}
				NLog.Logger logger = EntityManager.Logger;
				string text = "New arbiter: ";
				RailServerPeer arbiter = this.arbiter;
				logger.Info(text + (((arbiter != null) ? arbiter.ToString() : null) ?? "none") + ".");
			}
		}

		private MobileParty GetPlayerParty(RailServerPeer peer)
		{
			bool flag = this.arbiter == peer;
			MobileParty mobileParty;
			if (flag)
			{
				bool flag2 = MobileParty.MainParty == null;
				if (flag2)
				{
					EntityManager.Logger.Warn<RailServerPeer>("GetPlayerParty: MainParty is null for arbiter {peer}.", peer);
				}
				mobileParty = MobileParty.MainParty;
			}
			else
			{
				MobileParty assignedParty;
				lock (this.playerPartiesLock)
				{
					this.playerParties.TryGetValue(peer, out assignedParty);
				}
				if (assignedParty != null)
				{
					if (Campaign.Current.MobileParties.Contains(assignedParty))
					{
						return assignedParty;
					}
					EntityManager.Logger.Warn<MobileParty, RailServerPeer>("GetPlayerParty: assigned party '{party}' for {peer} is stale, falling back.", assignedParty, peer);
				}
				CoopClient instance = CoopClient.Instance;
				MobileParty mobileParty2;
				if (instance == null)
				{
					mobileParty2 = null;
				}
				else
				{
					CoopGameState gameState = instance.GameState;
					mobileParty2 = ((gameState != null) ? gameState.SecondPlayerParty : null);
				}
				MobileParty mobileParty3 = mobileParty2;
				bool flag3 = mobileParty3 != null;
				if (flag3)
				{
					bool flag4 = Campaign.Current.MobileParties.Contains(mobileParty3);
					if (flag4)
					{
						return mobileParty3;
					}
					EntityManager.Logger.Warn<MobileParty>("GetPlayerParty: SecondPlayerParty '{party}' is stale, falling back.", mobileParty3);
				}
				MobileParty mobileParty4 = Campaign.Current.MobileParties.FirstOrDefault((MobileParty p) => p != MobileParty.MainParty && p.LeaderHero != null && p.LeaderHero.IsPlayerCompanion);
				bool flag5 = mobileParty4 == null;
				if (flag5)
				{
					EntityManager.Logger.Warn<RailServerPeer>("GetPlayerParty: no companion party found for peer {peer}.", peer);
				}
				else
				{
					EntityManager.Logger.Info<MobileParty, RailServerPeer>("GetPlayerParty: using fallback companion '{party}' for {peer}.", mobileParty4, peer);
				}
				mobileParty = mobileParty4;
			}
			return mobileParty;
		}

		public BattleEntityServer StartBattle(int mapEventId, int initiatorHeroId, bool isSiege, string partnerHeroStringId = null)
		{
			bool flag = this.battles.ContainsKey(mapEventId);
			BattleEntityServer battleEntityServer;
			if (flag)
			{
				EntityManager.Logger.Warn("StartBattle called for already-tracked MapEvent {id}.", mapEventId);
				battleEntityServer = this.battles[mapEventId];
			}
			else
			{
				BattleEntityServer battleEntityServer2 = this.room.AddNewEntity<BattleEntityServer>(delegate(BattleEntityServer e)
				{
					e.State.MapEventId = mapEventId;
					e.State.InitiatorHeroId = initiatorHeroId;
					e.State.IsSiege = isSiege;
					e.State.PartnerHeroStringId = partnerHeroStringId;
					e.State.Phase = CoopBattlePhase.Requested;
				});
				this.battles.Add(mapEventId, battleEntityServer2);
				EntityManager.Logger.Info("Battle entity created for MapEvent {id}.", mapEventId);
				battleEntityServer = battleEntityServer2;
			}
			return battleEntityServer;
		}

		public void PlayerJoinedBattle(int mapEventId, RailServerPeer peer, int peerIndex)
		{
			BattleEntityServer battleEntityServer;
			bool flag = !this.battles.TryGetValue(mapEventId, out battleEntityServer);
			if (flag)
			{
				EntityManager.Logger.Warn("PlayerJoinedBattle: no entity for MapEvent {id}.", mapEventId);
			}
			else
			{
				battleEntityServer.OnPlayerJoined(peer, peerIndex);
			}
		}

		public void CompleteBattle(int mapEventId, bool attackerWon, string resultLabel)
		{
			BattleEntityServer battleEntityServer;
			bool flag = !this.battles.TryGetValue(mapEventId, out battleEntityServer);
			if (flag)
			{
				EntityManager.Logger.Warn("CompleteBattle: no entity for MapEvent {id}.", mapEventId);
			}
			else
			{
				battleEntityServer.OnBattleResult(attackerWon, resultLabel);
				this.room.MarkForRemoval(battleEntityServer);
				this.battles.Remove(mapEventId);
			}
		}

		private SettlementEntityServer FindSettlementEntity(string settlementStringId)
		{
			foreach (KeyValuePair<TaleWorlds.CampaignSystem.Settlements.Settlement, RailEntityServer> keyValuePair in this.settlements)
			{
				bool flag = keyValuePair.Key.StringId == settlementStringId;
				if (flag)
				{
					return keyValuePair.Value as SettlementEntityServer;
				}
			}
			return null;
		}

		public void PlayerEnteredSettlement(string settlementStringId, string heroStringId)
		{
			SettlementEntityServer settlementEntityServer = this.FindSettlementEntity(settlementStringId);
			bool flag = settlementEntityServer == null;
			if (flag)
			{
				EntityManager.Logger.Warn("PlayerEnteredSettlement: no entity for '{s}'.", settlementStringId);
			}
			else
			{
				settlementEntityServer.OnHeroEntered(heroStringId);
			}
		}

		public void PlayerLeftSettlement(string settlementStringId, string heroStringId)
		{
			SettlementEntityServer settlementEntityServer = this.FindSettlementEntity(settlementStringId);
			bool flag = settlementEntityServer == null;
			if (flag)
			{
				EntityManager.Logger.Warn("PlayerLeftSettlement: no entity for '{s}'.", settlementStringId);
			}
			else
			{
				settlementEntityServer.OnHeroLeft(heroStringId);
			}
		}

		public void BroadcastSettlementTrade(string settlementStringId, string heroStringId, string itemStringId, int count, int price)
		{
			EntityManager.Logger.Info("[COOP] Trade broadcast: {hero} {action} {count}x {item} @ {settlement} for {gold}g.", new object[]
			{
				heroStringId,
				(count > 0) ? "bought" : "sold",
				Math.Abs(count),
				itemStringId,
				settlementStringId,
				price
			});
			this.room.BroadcastEvent<EventSettlementTradeAction>(delegate(EventSettlementTradeAction e)
			{
				e.SettlementStringId = settlementStringId;
				e.HeroStringId = heroStringId;
				e.ItemStringId = itemStringId;
				e.Count = count;
				e.Price = price;
			}, 3);
		}

		public void BroadcastSettlementGarrisonChange(string settlementStringId, string heroStringId, string troopStringId, int countDelta)
		{
			EntityManager.Logger.Info("[COOP] Garrison broadcast: {hero} {action} {count}x {troop} @ {settlement}.", new object[]
			{
				heroStringId,
				(countDelta > 0) ? "deposited" : "withdrew",
				Math.Abs(countDelta),
				troopStringId,
				settlementStringId
			});
			this.room.BroadcastEvent<EventSettlementGarrisonChange>(delegate(EventSettlementGarrisonChange e)
			{
				e.SettlementStringId = settlementStringId;
				e.HeroStringId = heroStringId;
				e.TroopStringId = troopStringId;
				e.CountDelta = countDelta;
			}, 3);
		}

		public void HandleWorldActionRequest(RailController sender, string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue)
		{
			GameLoopRunner.RunOnMainThread(delegate
			{
				this.HandleWorldActionRequestOnMainThread(sender, actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
			}, true);
		}

		private void HandleWorldActionRequestOnMainThread(RailController sender, string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, int intValue, int intValue2, string textValue)
		{
			try
			{
				if (Campaign.Current == null)
				{
					EntityManager.Logger.Warn("[COOP] World action ignored: Campaign.Current is null.");
					return;
				}
				EntityManager.Logger.Info("[COOP] World action request: action={action}, actor={actor}, target={target}, secondary={secondary}, v1={v1}, v2={v2}.",
					actionType, actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2);
				EntityManager.IsApplyingRemoteWorldAction = true;
				try
				{
					switch (actionType ?? string.Empty)
					{
						case "declare_war":
							this.ApplyDeclareWar(actorHeroStringId, targetStringId, secondaryStringId);
							break;
						case "make_peace":
							this.ApplyMakePeace(actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2);
							break;
						case "marriage_apply":
							this.ApplyMarriage(actorHeroStringId, targetStringId, secondaryStringId);
							break;
						case "romance_state":
							this.ApplyRomanceState(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "relation_change":
							this.ApplyRelationChange(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "settlement_trade":
							this.ApplySettlementTrade(actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2);
							break;
						case "settlement_garrison":
							this.ApplySettlementGarrison(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "clan_kingdom":
							this.ApplyClanKingdom(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "settlement_owner":
							this.ApplySettlementOwner(actorHeroStringId, targetStringId, secondaryStringId, intValue, textValue);
							break;
						case "prisoner_taken":
							this.ApplyPrisonerTaken(actorHeroStringId, targetStringId, secondaryStringId);
							break;
						case "prisoner_released":
							this.ApplyPrisonerReleased(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "workshop_owner":
							this.ApplyWorkshopOwner(actorHeroStringId, targetStringId, secondaryStringId, intValue, intValue2, textValue);
							break;
						case "workshop_type":
							this.ApplyWorkshopType(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "kingdom_policy":
							this.ApplyKingdomPolicy(actorHeroStringId, targetStringId, secondaryStringId, intValue);
							break;
						case "ruling_clan":
							this.ApplyRulingClan(actorHeroStringId, targetStringId, secondaryStringId);
							break;
						default:
							EntityManager.Logger.Warn("[COOP] Unknown world action request '{action}'.", actionType);
							break;
					}
				}
				finally
				{
					EntityManager.IsApplyingRemoteWorldAction = false;
				}
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Error(ex, "[COOP] World action request failed: {action}.", actionType);
			}
		}

		private void ApplyDeclareWar(string actorHeroStringId, string faction1StringId, string faction2StringId)
		{
			IFaction faction1 = this.FindFaction(faction1StringId);
			IFaction faction2 = this.FindFaction(faction2StringId);
			if (faction1 == null || faction2 == null)
			{
				EntityManager.Logger.Warn("[COOP] declare_war failed: faction not found ({f1}, {f2}).", faction1StringId, faction2StringId);
				return;
			}
			if (!faction1.IsAtWarWith(faction2))
			{
				DeclareWarAction.ApplyByDefault(faction1, faction2);
			}
			this.NotifyWorldAction("declare_war", actorHeroStringId, faction1StringId, faction2StringId, "[COOP] War declared.");
		}

		private void ApplyMakePeace(string actorHeroStringId, string faction1StringId, string faction2StringId, int tribute, int duration)
		{
			IFaction faction1 = this.FindFaction(faction1StringId);
			IFaction faction2 = this.FindFaction(faction2StringId);
			if (faction1 == null || faction2 == null)
			{
				EntityManager.Logger.Warn("[COOP] make_peace failed: faction not found ({f1}, {f2}).", faction1StringId, faction2StringId);
				return;
			}
			if (faction1.IsAtWarWith(faction2))
			{
				if (tribute != 0 || duration != 0)
				{
					MakePeaceAction.ApplyByKingdomDecision(faction1, faction2, tribute, duration);
				}
				else
				{
					MakePeaceAction.Apply(faction1, faction2);
				}
			}
			this.NotifyWorldAction("make_peace", actorHeroStringId, faction1StringId, faction2StringId, "[COOP] Peace made.");
		}

		private void ApplyMarriage(string actorHeroStringId, string firstHeroStringId, string secondHeroStringId)
		{
			TaleWorlds.CampaignSystem.Hero firstHero = this.FindHero(firstHeroStringId);
			TaleWorlds.CampaignSystem.Hero secondHero = this.FindHero(secondHeroStringId);
			if (firstHero == null || secondHero == null)
			{
				EntityManager.Logger.Warn("[COOP] marriage_apply failed: hero not found ({h1}, {h2}).", firstHeroStringId, secondHeroStringId);
				return;
			}
			if (firstHero.Spouse != secondHero)
			{
				MarriageAction.Apply(firstHero, secondHero, true);
			}
			this.EnsureHeroEntity(firstHero);
			this.EnsureHeroEntity(secondHero);
			this.NotifyWorldAction("marriage_apply", actorHeroStringId, firstHeroStringId, secondHeroStringId, "[COOP] Marriage completed.");
		}

		private void ApplyRomanceState(string actorHeroStringId, string firstHeroStringId, string secondHeroStringId, int romanceState)
		{
			TaleWorlds.CampaignSystem.Hero firstHero = this.FindHero(firstHeroStringId);
			TaleWorlds.CampaignSystem.Hero secondHero = this.FindHero(secondHeroStringId);
			if (firstHero == null || secondHero == null)
			{
				EntityManager.Logger.Warn("[COOP] romance_state failed: hero not found ({h1}, {h2}).", firstHeroStringId, secondHeroStringId);
				return;
			}
			ChangeRomanticStateAction.Apply(firstHero, secondHero, (Romance.RomanceLevelEnum)romanceState);
			this.EnsureHeroEntity(firstHero);
			this.EnsureHeroEntity(secondHero);
			this.NotifyWorldAction("romance_state", actorHeroStringId, firstHeroStringId, secondHeroStringId, "[COOP] Romance state updated.", romanceState);
		}

		private void ApplyRelationChange(string actorHeroStringId, string firstHeroStringId, string secondHeroStringId, int relationChange)
		{
			TaleWorlds.CampaignSystem.Hero firstHero = this.FindHero(firstHeroStringId);
			TaleWorlds.CampaignSystem.Hero secondHero = this.FindHero(secondHeroStringId);
			if (firstHero == null || secondHero == null || relationChange == 0)
			{
				return;
			}
			TaleWorlds.CampaignSystem.Hero effectiveHero;
			TaleWorlds.CampaignSystem.Hero effectiveHeroGainedRelationWith;
			Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(firstHero, secondHero, out effectiveHero, out effectiveHeroGainedRelationWith);
			int relationBefore = CharacterRelationManager.GetHeroRelation(effectiveHero, effectiveHeroGainedRelationWith);
			ChangeRelationAction.ApplyRelationChangeBetweenHeroes(firstHero, secondHero, relationChange, true);
			int relationAfter = CharacterRelationManager.GetHeroRelation(effectiveHero, effectiveHeroGainedRelationWith);
			int appliedRelationChange = relationAfter - relationBefore;
			this.EnsureHeroEntity(effectiveHero);
			this.EnsureHeroEntity(effectiveHeroGainedRelationWith);
			this.NotifyWorldAction("relation_change", actorHeroStringId, effectiveHero.StringId, effectiveHeroGainedRelationWith.StringId, "[COOP] Relation changed.", appliedRelationChange, relationAfter);
		}

		private void ApplySettlementTrade(string heroStringId, string settlementStringId, string itemStringId, int count, int price)
		{
			TaleWorlds.CampaignSystem.Hero hero = this.FindHero(heroStringId);
			TaleWorlds.CampaignSystem.Settlements.Settlement settlement = this.FindSettlement(settlementStringId);
			ItemObject item = this.FindItem(itemStringId);
			MobileParty party = hero?.PartyBelongedTo;
			if (hero == null || settlement == null || item == null || party == null)
			{
				EntityManager.Logger.Warn("[COOP] settlement_trade failed: hero/settlement/item/party missing.");
				return;
			}
			if (count > 0)
			{
				int appliedCount = Math.Min(count, this.GetItemCount(settlement.ItemRoster, item));
				if (price > 0 && hero.Gold < price)
				{
					appliedCount = Math.Min(appliedCount, count * Math.Max(hero.Gold, 0) / price);
				}
				if (appliedCount <= 0)
				{
					EntityManager.Logger.Warn("[COOP] settlement_trade skipped: requested buy unavailable or unaffordable ({hero}, {item}, count={count}, price={price}).", heroStringId, itemStringId, count, price);
					this.NotifyWorldAction("settlement_trade", heroStringId, settlementStringId, itemStringId, "[COOP] Trade rejected.", 0, 0);
					return;
				}
				int appliedPrice = price > 0 ? price * appliedCount / count : 0;
				settlement.ItemRoster.AddToCounts(item, -appliedCount);
				party.ItemRoster.AddToCounts(item, appliedCount);
				if (appliedPrice > 0)
				{
					GiveGoldAction.ApplyForCharacterToSettlement(hero, settlement, appliedPrice, true);
				}
				count = appliedCount;
				price = appliedPrice;
			}
			else if (count < 0)
			{
				int soldCount = Math.Abs(count);
				int appliedCount = Math.Min(soldCount, this.GetItemCount(party.ItemRoster, item));
				if (price > 0 && settlement.SettlementComponent != null && settlement.SettlementComponent.Gold < price)
				{
					appliedCount = Math.Min(appliedCount, soldCount * Math.Max(settlement.SettlementComponent.Gold, 0) / price);
				}
				if (appliedCount <= 0)
				{
					EntityManager.Logger.Warn("[COOP] settlement_trade skipped: requested sell unavailable or settlement cannot pay ({hero}, {item}, count={count}, price={price}).", heroStringId, itemStringId, count, price);
					this.NotifyWorldAction("settlement_trade", heroStringId, settlementStringId, itemStringId, "[COOP] Trade rejected.", 0, 0);
					return;
				}
				int appliedPrice = price > 0 ? price * appliedCount / soldCount : 0;
				party.ItemRoster.AddToCounts(item, -appliedCount);
				settlement.ItemRoster.AddToCounts(item, appliedCount);
				if (appliedPrice > 0)
				{
					GiveGoldAction.ApplyForSettlementToCharacter(settlement, hero, appliedPrice, true);
				}
				count = -appliedCount;
				price = appliedPrice;
			}
			else
			{
				return;
			}
			this.EnsurePartyEntity(party);
			this.NotifyWorldAction("settlement_trade", heroStringId, settlementStringId, itemStringId, "[COOP] Trade synced.", count, price);
		}

		private void ApplySettlementGarrison(string heroStringId, string settlementStringId, string troopStringId, int countDelta)
		{
			TaleWorlds.CampaignSystem.Hero hero = this.FindHero(heroStringId);
			TaleWorlds.CampaignSystem.Settlements.Settlement settlement = this.FindSettlement(settlementStringId);
			CharacterObject troop = this.FindCharacter(troopStringId);
			MobileParty party = hero?.PartyBelongedTo;
			MobileParty garrison = settlement?.Town?.GarrisonParty;
			if (hero == null || settlement == null || troop == null || party == null || garrison == null || countDelta == 0)
			{
				EntityManager.Logger.Warn("[COOP] settlement_garrison failed: hero/settlement/troop/party/garrison missing.");
				return;
			}
			if (countDelta > 0)
			{
				countDelta = Math.Min(countDelta, party.MemberRoster.GetTroopCount(troop));
				if (countDelta <= 0)
				{
					EntityManager.Logger.Warn("[COOP] settlement_garrison skipped: party does not have requested troop ({hero}, {troop}).", heroStringId, troopStringId);
					this.NotifyWorldAction("settlement_garrison", heroStringId, settlementStringId, troopStringId, "[COOP] Garrison change rejected.", 0);
					return;
				}
				party.MemberRoster.AddToCounts(troop, -countDelta);
				garrison.MemberRoster.AddToCounts(troop, countDelta);
			}
			else
			{
				int count = Math.Abs(countDelta);
				count = Math.Min(count, garrison.MemberRoster.GetTroopCount(troop));
				if (count <= 0)
				{
					EntityManager.Logger.Warn("[COOP] settlement_garrison skipped: garrison does not have requested troop ({settlement}, {troop}).", settlementStringId, troopStringId);
					this.NotifyWorldAction("settlement_garrison", heroStringId, settlementStringId, troopStringId, "[COOP] Garrison change rejected.", 0);
					return;
				}
				garrison.MemberRoster.AddToCounts(troop, -count);
				party.MemberRoster.AddToCounts(troop, count);
				countDelta = -count;
			}
			this.EnsurePartyEntity(party);
			this.NotifyWorldAction("settlement_garrison", heroStringId, settlementStringId, troopStringId, "[COOP] Garrison synced.", countDelta);
		}

		private void ApplyClanKingdom(string actorHeroStringId, string clanStringId, string newKingdomStringId, int detailValue)
		{
			Clan clan = this.FindClan(clanStringId);
			TaleWorlds.CampaignSystem.Kingdom newKingdom = this.FindKingdom(newKingdomStringId);
			ChangeKingdomAction.ChangeKingdomActionDetail detail = (ChangeKingdomAction.ChangeKingdomActionDetail)detailValue;
			if (clan == null)
			{
				EntityManager.Logger.Warn("[COOP] clan_kingdom failed: clan not found ({clan}).", clanStringId);
				return;
			}
			switch (detail)
			{
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinAsMercenary:
					if (newKingdom != null)
					{
						ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, newKingdom, default(CampaignTime), 50, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByJoinToKingdom(clan, newKingdom, default(CampaignTime), true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdomByDefection:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByJoinToKingdomByDefection(clan, clan.Kingdom, newKingdom, default(CampaignTime), true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveKingdom(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveAsMercenary:
					if (clan.Kingdom != null || clan.IsUnderMercenaryService)
					{
						ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.CreateKingdom:
					if (newKingdom != null && clan.Kingdom != newKingdom)
					{
						ChangeKingdomAction.ApplyByCreateKingdom(clan, newKingdom, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByKingdomDestruction:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveByKingdomDestruction(clan, true);
					}
					break;
				case ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByClanDestruction:
					if (clan.Kingdom != null)
					{
						ChangeKingdomAction.ApplyByLeaveKingdomByClanDestruction(clan, true);
					}
					break;
			}
			this.NotifyWorldAction("clan_kingdom", actorHeroStringId, clanStringId, newKingdomStringId, "[COOP] Clan kingdom changed.", detailValue);
		}

		private void ApplySettlementOwner(string actorHeroStringId, string settlementStringId, string newOwnerHeroStringId, int detailValue, string capturerHeroStringId)
		{
			TaleWorlds.CampaignSystem.Settlements.Settlement settlement = this.FindSettlement(settlementStringId);
			TaleWorlds.CampaignSystem.Hero newOwner = this.FindHero(newOwnerHeroStringId);
			TaleWorlds.CampaignSystem.Hero capturerHero = this.FindHero(capturerHeroStringId) ?? newOwner;
			ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail = (ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail)detailValue;
			if (settlement == null || newOwner == null)
			{
				EntityManager.Logger.Warn("[COOP] settlement_owner failed: settlement/owner missing ({settlement}, {owner}).", settlementStringId, newOwnerHeroStringId);
				return;
			}
			if (settlement.OwnerClan != newOwner.Clan)
			{
				switch (detail)
				{
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege:
						ChangeOwnerOfSettlementAction.ApplyBySiege(newOwner, capturerHero, settlement);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByBarter:
						ChangeOwnerOfSettlementAction.ApplyByBarter(newOwner, settlement);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByLeaveFaction:
						ChangeOwnerOfSettlementAction.ApplyByLeaveFaction(newOwner, settlement);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision:
						ChangeOwnerOfSettlementAction.ApplyByKingDecision(newOwner, settlement);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByGift:
						ChangeOwnerOfSettlementAction.ApplyByGift(settlement, newOwner);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByRebellion:
						ChangeOwnerOfSettlementAction.ApplyByRebellion(newOwner, settlement);
						break;
					case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByClanDestruction:
						ChangeOwnerOfSettlementAction.ApplyByDestroyClan(settlement, newOwner);
						break;
					default:
						ChangeOwnerOfSettlementAction.ApplyByDefault(newOwner, settlement);
						break;
				}
			}
			this.EnsureHeroEntity(newOwner);
			this.NotifyWorldAction("settlement_owner", actorHeroStringId, settlementStringId, newOwnerHeroStringId, "[COOP] Settlement owner changed.", detailValue, 0, capturerHeroStringId);
		}

		private void ApplyPrisonerTaken(string actorHeroStringId, string prisonerHeroStringId, string capturerPartyStringId)
		{
			TaleWorlds.CampaignSystem.Hero prisoner = this.FindHero(prisonerHeroStringId);
			PartyBase capturerParty = this.FindPartyBase(capturerPartyStringId) ?? this.FindHero(actorHeroStringId)?.PartyBelongedTo?.Party;
			if (prisoner == null || capturerParty == null)
			{
				EntityManager.Logger.Warn("[COOP] prisoner_taken failed: prisoner/capturer missing ({prisoner}, {party}).", prisonerHeroStringId, capturerPartyStringId);
				return;
			}
			if (prisoner.PartyBelongedToAsPrisoner != capturerParty)
			{
				TakePrisonerAction.Apply(capturerParty, prisoner);
			}
			this.EnsureHeroEntity(prisoner);
			this.NotifyWorldAction("prisoner_taken", actorHeroStringId, prisonerHeroStringId, capturerPartyStringId, "[COOP] Prisoner state changed.");
		}

		private void ApplyPrisonerReleased(string actorHeroStringId, string prisonerHeroStringId, string facilitatorHeroStringId, int detailValue)
		{
			TaleWorlds.CampaignSystem.Hero prisoner = this.FindHero(prisonerHeroStringId);
			TaleWorlds.CampaignSystem.Hero facilitator = this.FindHero(facilitatorHeroStringId);
			if (prisoner == null)
			{
				EntityManager.Logger.Warn("[COOP] prisoner_released failed: prisoner missing ({prisoner}).", prisonerHeroStringId);
				return;
			}
			if (prisoner.PartyBelongedToAsPrisoner != null || prisoner.IsPrisoner)
			{
				this.ApplyEndCaptivity(prisoner, facilitator, (EndCaptivityDetail)detailValue);
			}
			this.EnsureHeroEntity(prisoner);
			this.NotifyWorldAction("prisoner_released", actorHeroStringId, prisonerHeroStringId, facilitatorHeroStringId, "[COOP] Prisoner released.", detailValue);
		}

		private void ApplyWorkshopOwner(string actorHeroStringId, string workshopKey, string newOwnerHeroStringId, int detailValue, int cost, string workshopTypeStringId)
		{
			Workshop workshop = this.FindWorkshop(workshopKey);
			TaleWorlds.CampaignSystem.Hero newOwner = this.FindHero(newOwnerHeroStringId);
			WorkshopType workshopType = this.FindWorkshopType(workshopTypeStringId) ?? workshop?.WorkshopType;
			if (workshop == null || newOwner == null || workshopType == null || workshop.Owner == null)
			{
				EntityManager.Logger.Warn("[COOP] workshop_owner failed: workshop/owner/type missing ({workshop}, {owner}, {type}).", workshopKey, newOwnerHeroStringId, workshopTypeStringId);
				return;
			}
			if (detailValue == 1 && cost > 0 && newOwner.Gold < cost)
			{
				EntityManager.Logger.Warn("[COOP] workshop_owner skipped: buyer cannot afford workshop ({owner}, cost={cost}, gold={gold}).", newOwnerHeroStringId, cost, newOwner.Gold);
				this.NotifyWorldAction("workshop_owner", actorHeroStringId, workshopKey, workshop.Owner.StringId, "[COOP] Workshop purchase rejected.", detailValue, cost, workshop.WorkshopType.StringId);
				return;
			}
			if (workshop.Owner != newOwner || workshop.WorkshopType != workshopType)
			{
				TaleWorlds.CampaignSystem.Hero oldOwner = workshop.Owner;
				int capital = workshop.Capital > 0 ? workshop.Capital : Campaign.Current.Models.WorkshopModel.InitialCapital;
				workshop.ChangeOwnerOfWorkshop(newOwner, workshopType, capital);
				if (cost > 0 && oldOwner != null && oldOwner != newOwner)
				{
					GiveGoldAction.ApplyBetweenCharacters(newOwner, oldOwner, cost, true);
				}
				CampaignEventDispatcher.Instance.OnWorkshopOwnerChanged(workshop, oldOwner);
			}
			this.EnsureHeroEntity(newOwner);
			this.NotifyWorldAction("workshop_owner", actorHeroStringId, workshopKey, newOwnerHeroStringId, "[COOP] Workshop owner changed.", detailValue, cost, workshopType.StringId);
		}

		private void ApplyWorkshopType(string actorHeroStringId, string workshopKey, string workshopTypeStringId, int ignoreCostValue)
		{
			Workshop workshop = this.FindWorkshop(workshopKey);
			WorkshopType workshopType = this.FindWorkshopType(workshopTypeStringId);
			if (workshop == null || workshopType == null)
			{
				EntityManager.Logger.Warn("[COOP] workshop_type failed: workshop/type missing ({workshop}, {type}).", workshopKey, workshopTypeStringId);
				return;
			}
			if (workshop.WorkshopType != workshopType)
			{
				ChangeProductionTypeOfWorkshopAction.Apply(workshop, workshopType, ignoreCostValue != 0);
			}
			this.NotifyWorldAction("workshop_type", actorHeroStringId, workshopKey, workshopTypeStringId, "[COOP] Workshop production changed.", ignoreCostValue);
		}

		private void ApplyKingdomPolicy(string actorHeroStringId, string kingdomStringId, string policyStringId, int enabledValue)
		{
			TaleWorlds.CampaignSystem.Kingdom kingdom = this.FindKingdom(kingdomStringId);
			PolicyObject policy = this.FindPolicy(policyStringId);
			if (kingdom == null || policy == null)
			{
				EntityManager.Logger.Warn("[COOP] kingdom_policy failed: kingdom/policy missing ({kingdom}, {policy}).", kingdomStringId, policyStringId);
				return;
			}
			if (enabledValue != 0)
			{
				if (!kingdom.HasPolicy(policy))
				{
					kingdom.AddPolicy(policy);
				}
			}
			else if (kingdom.HasPolicy(policy))
			{
				kingdom.RemovePolicy(policy);
			}
			this.NotifyWorldAction("kingdom_policy", actorHeroStringId, kingdomStringId, policyStringId, "[COOP] Kingdom policy changed.", enabledValue);
		}

		private void ApplyRulingClan(string actorHeroStringId, string kingdomStringId, string clanStringId)
		{
			TaleWorlds.CampaignSystem.Kingdom kingdom = this.FindKingdom(kingdomStringId);
			Clan clan = this.FindClan(clanStringId);
			if (kingdom == null || clan == null)
			{
				EntityManager.Logger.Warn("[COOP] ruling_clan failed: kingdom/clan missing ({kingdom}, {clan}).", kingdomStringId, clanStringId);
				return;
			}
			if (kingdom.RulingClan != clan)
			{
				ChangeRulingClanAction.Apply(kingdom, clan);
			}
			this.NotifyWorldAction("ruling_clan", actorHeroStringId, kingdomStringId, clanStringId, "[COOP] Ruling clan changed.");
		}

		private void ApplyEndCaptivity(TaleWorlds.CampaignSystem.Hero prisoner, TaleWorlds.CampaignSystem.Hero facilitator, EndCaptivityDetail detail)
		{
			switch (detail)
			{
				case EndCaptivityDetail.Ransom:
					EndCaptivityAction.ApplyByRansom(prisoner, facilitator);
					break;
				case EndCaptivityDetail.ReleasedAfterPeace:
					EndCaptivityAction.ApplyByPeace(prisoner, facilitator);
					break;
				case EndCaptivityDetail.ReleasedAfterBattle:
					EndCaptivityAction.ApplyByReleasedAfterBattle(prisoner);
					break;
				case EndCaptivityDetail.ReleasedAfterEscape:
					EndCaptivityAction.ApplyByEscape(prisoner, facilitator);
					break;
				case EndCaptivityDetail.Death:
					EndCaptivityAction.ApplyByDeath(prisoner);
					break;
				case EndCaptivityDetail.ReleasedByCompensation:
					EndCaptivityAction.ApplyByReleasedByCompensation(prisoner);
					break;
				default:
					EndCaptivityAction.ApplyByReleasedByChoice(prisoner, facilitator);
					break;
			}
		}

		private IFaction FindFaction(string factionStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(factionStringId))
			{
				return null;
			}
			return Campaign.Current.Factions.FirstOrDefault(f => f.StringId == factionStringId);
		}

		private TaleWorlds.CampaignSystem.Hero FindHero(string heroStringId)
		{
			if (string.IsNullOrEmpty(heroStringId))
			{
				return null;
			}
			return TaleWorlds.CampaignSystem.Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == heroStringId)
				?? TaleWorlds.CampaignSystem.Hero.DeadOrDisabledHeroes.FirstOrDefault(h => h.StringId == heroStringId);
		}

		private TaleWorlds.CampaignSystem.Settlements.Settlement FindSettlement(string settlementStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(settlementStringId))
			{
				return null;
			}
			return Campaign.Current.Settlements.FirstOrDefault(s => s.StringId == settlementStringId);
		}

		private Clan FindClan(string clanStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(clanStringId))
			{
				return null;
			}
			return Clan.All.FirstOrDefault(c => c.StringId == clanStringId);
		}

		private TaleWorlds.CampaignSystem.Kingdom FindKingdom(string kingdomStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(kingdomStringId))
			{
				return null;
			}
			return Campaign.Current.Kingdoms.FirstOrDefault(k => k.StringId == kingdomStringId);
		}

		private PartyBase FindPartyBase(string partyStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(partyStringId))
			{
				return null;
			}
			if (partyStringId.StartsWith("M:", StringComparison.Ordinal))
			{
				string mobilePartyStringId = partyStringId.Substring(2);
				MobileParty mobileParty = MobileParty.All.FirstOrDefault(p => p.StringId == mobilePartyStringId);
				return mobileParty?.Party;
			}
			if (partyStringId.StartsWith("S:", StringComparison.Ordinal))
			{
				return this.FindSettlement(partyStringId.Substring(2))?.Party;
			}
			MobileParty fallbackParty = MobileParty.All.FirstOrDefault(p => p.StringId == partyStringId);
			return fallbackParty?.Party ?? this.FindSettlement(partyStringId)?.Party;
		}

		private Workshop FindWorkshop(string workshopKey)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(workshopKey))
			{
				return null;
			}
			string[] parts = workshopKey.Split(new char[] { '|' }, 2);
			if (parts.Length != 2)
			{
				return null;
			}
			TaleWorlds.CampaignSystem.Settlements.Settlement settlement = this.FindSettlement(parts[0]);
			return settlement?.Town?.Workshops.FirstOrDefault(w => w.Tag == parts[1]);
		}

		private WorkshopType FindWorkshopType(string workshopTypeStringId)
		{
			if (string.IsNullOrEmpty(workshopTypeStringId))
			{
				return null;
			}
			return WorkshopType.Find(workshopTypeStringId);
		}

		private PolicyObject FindPolicy(string policyStringId)
		{
			if (Campaign.Current == null || string.IsNullOrEmpty(policyStringId))
			{
				return null;
			}
			return PolicyObject.All.FirstOrDefault(p => p.StringId == policyStringId);
		}

		private int GetItemCount(ItemRoster roster, ItemObject item)
		{
			if (roster == null || item == null)
			{
				return 0;
			}
			int itemIndex = roster.FindIndexOfItem(item);
			return itemIndex >= 0 ? roster.GetElementNumber(itemIndex) : 0;
		}

		private ItemObject FindItem(string itemStringId)
		{
			if (TaleWorlds.Core.Game.Current == null || string.IsNullOrEmpty(itemStringId))
			{
				return null;
			}
			return TaleWorlds.Core.Game.Current.ObjectManager.GetObject<ItemObject>(itemStringId);
		}

		private CharacterObject FindCharacter(string characterStringId)
		{
			if (TaleWorlds.Core.Game.Current == null || string.IsNullOrEmpty(characterStringId))
			{
				return null;
			}
			return TaleWorlds.Core.Game.Current.ObjectManager.GetObject<CharacterObject>(characterStringId);
		}

		private RailEntityServer EnsureHeroEntity(TaleWorlds.CampaignSystem.Hero hero)
		{
			RailEntityServer entity;
			if (hero == null)
			{
				return null;
			}
			if (this.heroes.TryGetValue(hero, out entity))
			{
				return entity;
			}
			if (!EntityManager.ShouldSyncHero(hero) || !EntityManager.IsValidStringId(hero.StringId))
			{
				return null;
			}
			if (!this.isProcessingRailThreadActions)
			{
				this.QueueRailThreadAction(delegate
				{
					this.AddHeroEntityIfMissing(hero);
				});
				return null;
			}
			return this.AddHeroEntityIfMissing(hero);
		}

		private RailEntityServer AddHeroEntityIfMissing(TaleWorlds.CampaignSystem.Hero hero)
		{
			RailEntityServer entity;
			if (hero == null || !EntityManager.ShouldSyncHero(hero) || !EntityManager.IsValidStringId(hero.StringId))
			{
				return null;
			}
			if (this.heroes.TryGetValue(hero, out entity))
			{
				return entity;
			}
			HeroEntityServer heroEntityServer = this.room.AddNewEntity<HeroEntityServer>(delegate(HeroEntityServer e)
			{
				e.State.HeroStringId = hero.StringId;
				EntityManager.InitializeHeroEntityState(e, hero);
			});
			this.heroes[hero] = heroEntityServer;
			return heroEntityServer;
		}

		private static void InitializeHeroEntityState(HeroEntityServer entity, TaleWorlds.CampaignSystem.Hero hero)
		{
			if (entity == null || hero == null)
			{
				return;
			}

			ClientHeroData.SetHeroHitPoints(hero, ClientHeroData.GetFullHitPoints(hero));
			entity.State.HeroSyncState = new HeroSyncState
			{
				Gold = hero.Gold,
				Health = hero.HitPoints,
				CharacterState = hero.HeroState
			};
		}

		private void RemoveHeroEntityIfPresent(TaleWorlds.CampaignSystem.Hero hero)
		{
			RailEntityServer railEntityServer;
			if (hero != null && this.heroes.TryGetValue(hero, out railEntityServer))
			{
				this.heroes.Remove(hero);
				EntityManager.Logger.Info("[COOP] Hero entity detached without Railgun removal packet: {hero}.", hero.StringId);
			}
		}

		private void NotifyWorldAction(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, string message, int intValue = 0, int intValue2 = 0, string textValue = "")
		{
			try
			{
				InformationManager.DisplayMessage(new InformationMessage(message, Color.FromUint(0x00FF88u)));
				this.room.BroadcastEvent<EventWorldActionNotification>(delegate(EventWorldActionNotification e)
				{
					e.ActionType = actionType ?? string.Empty;
					e.ActorHeroStringId = actorHeroStringId ?? string.Empty;
					e.TargetStringId = targetStringId ?? string.Empty;
					e.SecondaryStringId = secondaryStringId ?? string.Empty;
					e.IntValue = intValue;
					e.IntValue2 = intValue2;
					e.TextValue = textValue ?? string.Empty;
					e.Message = message ?? string.Empty;
				}, 3);
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Warn(ex, "[COOP] Failed to broadcast world action notification.");
			}
		}

		public void BroadcastWorldNotification(string actionType, string actorHeroStringId, string targetStringId, string secondaryStringId, string message, int intValue = 0, int intValue2 = 0, string textValue = "")
		{
			this.NotifyWorldAction(actionType, actorHeroStringId, targetStringId, secondaryStringId, message, intValue, intValue2, textValue);
		}

		public void ProcessRailThreadActions()
		{
			List<Action> actions = null;
			lock (this.railThreadActionLock)
			{
				if (this.railThreadActions.Count > 0)
				{
					actions = this.railThreadActions.ToList();
					this.railThreadActions.Clear();
				}
			}
			if (actions == null)
			{
				return;
			}

			this.isProcessingRailThreadActions = true;
			try
			{
				foreach (Action action in actions)
				{
					try
					{
						action();
					}
					catch (Exception ex)
					{
						EntityManager.Logger.Error(ex, "[COOP] Rail-thread action failed.");
					}
				}
			}
			finally
			{
				this.isProcessingRailThreadActions = false;
			}
		}

		private void QueueRailThreadAction(Action action)
		{
			if (action == null)
			{
				return;
			}

			lock (this.railThreadActionLock)
			{
				this.railThreadActions.Enqueue(action);
			}
		}

		private int GetPlayerPartyCount()
		{
			lock (this.playerPartiesLock)
			{
				return this.playerParties.Count;
			}
		}

		public void SiegeObjectDestroyed(int mapEventId, int objectNetworkId, bool isWall)
		{
			BattleEntityServer battleEntityServer;
			bool flag = !this.battles.TryGetValue(mapEventId, out battleEntityServer);
			if (flag)
			{
				EntityManager.Logger.Warn("SiegeObjectDestroyed: no entity for MapEvent {id}.", mapEventId);
			}
			else
			{
				battleEntityServer.OnSiegeObjectDestroyed(mapEventId, objectNetworkId, isWall);
			}
		}

		public int GetConnectedPlayerCount()
		{
			return this.GetPlayerPartyCount();
		}

		public void RegisterGhostParty(MobileParty party, bool isHostGhost)
		{
			if (party == null || room == null)
			{
				EntityManager.Logger.Warn("[COOP] RegisterGhostParty: party or room is null.");
				return;
			}

			try
			{
				this.QueueRailThreadAction(delegate
				{
					this.AddPartyEntityIfMissing(party);
					EntityManager.Logger.Info("[COOP] Ghost party {id} ({type}) registered with RailgunNet for sync.", party.Party.Index, isHostGhost ? "HostGhost" : "ClientGhost");
				});
			}
			catch (Exception ex)
			{
				EntityManager.Logger.Error(ex, "[COOP] RegisterGhostParty: failed to register party {id}", party.Party.Index);
			}
		}

		private static bool ShouldSyncParty(MobileParty p)
		{
			if (p == null || !p.IsActive) return false;
			if (p == MobileParty.MainParty) return true;
			if (CoopClient.Instance?.GameState?.IsPlayerControlledParty(p) == true) return true;
			return EntityManager.IsCoopPlayerHero(p.LeaderHero);
		}

		private static bool ShouldSyncHero(TaleWorlds.CampaignSystem.Hero h)
		{
			if (h == null) return false;
			if (h == TaleWorlds.CampaignSystem.Hero.MainHero) return true;
			if (CoopClient.Instance?.GameState?.SecondPlayerHero == h) return true;
			return EntityManager.IsCoopPlayerHero(h);
		}

		private static bool IsCoopPlayerHero(TaleWorlds.CampaignSystem.Hero h)
		{
			if (h == null || string.IsNullOrEmpty(h.StringId)) return false;
			return h.StringId.StartsWith("coop_p", StringComparison.Ordinal)
				|| h.StringId.StartsWith("ghost_", StringComparison.Ordinal);
		}

		/// <summary>
		/// StringId'nin sync edilebilir geçerli bir değer olup olmadığını kontrol eder.
		/// null, boş string, literal "NULL" veya "null" string değerleri geçersizdir.
		/// </summary>
		private static bool IsValidStringId(string id)
		{
			return SyncStringId.IsValid(id);
		}

		private static string GetStanceKey(string faction1StringId, string faction2StringId)
		{
			return string.CompareOrdinal(faction1StringId, faction2StringId) <= 0
				? faction1StringId + "|" + faction2StringId
				: faction2StringId + "|" + faction1StringId;
		}

		private sealed class ClientHeroDataBuffer
		{
			public ClientHeroDataBuffer(byte chunkCount)
			{
				this.ChunkCount = chunkCount;
				this.chunks = new string[chunkCount];
			}

			public byte ChunkCount { get; private set; }

			public bool IsComplete
			{
				get
				{
					return this.chunks.All(c => c != null);
				}
			}

			public string Payload
			{
				get
				{
					return string.Concat(this.chunks);
				}
			}

			public void Add(byte index, string chunk)
			{
				if (index < this.chunks.Length)
				{
					this.chunks[index] = chunk ?? string.Empty;
				}
			}

			private readonly string[] chunks;
		}

		public static bool IsApplyingRemoteWorldAction { get; private set; }

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly Dictionary<MobileParty, RailEntityServer> parties = new Dictionary<MobileParty, RailEntityServer>();

		private readonly Dictionary<TaleWorlds.CampaignSystem.Hero, RailEntityServer> heroes = new Dictionary<TaleWorlds.CampaignSystem.Hero, RailEntityServer>();

		private readonly Dictionary<StanceLink, RailEntityServer> stanceLinks = new Dictionary<StanceLink, RailEntityServer>();

		private readonly Dictionary<RailServerPeer, MobileParty> playerParties = new Dictionary<RailServerPeer, MobileParty>();

		private readonly object playerPartiesLock = new object();

		private readonly Queue<Action> railThreadActions = new Queue<Action>();

		private readonly object railThreadActionLock = new object();

		private bool isProcessingRailThreadActions;

		private readonly Dictionary<string, ClientHeroDataBuffer> clientHeroDataBuffers = new Dictionary<string, ClientHeroDataBuffer>();

		private readonly Dictionary<string, string> clientHeroIdAliases = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly object clientHeroDataLock = new object();

		private readonly Dictionary<TaleWorlds.CampaignSystem.Settlements.Settlement, RailEntityServer> settlements = new Dictionary<TaleWorlds.CampaignSystem.Settlements.Settlement, RailEntityServer>();

		private readonly Dictionary<int, BattleEntityServer> battles = new Dictionary<int, BattleEntityServer>();

		private readonly RailServerRoom room;

		private readonly RailServer server;

		private RailServerPeer arbiter;
	}
}
