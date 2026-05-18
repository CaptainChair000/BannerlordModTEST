using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Common;
using Coop.Game.Patch;
using Coop.Game.Persistence.Battle;
using Coop.Game.Persistence.Settlement;
using Coop.Game.Persistence.World;
using Coop.Multiplayer;
using Coop.Multiplayer.Network;
using Coop.Sync;
using JetBrains.Annotations;
using RailgunNet.Connection.Client;

namespace Coop.Game.Persistence
{
	public class PersistenceClient : IUpdateable
	{
		public PersistenceClient(IEnvironmentClient environment)
		{
			this.environment = environment;
			this.railClient = new RailClient(Registry.Client(environment));
			this.room = this.railClient.StartRoom();
			GameEnvironmentClient clientEnv = environment as GameEnvironmentClient;
			bool flag = clientEnv != null;
			if (flag)
			{
				IBattleEnvironment battleEnv = clientEnv;
				BattlePatch.BattleEnvironment = battleEnv;
				SiegePatch.BattleEnvironment = battleEnv;
				clientEnv.RaiseBattleRequest = delegate(int mapEventId, int heroId, bool isSiege)
				{
					this.room.RaiseEvent<EventBattleRequest>(delegate(EventBattleRequest e)
					{
						e.MapEventId = mapEventId;
						e.InitiatorHeroId = heroId;
						e.IsSiege = isSiege;
						e.PartnerHeroStringId = battleEnv.PartnerHeroStringId;
					}, 3);
				};
				clientEnv.RaiseAgentState = delegate(int mapEventId, CoopAgentData data)
				{
					this.room.RaiseEvent<EventAgentState>(delegate(EventAgentState e)
					{
						e.EntityId = clientEnv.ActiveBattleEntityId;
						e.AgentIndex = data.AgentIndex;
						e.PosX = data.Position.x;
						e.PosY = data.Position.y;
						e.PosZ = data.Position.z;
						e.DirX = data.Direction.x;
						e.DirY = data.Direction.y;
						e.Health = data.Health;
						e.IsAlive = data.IsAlive;
						e.InputVecX = data.InputVector.x;
						e.InputVecY = data.InputVector.y;
						e.LookDirX = data.LookDirection.x;
						e.LookDirY = data.LookDirection.y;
						e.LookDirZ = data.LookDirection.z;
						e.IsRunning = data.IsRunning;
						e.IsCrouching = data.IsCrouching;
						e.ActionName = data.ActionName ?? string.Empty;
					}, 3);
				};
				clientEnv.RaiseBattleResult = delegate(int mapEventId, bool attackerWon, string label)
				{
					this.room.RaiseEvent<EventBattleResult>(delegate(EventBattleResult e)
					{
						e.EntityId = clientEnv.ActiveBattleEntityId;
						e.AttackerWon = attackerWon;
						e.ResultLabel = label;
					}, 3);
				};
				clientEnv.RaiseArmyState = delegate(int mapEventId, List<EventArmyState.ArmyAgentData> agents)
				{
					EventArmyState ev = new EventArmyState();
					ev.BattleEntityId = clientEnv.ActiveBattleEntityId;
					foreach (EventArmyState.ArmyAgentData armyAgentData in agents)
					{
						ev.Agents.Add(armyAgentData);
					}
					ev.Pack();
					this.room.RaiseEvent<EventArmyState>(delegate(EventArmyState e)
					{
						e.BattleEntityId = ev.BattleEntityId;
						e.PackedPayload = ev.PackedPayload;
					}, 3);
				};
				clientEnv.RaiseSettlementEnterAction = delegate(string settlementId, string heroId)
				{
					this.room.RaiseEvent<EventSettlementEnter>(delegate(EventSettlementEnter e)
					{
						e.SettlementStringId = settlementId;
						e.HeroStringId = heroId;
					}, 3);
				};
				clientEnv.RaiseSettlementLeaveAction = delegate(string settlementId, string heroId)
				{
					this.room.RaiseEvent<EventSettlementLeave>(delegate(EventSettlementLeave e)
					{
						e.SettlementStringId = settlementId;
						e.HeroStringId = heroId;
					}, 3);
				};
				clientEnv.RaiseSettlementTradeDelegate = delegate(string settlementId, string heroId, string itemId, int count, int price)
				{
					this.room.RaiseEvent<EventSettlementTradeAction>(delegate(EventSettlementTradeAction e)
					{
						e.SettlementStringId = settlementId;
						e.HeroStringId = heroId;
						e.ItemStringId = itemId;
						e.Count = count;
						e.Price = price;
					}, 3);
				};
				clientEnv.RaiseSettlementGarrisonAction = delegate(string settlementId, string heroId, string troopId, int delta)
				{
					this.room.RaiseEvent<EventSettlementGarrisonChange>(delegate(EventSettlementGarrisonChange e)
					{
						e.SettlementStringId = settlementId;
						e.HeroStringId = heroId;
						e.TroopStringId = troopId;
						e.CountDelta = delta;
					}, 3);
				};
				clientEnv.RaiseWorldActionDelegate = delegate(string actionType, string actorHeroId, string targetId, string secondaryId, int intValue, int intValue2, string textValue)
				{
					this.room.RaiseEvent<EventWorldActionRequest>(delegate(EventWorldActionRequest e)
					{
						e.ActionType = actionType ?? string.Empty;
						e.ActorHeroStringId = actorHeroId ?? string.Empty;
						e.TargetStringId = targetId ?? string.Empty;
						e.SecondaryStringId = secondaryId ?? string.Empty;
						e.IntValue = intValue;
						e.IntValue2 = intValue2;
						e.TextValue = textValue ?? string.Empty;
					}, 3);
				};
			}
		}

		public void Update(TimeSpan frameTime)
		{
			List<object> list = new List<object>();
			using (Dictionary<ISyncable, Dictionary<object, BufferedData>>.Enumerator enumerator = FieldWatcher.BufferedChanges.GetEnumerator())
			{
				while (enumerator.MoveNext())
				{
					KeyValuePair<ISyncable, Dictionary<object, BufferedData>> fieldBuffer = enumerator.Current;
					ISyncable key = fieldBuffer.Key;
					foreach (KeyValuePair<object, BufferedData> keyValuePair in fieldBuffer.Value)
					{
						object key2 = keyValuePair.Key;
						bool flag = this.CheckShouldRemove(key, key2, keyValuePair.Value);
						if (flag)
						{
							list.Add(keyValuePair.Key);
						}
						else
						{
							bool flag2 = !keyValuePair.Value.Sent;
							if (flag2)
							{
								ISyncable key3 = fieldBuffer.Key;
								Action<object> syncHandler = key3.GetSyncHandler(key2);
								if (syncHandler != null)
								{
									syncHandler(keyValuePair.Value.ToSend);
								}
								Action<object> syncHandler2 = key3.GetSyncHandler(SyncableInstance.Any);
								if (syncHandler2 != null)
								{
									syncHandler2(keyValuePair.Value.ToSend);
								}
								keyValuePair.Value.Sent = true;
							}
						}
					}
					list.ForEach(delegate(object o)
					{
						fieldBuffer.Value.Remove(o);
					});
					list.Clear();
				}
			}
			this.railClient.Update();
		}

		public void SetConnection([CanBeNull] ConnectionClient connection)
		{
			this.railClient.SetPeer((RailNetPeerWrapper)((connection != null) ? connection.GameStatePersistence : null));
		}

		public void SendClientReady(string heroStringId, string heroNameBase64, string cultureStringId, bool isFemale, string heroData)
		{
			this.room.RaiseEvent<EventClientReady>(delegate(EventClientReady e)
			{
				e.HeroStringId = heroStringId ?? string.Empty;
				e.HeroNameBase64 = heroNameBase64 ?? string.Empty;
				e.CultureStringId = cultureStringId ?? string.Empty;
				e.IsFemale = isFemale;
			}, 3);
			this.SendClientHeroDataChunks(heroStringId, heroData);
		}

		private void SendClientHeroDataChunks(string heroStringId, string heroData)
		{
			if (string.IsNullOrEmpty(heroStringId) || string.IsNullOrEmpty(heroData))
			{
				return;
			}

			string[] chunks = ClientHeroData.SplitChunks(heroData).ToArray();
			if (chunks.Length == 0)
			{
				return;
			}
			if (chunks.Length > byte.MaxValue)
			{
				chunks = chunks.Take(byte.MaxValue).ToArray();
			}

			byte chunkCount = (byte)chunks.Length;
			for (int i = 0; i < chunks.Length; i++)
			{
				byte chunkIndex = (byte)i;
				string chunk = chunks[i];
				this.room.RaiseEvent<EventClientHeroDataChunk>(delegate(EventClientHeroDataChunk e)
				{
					e.HeroStringId = heroStringId ?? string.Empty;
					e.ChunkIndex = chunkIndex;
					e.ChunkCount = chunkCount;
					e.DataChunk = chunk ?? string.Empty;
				}, 3);
			}
		}

		private bool CheckShouldRemove(ISyncable syncable, object instance, BufferedData buffer)
		{
			bool flag = buffer.Sent && object.Equals(buffer.ToSend, buffer.Actual);
			bool flag2;
			if (flag)
			{
				flag2 = true;
			}
			else
			{
				object obj = syncable.Get(instance);
				bool flag3 = object.Equals(obj, buffer.Actual);
				if (flag3)
				{
					flag2 = false;
				}
				else
				{
					bool sent = buffer.Sent;
					if (sent)
					{
						flag2 = true;
					}
					else
					{
						buffer.Actual = obj;
						flag2 = false;
					}
				}
			}
			return flag2;
		}

		private readonly IEnvironmentClient environment;

		private readonly RailClient railClient;

		private readonly RailClientRoom room;
	}
}
