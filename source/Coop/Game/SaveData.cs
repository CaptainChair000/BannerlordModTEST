using System;
using System.Linq;
using Coop.Multiplayer;
using Coop.Network;
using Coop.Game.Persistence.World;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Save;

namespace Coop.Game
{
	internal class SaveData : ISaveData
	{
		public bool RequiresInitialWorldData
		{
			get
			{
				// Save TCP (port 4202) üzerinden aktarılıyor — UDP kanalından world data istemiyoruz.
				return false;
			}
		}

		public bool Receive(ArraySegment<byte> rawData)
		{
			ByteReader byteReader = new ByteReader(rawData);
			ECommand ecommand = (ECommand)byteReader.Binary.ReadInt32();
			ECommand ecommand2 = ecommand;
			switch (ecommand2)
			{
				case ECommand.InitialWorldState:
					return this.ReceiveWorldState(rawData);
				case ECommand.WorldSnapshot:
					WorldSnapshot.Apply(rawData);
					return true;
				default:
					return false;
			}
		}

		public byte[] SerializeInitialWorldState()
		{
			CampaignEventDispatcher.Instance.OnBeforeSave();
			InMemDriver memStream = new InMemDriver();
			SaveOutput save = null;
			GameLoopRunner.RunOnMainThread(delegate
			{
				save = SaveLoad.SaveGame(TaleWorlds.Core.Game.Current, memStream);
			}, true);
			if (save == null)
			{
				SaveData.Logger.Error("[COOP] SerializeInitialWorldState: SaveGame returned null — cannot send world data.");
				throw new InvalidOperationException("SaveGame returned null.");
			}
			SaveData.Logger.Info(save.ToFriendlyString());
			ByteWriter byteWriter = new ByteWriter();
			byteWriter.Binary.Write(0);
			byteWriter.Binary.Write(save.Data.GetData());
			return byteWriter.ToArray();
		}

		private bool ReceiveWorldState(ArraySegment<byte> rawData)
		{
			InMemDriver inMemDriver = this.DeserializeWorldState(rawData);
			bool flag = inMemDriver == null;
			bool flag2;
			if (flag)
			{
				SaveData.Logger.Error("Error during world state serialization. Abort.");
				flag2 = false;
			}
			else
			{
				LoadGameResult loadResult = SaveLoad.LoadSaveGameData(inMemDriver);
				bool flag3 = loadResult == null;
				if (flag3)
				{
					SaveData.Logger.Error("Unable to load world state. Abort.");
					flag2 = false;
				}
				else
				{
					bool successful = loadResult.LoadResult.Successful;
					if (successful)
					{
						SaveData.Logger.Info(loadResult.ToFriendlyString());
					}
					else
					{
						SaveData.Logger.Error(loadResult.ToFriendlyString());
					}
					GameLoopRunner.RunOnMainThread(delegate
					{
						SaveLoad.LoadGame(loadResult.LoadResult);
					}, true);
					flag2 = true;
				}
			}
			return flag2;
		}

		private InMemDriver DeserializeWorldState(ArraySegment<byte> rawData)
		{
			InMemDriver inMemDriver = new InMemDriver();
			inMemDriver.SetBuffer(rawData.ToArray<byte>());
			return inMemDriver;
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
