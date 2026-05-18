using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using TaleWorlds.Library;
using TaleWorlds.Library.CodeGeneration;
using TaleWorlds.SaveSystem.Definition;
using TaleWorlds.SaveSystem.Load;
using TaleWorlds.SaveSystem.Resolvers;
using TaleWorlds.SaveSystem.Save;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: Debuggable(DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints)]
[assembly: TargetFramework(".NETStandard,Version=v2.0", FrameworkDisplayName = "")]
[assembly: AssemblyCompany("TaleWorlds.SaveSystem")]
[assembly: AssemblyConfiguration("Shipping_Client")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]
[assembly: AssemblyProduct("TaleWorlds.SaveSystem")]
[assembly: AssemblyTitle("TaleWorlds.SaveSystem")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace TaleWorlds.SaveSystem
{
	public class AsyncFileSaveDriver : ISaveDriver
	{
		private FileDriver _saveDriver;

		private Task _currentNonSaveTask;

		private Task<SaveResultWithMessage> _currentSaveTask;

		public AsyncFileSaveDriver()
		{
			_saveDriver = new FileDriver();
		}

		private void WaitPreviousTask()
		{
			Task currentNonSaveTask = _currentNonSaveTask;
			Task<SaveResultWithMessage> currentSaveTask = _currentSaveTask;
			if (currentNonSaveTask != null && !currentNonSaveTask.IsCompleted)
			{
				using (new PerformanceTestBlock("AsyncFileSaveDriver::Save - waiting previous save"))
				{
					currentNonSaveTask.Wait();
					return;
				}
			}
			if (currentSaveTask != null && !currentSaveTask.IsCompleted)
			{
				using (new PerformanceTestBlock("MBAsyncSaveDriver::Save - waiting previous save"))
				{
					currentSaveTask.Wait();
				}
			}
		}

		Task<SaveResultWithMessage> ISaveDriver.Save(string saveName, int version, MetaData metaData, GameData gameData)
		{
			WaitPreviousTask();
			_currentSaveTask = Task.Run(delegate
			{
				Task<SaveResultWithMessage> result = _saveDriver.Save(saveName, version, metaData, gameData);
				_currentNonSaveTask = null;
				return result;
			});
			return _currentSaveTask;
		}

		SaveGameFileInfo[] ISaveDriver.GetSaveGameFileInfos()
		{
			WaitPreviousTask();
			return _saveDriver.GetSaveGameFileInfos();
		}

		string[] ISaveDriver.GetSaveGameFileNames()
		{
			WaitPreviousTask();
			return _saveDriver.GetSaveGameFileNames();
		}

		MetaData ISaveDriver.LoadMetaData(string saveName)
		{
			WaitPreviousTask();
			return _saveDriver.LoadMetaData(saveName);
		}

		LoadData ISaveDriver.Load(string saveName)
		{
			WaitPreviousTask();
			return _saveDriver.Load(saveName);
		}

		bool ISaveDriver.Delete(string saveName)
		{
			WaitPreviousTask();
			return _saveDriver.Delete(saveName);
		}

		bool ISaveDriver.IsSaveGameFileExists(string saveName)
		{
			WaitPreviousTask();
			return _saveDriver.IsSaveGameFileExists(saveName);
		}

		bool ISaveDriver.IsWorkingAsync()
		{
			return true;
		}
	}
	[AttributeUsage(AttributeTargets.Method)]
	public class LateLoadInitializationCallback : Attribute
	{
	}
	[AttributeUsage(AttributeTargets.Method)]
	public class LoadInitializationCallback : Attribute
	{
	}
	[AttributeUsage(AttributeTargets.Field)]
	public class SaveableFieldAttribute : Attribute
	{
		public short LocalSaveId { get; set; }

		public SaveableFieldAttribute(short localSaveId)
		{
			LocalSaveId = localSaveId;
		}
	}
	[AttributeUsage(AttributeTargets.Interface)]
	public class SaveableInterfaceAttribute : Attribute
	{
		public int SaveId { get; set; }

		public SaveableInterfaceAttribute(int saveId)
		{
			SaveId = saveId;
		}
	}
	[AttributeUsage(AttributeTargets.Property)]
	public class SaveablePropertyAttribute : Attribute
	{
		public short LocalSaveId { get; set; }

		public SaveablePropertyAttribute(short localSaveId)
		{
			LocalSaveId = localSaveId;
		}
	}
	[AttributeUsage(AttributeTargets.Class)]
	public class SaveableRootClassAttribute : Attribute
	{
		public int SaveId { get; set; }

		public SaveableRootClassAttribute(int saveId)
		{
			SaveId = saveId;
		}
	}
	internal static class BinaryWriterFactory
	{
		private static ThreadLocal<Stack<TaleWorlds.Library.BinaryWriter>> _binaryWriters;

		public static TaleWorlds.Library.BinaryWriter GetBinaryWriter()
		{
			if (_binaryWriters.Value == null)
			{
				_binaryWriters.Value = new Stack<TaleWorlds.Library.BinaryWriter>();
			}
			Stack<TaleWorlds.Library.BinaryWriter> value = _binaryWriters.Value;
			TaleWorlds.Library.BinaryWriter binaryWriter = null;
			if (value.Count != 0)
			{
				return value.Pop();
			}
			return new TaleWorlds.Library.BinaryWriter(4096);
		}

		public static void ReleaseBinaryWriter(TaleWorlds.Library.BinaryWriter writer)
		{
			if (_binaryWriters != null)
			{
				if (_binaryWriters.Value == null)
				{
					TaleWorlds.Library.Debug.Print("Release used before Get");
					_binaryWriters.Value = new Stack<TaleWorlds.Library.BinaryWriter>();
				}
				writer.Clear();
				_binaryWriters.Value.Push(writer);
			}
			else
			{
				TaleWorlds.Library.Debug.FailedAssert("_binaryWriters != null", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\BinaryWriterFactory.cs", "ReleaseBinaryWriter", 46);
			}
		}

		public static void Initialize()
		{
			_binaryWriters = new ThreadLocal<Stack<TaleWorlds.Library.BinaryWriter>>();
		}

		public static void Release()
		{
			_binaryWriters.Dispose();
			_binaryWriters = null;
		}
	}
	public enum ContainerType
	{
		None,
		List,
		Dictionary,
		Array,
		Queue,
		CustomList,
		CustomReadOnlyList
	}
	public class FileDriver : ISaveDriver
	{
		public const string SaveDirectoryName = "Game Saves";

		public static PlatformDirectoryPath SavePath
		{
			get
			{
				string path = "Game Saves\\";
				return new PlatformDirectoryPath(PlatformFileType.User, path);
			}
		}

		public static PlatformFilePath GetSaveFilePath(string fileName)
		{
			return new PlatformFilePath(SavePath, fileName);
		}

		public Task<SaveResultWithMessage> Save(string saveName, int version, MetaData metaData, GameData gameData)
		{
			SaveResult result = SaveResult.FileDriverFailure;
			PlatformFilePath saveFilePath = GetSaveFilePath(saveName + ".sav");
			MemoryStream memoryStream = new MemoryStream();
			metaData.Add("Version", version.ToString());
			metaData.Serialize(memoryStream);
			using (DeflateStream output = new DeflateStream(memoryStream, CompressionLevel.Fastest, leaveOpen: true))
			{
				using System.IO.BinaryWriter writer = new System.IO.BinaryWriter(output);
				GameData.Write(writer, gameData);
			}
			if (memoryStream.TryGetBuffer(out var buffer))
			{
				byte[] array = buffer.Array;
				Array.Resize(ref array, buffer.Count);
				result = FileHelper.SaveFile(saveFilePath, array);
			}
			memoryStream.Close();
			string error = Common.PlatformFileHelper.GetError();
			return Task.FromResult(new SaveResultWithMessage(result, error));
		}

		public MetaData LoadMetaData(string saveName)
		{
			byte[] metaDataContent = FileHelper.GetMetaDataContent(GetSaveFilePath(saveName + ".sav"));
			if (metaDataContent != null)
			{
				return MetaData.Deserialize(new MemoryStream(metaDataContent));
			}
			TaleWorlds.Library.Debug.Print("[Load meta data error]: " + saveName);
			return null;
		}

		public LoadData Load(string saveName)
		{
			byte[] fileContent = FileHelper.GetFileContent(GetSaveFilePath(saveName + ".sav"));
			if (fileContent != null)
			{
				MemoryStream stream = new MemoryStream(fileContent);
				MetaData metaData = MetaData.Deserialize(stream);
				using DeflateStream input = new DeflateStream(stream, CompressionMode.Decompress);
				try
				{
					GameData gameData;
					if (GetApplicationVersionOfMetaData(metaData) < ApplicationVersion.FromString("v1.1.0"))
					{
						gameData = LegacyGameDataDeserializer.Deserialize(stream);
						return new LoadData(metaData, gameData);
					}
					using (System.IO.BinaryReader reader = new System.IO.BinaryReader(input))
					{
						gameData = GameData.Read(reader);
					}
					return new LoadData(metaData, gameData);
				}
				catch (Exception ex)
				{
					TaleWorlds.Library.Debug.Print(ex.ToString());
					return null;
				}
			}
			TaleWorlds.Library.Debug.Print("[Load error]: " + saveName);
			return null;
		}

		public SaveGameFileInfo[] GetSaveGameFileInfos()
		{
			PlatformFilePath[] files = FileHelper.GetFiles(SavePath, "*.sav", SearchOption.TopDirectoryOnly);
			List<SaveGameFileInfo> list = new List<SaveGameFileInfo>((files != null) ? files.Length : 0);
			if (files != null)
			{
				foreach (PlatformFilePath platformFilePath in files)
				{
					string fileNameWithoutExtension = platformFilePath.GetFileNameWithoutExtension();
					MetaData metaData = SaveManager.LoadMetaData(fileNameWithoutExtension, this);
					SaveGameFileInfo saveGameFileInfo = new SaveGameFileInfo();
					saveGameFileInfo.Name = fileNameWithoutExtension;
					saveGameFileInfo.MetaData = metaData;
					saveGameFileInfo.IsCorrupted = metaData == null || GetApplicationVersionOfMetaData(metaData) == ApplicationVersion.Empty;
					list.Add(saveGameFileInfo);
				}
			}
			return list.ToArray();
		}

		private ApplicationVersion GetApplicationVersionOfMetaData(MetaData metaData)
		{
			string text = metaData?["ApplicationVersion"];
			if (text == null)
			{
				return ApplicationVersion.Empty;
			}
			return ApplicationVersion.FromString(text);
		}

		public string[] GetSaveGameFileNames()
		{
			List<string> list = new List<string>();
			PlatformFilePath[] files = FileHelper.GetFiles(SavePath, "*.sav", SearchOption.TopDirectoryOnly);
			if (files != null)
			{
				foreach (PlatformFilePath platformFilePath in files)
				{
					string fileNameWithoutExtension = platformFilePath.GetFileNameWithoutExtension();
					list.Add(fileNameWithoutExtension);
				}
			}
			return list.ToArray();
		}

		public bool Delete(string saveName)
		{
			PlatformFilePath saveFilePath = GetSaveFilePath(saveName + ".sav");
			if (FileHelper.FileExists(saveFilePath))
			{
				FileHelper.DeleteFile(saveFilePath);
				return true;
			}
			return false;
		}

		public bool IsSaveGameFileExists(string saveName)
		{
			return FileHelper.FileExists(GetSaveFilePath(saveName + ".sav"));
		}

		public bool IsWorkingAsync()
		{
			return false;
		}
	}
	[Serializable]
	public class GameData
	{
		public byte[] Header { get; internal set; }

		public byte[] Strings { get; internal set; }

		public byte[][] ObjectData { get; internal set; }

		public byte[][] ContainerData { get; internal set; }

		public int TotalSize
		{
			get
			{
				int num = Header.Length;
				num += Strings.Length;
				for (int i = 0; i < ObjectData.Length; i++)
				{
					num += ObjectData[i].Length;
				}
				for (int j = 0; j < ContainerData.Length; j++)
				{
					num += ContainerData[j].Length;
				}
				return num;
			}
		}

		public GameData(byte[] header, byte[] strings, byte[][] objectData, byte[][] containerData)
		{
			Header = header;
			Strings = strings;
			ObjectData = objectData;
			ContainerData = containerData;
		}

		public GameData()
		{
		}

		public void Inspect()
		{
			TaleWorlds.Library.Debug.Print($"Header Size: {Header.Length} Strings Size: {Strings.Length} Object Size: {ObjectData.Length} Container Size: {ContainerData.Length}");
			float num = (float)TotalSize / 1048576f;
			TaleWorlds.Library.Debug.Print($"Total size: {num:##.00} MB");
		}

		public static GameData CreateFrom(byte[] readBytes)
		{
			TaleWorlds.Library.BinaryReader binaryReader = new TaleWorlds.Library.BinaryReader(readBytes);
			int length = binaryReader.ReadInt();
			byte[] header = binaryReader.ReadBytes(length);
			int length2 = binaryReader.ReadInt();
			byte[] strings = binaryReader.ReadBytes(length2);
			int num = binaryReader.ReadInt();
			byte[][] array = new byte[num][];
			for (int i = 0; i < num; i++)
			{
				int length3 = binaryReader.ReadInt();
				byte[] array2 = binaryReader.ReadBytes(length3);
				array[i] = array2;
			}
			int num2 = binaryReader.ReadInt();
			byte[][] array3 = new byte[num2][];
			for (int j = 0; j < num2; j++)
			{
				int length4 = binaryReader.ReadInt();
				byte[] array4 = binaryReader.ReadBytes(length4);
				array3[j] = array4;
			}
			return new GameData(header, strings, array, array3);
		}

		public byte[] GetData()
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter();
			binaryWriter.WriteInt(Header.Length);
			binaryWriter.WriteBytes(Header);
			binaryWriter.WriteInt(Strings.Length);
			binaryWriter.WriteBytes(Strings);
			binaryWriter.WriteInt(ObjectData.Length);
			byte[][] objectData = ObjectData;
			foreach (byte[] array in objectData)
			{
				binaryWriter.WriteInt(array.Length);
				binaryWriter.WriteBytes(array);
			}
			binaryWriter.WriteInt(ContainerData.Length);
			objectData = ContainerData;
			foreach (byte[] array2 in objectData)
			{
				binaryWriter.WriteInt(array2.Length);
				binaryWriter.WriteBytes(array2);
			}
			return binaryWriter.GetFinalData();
		}

		public static void Write(System.IO.BinaryWriter writer, GameData gameData)
		{
			writer.Write(gameData.Header.Length);
			writer.Write(gameData.Header);
			writer.Write(gameData.ObjectData.Length);
			byte[][] objectData = gameData.ObjectData;
			foreach (byte[] array in objectData)
			{
				writer.Write(array.Length);
				writer.Write(array);
			}
			writer.Write(gameData.ContainerData.Length);
			objectData = gameData.ContainerData;
			foreach (byte[] array2 in objectData)
			{
				writer.Write(array2.Length);
				writer.Write(array2);
			}
			writer.Write(gameData.Strings.Length);
			writer.Write(gameData.Strings);
		}

		public static GameData Read(System.IO.BinaryReader reader)
		{
			int count = reader.ReadInt32();
			byte[] header = reader.ReadBytes(count);
			int num = reader.ReadInt32();
			byte[][] array = new byte[num][];
			for (int i = 0; i < num; i++)
			{
				int count2 = reader.ReadInt32();
				array[i] = reader.ReadBytes(count2);
			}
			int num2 = reader.ReadInt32();
			byte[][] array2 = new byte[num2][];
			for (int j = 0; j < num2; j++)
			{
				int count3 = reader.ReadInt32();
				array2[j] = reader.ReadBytes(count3);
			}
			int count4 = reader.ReadInt32();
			byte[] strings = reader.ReadBytes(count4);
			return new GameData(header, strings, array, array2);
		}

		public bool IsEqualTo(GameData gameData)
		{
			bool num = CompareByteArrays(Header, gameData.Header, "Header");
			bool flag = CompareByteArrays(Strings, gameData.Strings, "Strings");
			bool flag2 = CompareByteArrays(ObjectData, gameData.ObjectData, "ObjectData");
			bool flag3 = CompareByteArrays(ContainerData, gameData.ContainerData, "ContainerData");
			return num && flag && flag2 && flag3;
		}

		private bool CompareByteArrays(byte[] arr1, byte[] arr2, string name)
		{
			if (arr1.Length != arr2.Length)
			{
				TaleWorlds.Library.Debug.FailedAssert(name + " failed length comparison.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\GameData.cs", "CompareByteArrays", 192);
				return false;
			}
			for (int i = 0; i < arr1.Length; i++)
			{
				if (arr1[i] != arr2[i])
				{
					TaleWorlds.Library.Debug.FailedAssert($"{name} failed byte comparison at index {i}.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\GameData.cs", "CompareByteArrays", 200);
					return false;
				}
			}
			return true;
		}

		private bool CompareByteArrays(byte[][] arr1, byte[][] arr2, string name)
		{
			if (arr1.Length != arr2.Length)
			{
				TaleWorlds.Library.Debug.FailedAssert(name + " failed length comparison.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\GameData.cs", "CompareByteArrays", 211);
				return false;
			}
			for (int i = 0; i < arr1.Length; i++)
			{
				if (arr1[i].Length != arr2[i].Length)
				{
					TaleWorlds.Library.Debug.FailedAssert(name + " failed length comparison.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\GameData.cs", "CompareByteArrays", 218);
					return false;
				}
				for (int j = 0; j < arr1[i].Length; j++)
				{
					if (arr1[i][j] != arr2[i][j])
					{
						TaleWorlds.Library.Debug.FailedAssert($"{name} failed byte comparison at index {i}-{j}.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\GameData.cs", "CompareByteArrays", 226);
					}
				}
			}
			return true;
		}
	}
	public class InMemDriver : ISaveDriver
	{
		private byte[] _data;

		public Task<SaveResultWithMessage> Save(string saveName, int version, MetaData metaData, GameData gameData)
		{
			byte[] data = gameData.GetData();
			MemoryStream memoryStream = new MemoryStream();
			metaData.Add("version", version.ToString());
			metaData.Serialize(memoryStream);
			memoryStream.Write(data, 0, data.Length);
			_data = memoryStream.GetBuffer();
			return Task.FromResult(SaveResultWithMessage.Default);
		}

		public MetaData LoadMetaData(string saveName)
		{
			MemoryStream memoryStream = new MemoryStream(_data);
			MetaData result = MetaData.Deserialize(memoryStream);
			memoryStream.Close();
			return result;
		}

		public LoadData Load(string saveName)
		{
			MemoryStream memoryStream = new MemoryStream(_data);
			MetaData metaData = MetaData.Deserialize(memoryStream);
			byte[] array = new byte[memoryStream.Length - memoryStream.Position];
			memoryStream.Read(array, 0, array.Length);
			GameData gameData = GameData.CreateFrom(array);
			return new LoadData(metaData, gameData);
		}

		public SaveGameFileInfo[] GetSaveGameFileInfos()
		{
			return new SaveGameFileInfo[0];
		}

		public string[] GetSaveGameFileNames()
		{
			return new string[0];
		}

		public bool Delete(string saveName)
		{
			_data = new byte[0];
			return true;
		}

		public bool IsSaveGameFileExists(string saveName)
		{
			return false;
		}

		public bool IsWorkingAsync()
		{
			return false;
		}
	}
	public interface ISaveDriver
	{
		Task<SaveResultWithMessage> Save(string saveName, int version, MetaData metaData, GameData gameData);

		SaveGameFileInfo[] GetSaveGameFileInfos();

		string[] GetSaveGameFileNames();

		MetaData LoadMetaData(string saveName);

		LoadData Load(string saveName);

		bool Delete(string saveName);

		bool IsSaveGameFileExists(string saveName);

		bool IsWorkingAsync();
	}
	public interface ISavedStruct
	{
		bool IsDefault();
	}
	public static class LegacyGameDataDeserializer
	{
		public static GameData Deserialize(Stream stream)
		{
			Dictionary<int, object> dictionary = new Dictionary<int, object>();
			using MemoryStream memoryStream = new MemoryStream();
			using (DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress, leaveOpen: true))
			{
				deflateStream.CopyTo(memoryStream);
			}
			memoryStream.Position = 0L;
			using System.IO.BinaryReader binaryReader = new System.IO.BinaryReader(memoryStream);
			if (binaryReader.ReadByte() != 0)
			{
				throw new InvalidDataException("Expected SerializationHeaderRecord.");
			}
			binaryReader.BaseStream.Position += 16L;
			if (binaryReader.ReadByte() != 12)
			{
				throw new InvalidDataException("Expected BinaryLibrary record.");
			}
			binaryReader.ReadInt32();
			binaryReader.ReadString();
			if (binaryReader.ReadByte() != 5)
			{
				throw new InvalidDataException("Expected GameData ClassWithMembersAndTypes record.");
			}
			binaryReader.ReadInt32();
			binaryReader.ReadString();
			int num = binaryReader.ReadInt32();
			for (int i = 0; i < num; i++)
			{
				binaryReader.ReadString();
			}
			binaryReader.ReadBytes(4);
			binaryReader.ReadBytes(2);
			binaryReader.ReadString();
			binaryReader.ReadString();
			binaryReader.ReadInt32();
			if (binaryReader.ReadByte() != 9)
			{
				throw new InvalidDataException("Expected MemberReference.");
			}
			int key = binaryReader.ReadInt32();
			if (binaryReader.ReadByte() != 9)
			{
				throw new InvalidDataException("Expected MemberReference.");
			}
			int key2 = binaryReader.ReadInt32();
			if (binaryReader.ReadByte() != 9)
			{
				throw new InvalidDataException("Expected MemberReference.");
			}
			int key3 = binaryReader.ReadInt32();
			if (binaryReader.ReadByte() != 9)
			{
				throw new InvalidDataException("Expected MemberReference.");
			}
			int key4 = binaryReader.ReadInt32();
			while (binaryReader.BaseStream.Position < binaryReader.BaseStream.Length)
			{
				byte b = binaryReader.ReadByte();
				if (b == 11)
				{
					break;
				}
				int key5 = binaryReader.ReadInt32();
				switch (b)
				{
				case 15:
				{
					int count = binaryReader.ReadInt32();
					binaryReader.ReadByte();
					dictionary[key5] = binaryReader.ReadBytes(count);
					break;
				}
				case 7:
				{
					binaryReader.ReadByte();
					binaryReader.ReadInt32();
					int num2 = binaryReader.ReadInt32();
					if (binaryReader.ReadByte() == 7)
					{
						binaryReader.ReadByte();
					}
					int[] array = new int[num2];
					for (int j = 0; j < num2; j++)
					{
						if (binaryReader.ReadByte() != 9)
						{
							throw new InvalidDataException("Expected MemberReference for jagged array element.");
						}
						array[j] = binaryReader.ReadInt32();
					}
					dictionary[key5] = array;
					break;
				}
				}
			}
			GameData gameData = new GameData
			{
				Header = (byte[])dictionary[key],
				Strings = (byte[])dictionary[key2]
			};
			int[] array2 = (int[])dictionary[key3];
			gameData.ObjectData = new byte[array2.Length][];
			for (int k = 0; k < array2.Length; k++)
			{
				gameData.ObjectData[k] = (byte[])dictionary[array2[k]];
			}
			int[] array3 = (int[])dictionary[key4];
			gameData.ContainerData = new byte[array3.Length][];
			for (int l = 0; l < array3.Length; l++)
			{
				gameData.ContainerData[l] = (byte[])dictionary[array3[l]];
			}
			return gameData;
		}
	}
	public class LoadData
	{
		public MetaData MetaData { get; private set; }

		public GameData GameData { get; private set; }

		public LoadData(MetaData metaData, GameData gameData)
		{
			MetaData = metaData;
			GameData = gameData;
		}
	}
	public class MetaData
	{
		[JsonProperty("List")]
		private Dictionary<string, string> _list = new Dictionary<string, string>();

		[JsonIgnore]
		public int Count => _list.Count;

		public string this[string key]
		{
			get
			{
				if (!_list.ContainsKey(key))
				{
					return null;
				}
				return _list[key];
			}
			set
			{
				_list[key] = value;
			}
		}

		[JsonIgnore]
		public Dictionary<string, string>.KeyCollection Keys => _list.Keys;

		public void Add(string key, string value)
		{
			_list.Add(key, value);
		}

		public bool TryGetValue(string key, out string value)
		{
			return _list.TryGetValue(key, out value);
		}

		public void Serialize(Stream stream)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(this));
			stream.Write(BitConverter.GetBytes(bytes.Length), 0, 4);
			stream.Write(bytes, 0, bytes.Length);
		}

		public static MetaData Deserialize(Stream stream)
		{
			try
			{
				byte[] array = new byte[4];
				stream.Read(array, 0, 4);
				int num = BitConverter.ToInt32(array, 0);
				byte[] array2 = new byte[num];
				stream.Read(array2, 0, num);
				return JsonConvert.DeserializeObject<MetaData>(Encoding.UTF8.GetString(array2));
			}
			catch
			{
				return null;
			}
		}
	}
	public static class MetaDataExtensions
	{
		public static ApplicationVersion GetApplicationVersion(this MetaData metaData)
		{
			string text = metaData?["ApplicationVersion"];
			if (text == null)
			{
				return ApplicationVersion.Empty;
			}
			return ApplicationVersion.FromString(text);
		}
	}
	public class SaveableBasicTypeDefiner : SaveableTypeDefiner
	{
		public SaveableBasicTypeDefiner()
			: base(30000)
		{
		}

		protected internal override void DefineBasicTypes()
		{
			AddBasicTypeDefinition(typeof(int), 1, new IntBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(uint), 2, new UintBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(short), 3, new ShortBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(ushort), 4, new UshortBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(byte), 5, new ByteBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(sbyte), 6, new SbyteBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(float), 7, new FloatBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(double), 8, new DoubleBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(long), 9, new LongBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(ulong), 10, new UlongBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Vec2), 11, new Vec2BasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Vec2i), 12, new Vec2iBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Vec3), 13, new Vec3BasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Vec3i), 14, new Vec3iBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Mat2), 15, new Mat2BasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Mat3), 16, new Mat3BasicTypeSerializer());
			AddBasicTypeDefinition(typeof(MatrixFrame), 17, new MatrixFrameBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Quaternion), 18, new QuaternionBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(Color), 19, new ColorBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(bool), 20, new BoolBasicTypeSerializer());
			AddBasicTypeDefinition(typeof(string), 21, new StringSerializer());
		}

		protected internal override void DefineClassTypes()
		{
			AddClassDefinition(typeof(object), 0);
			AddClassDefinitionWithCustomFields(typeof(Tuple<, >), 100, new Tuple<string, short>[2]
			{
				new Tuple<string, short>("m_Item1", 1),
				new Tuple<string, short>("m_Item2", 2)
			});
			AddClassDefinitionWithCustomFields(typeof(PriorityQueue<, >), 103, new Tuple<string, short>[1]
			{
				new Tuple<string, short>("_baseHeap", 1)
			});
			AddClassDefinitionWithCustomFields(typeof(MBReadOnlyDictionary<, >), 105, new Tuple<string, short>[1]
			{
				new Tuple<string, short>("_dictionary", 1)
			});
			AddClassDefinition(typeof(TaleWorlds.Library.GenericComparer<>), 106);
		}

		protected internal override void DefineStructTypes()
		{
			AddStructDefinitionWithCustomFields(typeof(Nullable<>), 101, new Tuple<string, short>[1]
			{
				new Tuple<string, short>("value", 1)
			});
			AddStructDefinitionWithCustomFields(typeof(KeyValuePair<, >), 102, new Tuple<string, short>[2]
			{
				new Tuple<string, short>("key", 1),
				new Tuple<string, short>("value", 2)
			});
			AddStructDefinitionWithCustomFields(typeof(ValueTuple<, >), 107, new Tuple<string, short>[2]
			{
				new Tuple<string, short>("Item1", 1),
				new Tuple<string, short>("Item2", 2)
			});
		}

		protected internal override void DefineGenericStructDefinitions()
		{
			ConstructGenericStructDefinition(typeof(KeyValuePair<string, string>));
			ConstructGenericStructDefinition(typeof(KeyValuePair<string, int>));
			ConstructGenericStructDefinition(typeof(KeyValuePair<int, string>));
			ConstructGenericStructDefinition(typeof(KeyValuePair<int, int>));
			ConstructGenericStructDefinition(typeof((int, int)));
			ConstructGenericStructDefinition(typeof((string, int)));
		}

		protected internal override void DefineGenericClassDefinitions()
		{
			ConstructGenericClassDefinition(typeof(Tuple<string, int>));
			ConstructGenericClassDefinition(typeof(Tuple<bool, float>));
			ConstructGenericClassDefinition(typeof(TaleWorlds.Library.GenericComparer<int>));
			ConstructGenericClassDefinition(typeof(TaleWorlds.Library.GenericComparer<float>));
		}

		protected internal override void DefineContainerDefinitions()
		{
			ConstructContainerDefinition(typeof(List<int>));
			ConstructContainerDefinition(typeof(List<uint>));
			ConstructContainerDefinition(typeof(List<short>));
			ConstructContainerDefinition(typeof(List<ushort>));
			ConstructContainerDefinition(typeof(List<byte>));
			ConstructContainerDefinition(typeof(List<sbyte>));
			ConstructContainerDefinition(typeof(List<float>));
			ConstructContainerDefinition(typeof(List<double>));
			ConstructContainerDefinition(typeof(List<long>));
			ConstructContainerDefinition(typeof(List<ulong>));
			ConstructContainerDefinition(typeof(List<Vec2>));
			ConstructContainerDefinition(typeof(List<Vec2i>));
			ConstructContainerDefinition(typeof(List<Vec3>));
			ConstructContainerDefinition(typeof(List<Vec3i>));
			ConstructContainerDefinition(typeof(List<Mat2>));
			ConstructContainerDefinition(typeof(List<Mat3>));
			ConstructContainerDefinition(typeof(List<MatrixFrame>));
			ConstructContainerDefinition(typeof(List<Quaternion>));
			ConstructContainerDefinition(typeof(List<Color>));
			ConstructContainerDefinition(typeof(List<bool>));
			ConstructContainerDefinition(typeof(List<string>));
			ConstructContainerDefinition(typeof(List<KeyValuePair<string, string>>));
			ConstructContainerDefinition(typeof(List<KeyValuePair<string, int>>));
			ConstructContainerDefinition(typeof(List<KeyValuePair<int, string>>));
			ConstructContainerDefinition(typeof(List<KeyValuePair<int, int>>));
			ConstructContainerDefinition(typeof(List<Tuple<bool, float>>));
			ConstructContainerDefinition(typeof(Queue<int>));
			ConstructContainerDefinition(typeof(Queue<uint>));
			ConstructContainerDefinition(typeof(Queue<short>));
			ConstructContainerDefinition(typeof(Queue<ushort>));
			ConstructContainerDefinition(typeof(Queue<byte>));
			ConstructContainerDefinition(typeof(Queue<sbyte>));
			ConstructContainerDefinition(typeof(Queue<float>));
			ConstructContainerDefinition(typeof(Queue<double>));
			ConstructContainerDefinition(typeof(Queue<long>));
			ConstructContainerDefinition(typeof(Queue<ulong>));
			ConstructContainerDefinition(typeof(Queue<Vec2>));
			ConstructContainerDefinition(typeof(Queue<Vec2i>));
			ConstructContainerDefinition(typeof(Queue<Vec3>));
			ConstructContainerDefinition(typeof(Queue<Vec3i>));
			ConstructContainerDefinition(typeof(Queue<Mat2>));
			ConstructContainerDefinition(typeof(Queue<Mat3>));
			ConstructContainerDefinition(typeof(Queue<MatrixFrame>));
			ConstructContainerDefinition(typeof(Queue<Quaternion>));
			ConstructContainerDefinition(typeof(Queue<Color>));
			ConstructContainerDefinition(typeof(Queue<bool>));
			ConstructContainerDefinition(typeof(Queue<string>));
			ConstructContainerDefinition(typeof(int[]));
			ConstructContainerDefinition(typeof(uint[]));
			ConstructContainerDefinition(typeof(short[]));
			ConstructContainerDefinition(typeof(ushort[]));
			ConstructContainerDefinition(typeof(byte[]));
			ConstructContainerDefinition(typeof(sbyte[]));
			ConstructContainerDefinition(typeof(float[]));
			ConstructContainerDefinition(typeof(double[]));
			ConstructContainerDefinition(typeof(long[]));
			ConstructContainerDefinition(typeof(ulong[]));
			ConstructContainerDefinition(typeof(Vec2[]));
			ConstructContainerDefinition(typeof(Vec2i[]));
			ConstructContainerDefinition(typeof(Vec3[]));
			ConstructContainerDefinition(typeof(Vec3i[]));
			ConstructContainerDefinition(typeof(Mat2[]));
			ConstructContainerDefinition(typeof(Mat3[]));
			ConstructContainerDefinition(typeof(MatrixFrame[]));
			ConstructContainerDefinition(typeof(Quaternion[]));
			ConstructContainerDefinition(typeof(Color[]));
			ConstructContainerDefinition(typeof(bool[]));
			ConstructContainerDefinition(typeof(string[]));
			ConstructContainerDefinition(typeof(Dictionary<int, string>));
			ConstructContainerDefinition(typeof(Dictionary<string, int>));
			ConstructContainerDefinition(typeof(Dictionary<int, int>));
			ConstructContainerDefinition(typeof(Dictionary<string, string>));
			ConstructContainerDefinition(typeof(Dictionary<long, int>));
			ConstructContainerDefinition(typeof(Dictionary<string, object>));
			ConstructContainerDefinition(typeof(Dictionary<string, float>));
		}
	}
	public abstract class SaveableTypeDefiner
	{
		private DefinitionContext _definitionContext;

		private readonly int _saveBaseId;

		protected SaveableTypeDefiner(int saveBaseId)
		{
			_saveBaseId = saveBaseId;
		}

		internal void Initialize(DefinitionContext definitionContext)
		{
			_definitionContext = definitionContext;
		}

		protected internal virtual void DefineBasicTypes()
		{
		}

		protected internal virtual void DefineClassTypes()
		{
		}

		protected internal virtual void DefineConflictResolvers()
		{
		}

		protected internal virtual void DefineStructTypes()
		{
		}

		protected internal virtual void DefineInterfaceTypes()
		{
		}

		protected internal virtual void DefineEnumTypes()
		{
		}

		protected internal virtual void DefineRootClassTypes()
		{
		}

		protected internal virtual void DefineGenericClassDefinitions()
		{
		}

		protected internal virtual void DefineGenericStructDefinitions()
		{
		}

		protected internal virtual void DefineContainerDefinitions()
		{
		}

		protected void ConstructGenericClassDefinition(Type type)
		{
			_definitionContext.ConstructGenericClassDefinition(type);
		}

		protected void ConstructGenericStructDefinition(Type type)
		{
			_definitionContext.ConstructGenericStructDefinition(type);
		}

		protected void AddBasicTypeDefinition(Type type, int saveId, IBasicTypeSerializer serializer)
		{
			BasicTypeDefinition basicTypeDefinition = new BasicTypeDefinition(type, _saveBaseId + saveId, serializer);
			_definitionContext.AddBasicTypeDefinition(basicTypeDefinition);
		}

		protected void AddConflictResolver(int saveId, IConflictResolver conflictResolver)
		{
			_definitionContext.AddConflictResolver(new TypeSaveId(_saveBaseId + saveId), conflictResolver);
		}

		protected void AddClassDefinition(Type type, int saveId, IObjectResolver resolver = null)
		{
			TypeDefinition classDefinition = new TypeDefinition(type, _saveBaseId + saveId, resolver);
			_definitionContext.AddClassDefinition(classDefinition);
		}

		protected void AddClassDefinitionWithCustomFields(Type type, int saveId, IEnumerable<Tuple<string, short>> fields, IObjectResolver resolver = null)
		{
			TypeDefinition typeDefinition = new TypeDefinition(type, _saveBaseId + saveId, resolver);
			_definitionContext.AddClassDefinition(typeDefinition);
			foreach (Tuple<string, short> field in fields)
			{
				typeDefinition.AddCustomField(field.Item1, field.Item2);
			}
		}

		protected void AddStructDefinitionWithCustomFields(Type type, int saveId, IEnumerable<Tuple<string, short>> fields, IObjectResolver resolver = null)
		{
			StructDefinition structDefinition = new StructDefinition(type, _saveBaseId + saveId, resolver);
			_definitionContext.AddStructDefinition(structDefinition);
			foreach (Tuple<string, short> field in fields)
			{
				structDefinition.AddCustomField(field.Item1, field.Item2);
			}
		}

		protected void AddRootClassDefinition(Type type, int saveId, IObjectResolver resolver = null)
		{
			TypeDefinition rootClassDefinition = new TypeDefinition(type, _saveBaseId + saveId, resolver);
			_definitionContext.AddRootClassDefinition(rootClassDefinition);
		}

		protected void AddStructDefinition(Type type, int saveId, IObjectResolver resolver = null)
		{
			StructDefinition structDefinition = new StructDefinition(type, _saveBaseId + saveId, resolver);
			_definitionContext.AddStructDefinition(structDefinition);
		}

		protected void AddInterfaceDefinition(Type type, int saveId)
		{
			InterfaceDefinition interfaceDefinition = new InterfaceDefinition(type, _saveBaseId + saveId);
			_definitionContext.AddInterfaceDefinition(interfaceDefinition);
		}

		protected void AddEnumDefinition(Type type, int saveId, IEnumResolver enumResolver = null)
		{
			EnumDefinition enumDefinition = new EnumDefinition(type, _saveBaseId + saveId, enumResolver);
			_definitionContext.AddEnumDefinition(enumDefinition);
		}

		protected void ConstructContainerDefinition(Type type)
		{
			if (!_definitionContext.HasDefinition(type))
			{
				Assembly assembly = GetType().Assembly;
				_definitionContext.ConstructContainerDefinition(type, assembly);
			}
		}
	}
	internal class ArchiveDeserializer
	{
		public SaveEntryFolder RootFolder { get; private set; }

		public ArchiveDeserializer()
		{
			RootFolder = new SaveEntryFolder(-1, -1, new FolderId(-1, SaveFolderExtension.Root), 3);
		}

		public void LoadFrom(byte[] binaryArchive)
		{
			Dictionary<int, SaveEntryFolder> dictionary = new Dictionary<int, SaveEntryFolder>();
			List<SaveEntry> list = new List<SaveEntry>();
			TaleWorlds.Library.BinaryReader binaryReader = new TaleWorlds.Library.BinaryReader(binaryArchive);
			int num = binaryReader.ReadInt();
			for (int i = 0; i < num; i++)
			{
				int parentGlobalId = binaryReader.Read3ByteInt();
				int globalId = binaryReader.Read3ByteInt();
				int localId = binaryReader.Read3ByteInt();
				SaveFolderExtension extension = (SaveFolderExtension)binaryReader.ReadByte();
				FolderId folderId = new FolderId(localId, extension);
				SaveEntryFolder saveEntryFolder = new SaveEntryFolder(parentGlobalId, globalId, folderId, 3);
				dictionary.Add(saveEntryFolder.GlobalId, saveEntryFolder);
			}
			int num2 = binaryReader.ReadInt();
			for (int j = 0; j < num2; j++)
			{
				int entryFolderId = binaryReader.Read3ByteInt();
				int id = binaryReader.Read3ByteInt();
				SaveEntryExtension extension2 = (SaveEntryExtension)binaryReader.ReadByte();
				short length = binaryReader.ReadShort();
				byte[] data = binaryReader.ReadBytes(length);
				SaveEntry item = SaveEntry.CreateFrom(entryFolderId, new EntryId(id, extension2), data);
				list.Add(item);
			}
			foreach (SaveEntryFolder value in dictionary.Values)
			{
				if (value.ParentGlobalId != -1)
				{
					dictionary[value.ParentGlobalId].AddChildFolderEntry(value);
				}
				else
				{
					RootFolder.AddChildFolderEntry(value);
				}
			}
			foreach (SaveEntry item2 in list)
			{
				if (item2.FolderId != -1)
				{
					dictionary[item2.FolderId].AddEntry(item2);
				}
				else
				{
					RootFolder.AddEntry(item2);
				}
			}
		}
	}
	internal interface IArchiveContext
	{
		SaveEntryFolder CreateFolder(SaveEntryFolder parentFolder, FolderId folderId, int entryCount);
	}
	internal class ArchiveConcurrentSerializer : IArchiveContext
	{
		private int _entryCount;

		private int _folderCount;

		private object _locker;

		private Dictionary<int, TaleWorlds.Library.BinaryWriter> _writers;

		private ConcurrentBag<SaveEntryFolder> _folders;

		public ArchiveConcurrentSerializer()
		{
			_locker = new object();
			_writers = new Dictionary<int, TaleWorlds.Library.BinaryWriter>();
			_folders = new ConcurrentBag<SaveEntryFolder>();
		}

		public void SerializeFolderConcurrent(SaveEntryFolder folder)
		{
			int managedThreadId = Thread.CurrentThread.ManagedThreadId;
			TaleWorlds.Library.BinaryWriter value;
			lock (_locker)
			{
				if (!_writers.TryGetValue(managedThreadId, out value))
				{
					value = new TaleWorlds.Library.BinaryWriter(262144);
					_writers.Add(managedThreadId, value);
				}
			}
			foreach (SaveEntry allEntry in folder.GetAllEntries())
			{
				SerializeEntryConcurrent(allEntry, value);
			}
		}

		public SaveEntryFolder CreateFolder(SaveEntryFolder parentFolder, FolderId folderId, int entryCount)
		{
			int globalId = Interlocked.Increment(ref _folderCount) - 1;
			SaveEntryFolder saveEntryFolder = new SaveEntryFolder(parentFolder, globalId, folderId, entryCount);
			parentFolder.AddChildFolderEntry(saveEntryFolder);
			_folders.Add(saveEntryFolder);
			return saveEntryFolder;
		}

		private void SerializeEntryConcurrent(SaveEntry entry, TaleWorlds.Library.BinaryWriter writer)
		{
			writer.Write3ByteInt(entry.FolderId);
			writer.Write3ByteInt(entry.Id.Id);
			writer.WriteByte((byte)entry.Id.Extension);
			writer.WriteShort((short)entry.Data.Length);
			writer.WriteBytes(entry.Data);
			Interlocked.Increment(ref _entryCount);
		}

		public byte[] FinalizeAndGetBinaryDataConcurrent()
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter();
			binaryWriter.WriteInt(_folderCount);
			foreach (SaveEntryFolder folder in _folders)
			{
				int parentGlobalId = folder.ParentGlobalId;
				int globalId = folder.GlobalId;
				int localId = folder.FolderId.LocalId;
				SaveFolderExtension extension = folder.FolderId.Extension;
				binaryWriter.Write3ByteInt(parentGlobalId);
				binaryWriter.Write3ByteInt(globalId);
				binaryWriter.Write3ByteInt(localId);
				binaryWriter.WriteByte((byte)extension);
			}
			binaryWriter.WriteInt(_entryCount);
			foreach (TaleWorlds.Library.BinaryWriter value in _writers.Values)
			{
				binaryWriter.AppendData(value);
			}
			return binaryWriter.GetFinalData();
		}
	}
	internal class ArchiveSerializer : IArchiveContext
	{
		private TaleWorlds.Library.BinaryWriter _writer;

		private int _entryCount;

		private int _folderCount;

		private List<SaveEntryFolder> _folders;

		public ArchiveSerializer()
		{
			_writer = BinaryWriterFactory.GetBinaryWriter();
			_folders = new List<SaveEntryFolder>();
		}

		public void SerializeEntry(SaveEntry entry)
		{
			_writer.Write3ByteInt(entry.FolderId);
			_writer.Write3ByteInt(entry.Id.Id);
			_writer.WriteByte((byte)entry.Id.Extension);
			_writer.WriteShort((short)entry.Data.Length);
			_writer.WriteBytes(entry.Data);
			_entryCount++;
		}

		public void SerializeFolder(SaveEntryFolder folder)
		{
			foreach (SaveEntry allEntry in folder.GetAllEntries())
			{
				SerializeEntry(allEntry);
			}
		}

		public SaveEntryFolder CreateFolder(SaveEntryFolder parentFolder, FolderId folderId, int entryCount)
		{
			int folderCount = _folderCount;
			_folderCount++;
			SaveEntryFolder saveEntryFolder = new SaveEntryFolder(parentFolder, folderCount, folderId, entryCount);
			parentFolder.AddChildFolderEntry(saveEntryFolder);
			_folders.Add(saveEntryFolder);
			return saveEntryFolder;
		}

		public byte[] FinalizeAndGetBinaryData()
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			binaryWriter.WriteInt(_folderCount);
			for (int i = 0; i < _folderCount; i++)
			{
				SaveEntryFolder saveEntryFolder = _folders[i];
				int parentGlobalId = saveEntryFolder.ParentGlobalId;
				int globalId = saveEntryFolder.GlobalId;
				int localId = saveEntryFolder.FolderId.LocalId;
				SaveFolderExtension extension = saveEntryFolder.FolderId.Extension;
				binaryWriter.Write3ByteInt(parentGlobalId);
				binaryWriter.Write3ByteInt(globalId);
				binaryWriter.Write3ByteInt(localId);
				binaryWriter.WriteByte((byte)extension);
			}
			binaryWriter.WriteInt(_entryCount);
			binaryWriter.AppendData(_writer);
			byte[] finalData = binaryWriter.GetFinalData();
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
			BinaryWriterFactory.ReleaseBinaryWriter(_writer);
			_writer = null;
			return finalData;
		}

		public byte[] GetBinaryDataDebug()
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			binaryWriter.WriteInt(_folderCount);
			for (int i = 0; i < _folderCount; i++)
			{
				SaveEntryFolder saveEntryFolder = _folders[i];
				int parentGlobalId = saveEntryFolder.ParentGlobalId;
				int globalId = saveEntryFolder.GlobalId;
				int localId = saveEntryFolder.FolderId.LocalId;
				SaveFolderExtension extension = saveEntryFolder.FolderId.Extension;
				binaryWriter.Write3ByteInt(parentGlobalId);
				binaryWriter.Write3ByteInt(globalId);
				binaryWriter.Write3ByteInt(localId);
				binaryWriter.WriteByte((byte)extension);
			}
			binaryWriter.WriteInt(_entryCount);
			binaryWriter.AppendData(_writer);
			byte[] finalData = binaryWriter.GetFinalData();
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
			_writer = null;
			return finalData;
		}
	}
	public enum SaveFolderExtension : byte
	{
		Root,
		Object,
		Struct,
		Container,
		Strings
	}
	public enum SaveEntryExtension : byte
	{
		Class,
		Struct,
		Field,
		Property,
		Key,
		Value,
		String,
		Config,
		Basics,
		Object,
		Txt
	}
	public struct FolderId : IEquatable<FolderId>
	{
		public int LocalId { get; private set; }

		public SaveFolderExtension Extension { get; private set; }

		public FolderId(int localId, SaveFolderExtension extension)
		{
			LocalId = localId;
			Extension = extension;
		}

		public override bool Equals(object obj)
		{
			if (!(obj is FolderId folderId))
			{
				return false;
			}
			if (folderId.LocalId == LocalId)
			{
				return folderId.Extension == Extension;
			}
			return false;
		}

		public bool Equals(FolderId other)
		{
			if (other.LocalId == LocalId)
			{
				return other.Extension == Extension;
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (LocalId.GetHashCode() * 397) ^ ((int)Extension).GetHashCode();
		}

		public static bool operator ==(FolderId a, FolderId b)
		{
			if (a.LocalId == b.LocalId)
			{
				return a.Extension == b.Extension;
			}
			return false;
		}

		public static bool operator !=(FolderId a, FolderId b)
		{
			return !(a == b);
		}
	}
	public struct EntryId : IEquatable<EntryId>
	{
		public int Id { get; private set; }

		public SaveEntryExtension Extension { get; private set; }

		public EntryId(int id, SaveEntryExtension extension)
		{
			Id = id;
			Extension = extension;
		}

		public override bool Equals(object obj)
		{
			if (!(obj is EntryId entryId))
			{
				return false;
			}
			if (entryId.Id == Id)
			{
				return entryId.Extension == Extension;
			}
			return false;
		}

		public bool Equals(EntryId other)
		{
			if (other.Id == Id)
			{
				return other.Extension == Extension;
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (Id.GetHashCode() * 397) ^ ((int)Extension).GetHashCode();
		}

		public static bool operator ==(EntryId a, EntryId b)
		{
			if (a.Id == b.Id)
			{
				return a.Extension == b.Extension;
			}
			return false;
		}

		public static bool operator !=(EntryId a, EntryId b)
		{
			return !(a == b);
		}
	}
	internal enum SavedMemberType
	{
		Object,
		Container,
		String,
		Tuple,
		CustomStruct,
		Enum,
		BasicType
	}
	public class SaveEntry
	{
		private byte[] _data;

		public byte[] Data => _data;

		public EntryId Id { get; private set; }

		public int FolderId { get; private set; }

		public static SaveEntry CreateFrom(int entryFolderId, EntryId entryId, byte[] data)
		{
			return new SaveEntry
			{
				FolderId = entryFolderId,
				Id = entryId,
				_data = data
			};
		}

		public static SaveEntry CreateNew(SaveEntryFolder parentFolder, EntryId entryId)
		{
			return new SaveEntry
			{
				Id = entryId,
				FolderId = parentFolder.GlobalId
			};
		}

		public TaleWorlds.Library.BinaryReader GetBinaryReader()
		{
			return new TaleWorlds.Library.BinaryReader(_data);
		}

		public void FillFrom(TaleWorlds.Library.BinaryWriter writer)
		{
			_data = writer.GetFinalData();
		}
	}
	public class SaveEntryFolder
	{
		private Dictionary<FolderId, SaveEntryFolder> _saveEntryFolders;

		private Dictionary<EntryId, SaveEntry> _entries;

		public int GlobalId { get; private set; }

		public int ParentGlobalId { get; private set; }

		public FolderId FolderId { get; private set; }

		public Dictionary<EntryId, SaveEntry>.ValueCollection ChildEntries => _entries.Values;

		public Dictionary<FolderId, SaveEntryFolder>.ValueCollection ChildFolders => _saveEntryFolders.Values;

		public List<SaveEntry> GetAllEntries()
		{
			List<SaveEntry> list = new List<SaveEntry>(_entries.Values);
			foreach (SaveEntryFolder value in _saveEntryFolders.Values)
			{
				list.AddRange(value.GetAllEntries());
			}
			return list;
		}

		public static SaveEntryFolder CreateRootFolder()
		{
			return new SaveEntryFolder(-1, -1, new FolderId(-1, SaveFolderExtension.Root), 3);
		}

		public SaveEntryFolder(SaveEntryFolder parent, int globalId, FolderId folderId, int entryCount)
			: this(parent.GlobalId, globalId, folderId, entryCount)
		{
		}

		public SaveEntryFolder(int parentGlobalId, int globalId, FolderId folderId, int entryCount)
		{
			ParentGlobalId = parentGlobalId;
			GlobalId = globalId;
			FolderId = folderId;
			_entries = new Dictionary<EntryId, SaveEntry>(entryCount);
			_saveEntryFolders = new Dictionary<FolderId, SaveEntryFolder>();
		}

		public void AddEntry(SaveEntry saveEntry)
		{
			_entries.Add(saveEntry.Id, saveEntry);
		}

		public SaveEntry GetEntry(EntryId entryId)
		{
			return _entries[entryId];
		}

		public void AddChildFolderEntry(SaveEntryFolder saveEntryFolder)
		{
			_saveEntryFolders.Add(saveEntryFolder.FolderId, saveEntryFolder);
		}

		internal SaveEntryFolder GetChildFolder(FolderId folderId)
		{
			return _saveEntryFolders[folderId];
		}

		public SaveEntry CreateEntry(EntryId entryId)
		{
			SaveEntry saveEntry = SaveEntry.CreateNew(this, entryId);
			AddEntry(saveEntry);
			return saveEntry;
		}
	}
	public class SaveGameFileInfo
	{
		public string Name;

		public MetaData MetaData;

		public bool IsCorrupted;
	}
	public static class SaveManager
	{
		public const string SaveFileExtension = "sav";

		private const int CurrentVersion = 1;

		private static DefinitionContext _definitionContext;

		internal static ApplicationVersion OperatingVersion = ApplicationVersion.Empty;

		private static bool _isLoading = false;

		public static void InitializeGlobalDefinitionContext()
		{
			_definitionContext = new DefinitionContext();
			_definitionContext.FillWithCurrentTypes();
			foreach (string error in _definitionContext.Errors)
			{
				TaleWorlds.Library.Debug.Print(error);
			}
		}

		public static List<Type> CheckSaveableTypes()
		{
			List<Type> list = new List<Type>();
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			for (int i = 0; i < assemblies.Length; i++)
			{
				foreach (Type item in assemblies[i].GetTypesSafe())
				{
					PropertyInfo[] properties = item.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					FieldInfo[] fields = item.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					foreach (FieldInfo fieldInfo in fields)
					{
						Attribute[] array = fieldInfo.GetCustomAttributesSafe(typeof(SaveableFieldAttribute)).ToArray();
						if (array.Length != 0)
						{
							_ = (SaveableFieldAttribute)array[0];
							Type fieldType = fieldInfo.FieldType;
							if (!_definitionContext.HasDefinition(fieldType) && !list.Contains(fieldType) && !fieldType.IsInterface && fieldType.FullName != null)
							{
								list.Add(fieldType);
							}
						}
					}
					PropertyInfo[] array2 = properties;
					foreach (PropertyInfo propertyInfo in array2)
					{
						Attribute[] array3 = propertyInfo.GetCustomAttributesSafe(typeof(SaveablePropertyAttribute)).ToArray();
						if (array3.Length != 0)
						{
							_ = (SaveablePropertyAttribute)array3[0];
							Type propertyType = propertyInfo.PropertyType;
							if (!_definitionContext.HasDefinition(propertyType) && !list.Contains(propertyType) && !propertyType.IsInterface && propertyType.FullName != null)
							{
								list.Add(propertyType);
							}
						}
					}
				}
			}
			return list;
		}

		public static SaveOutput Save(object target, MetaData metaData, string saveName, ISaveDriver driver)
		{
			_isLoading = false;
			OperatingVersion = metaData.GetApplicationVersion();
			if (_definitionContext == null)
			{
				InitializeGlobalDefinitionContext();
			}
			SaveOutput saveOutput = null;
			if (_definitionContext.GotError)
			{
				List<SaveError> list = new List<SaveError>();
				foreach (string error in _definitionContext.Errors)
				{
					list.Add(new SaveError(error));
				}
				saveOutput = SaveOutput.CreateFailed(list, SaveResult.GeneralFailure);
			}
			else
			{
				TaleWorlds.Library.Debug.Print("------Saving with new context. Save name: " + saveName + "------");
				ISaveContext saveContext = new SaveContext(_definitionContext);
				if (saveContext.Save(target, metaData, out var errorMessage))
				{
					try
					{
						Task<SaveResultWithMessage> task = driver.Save(saveName, 1, metaData, saveContext.SaveData);
						saveOutput = ((!task.IsCompleted) ? SaveOutput.CreateContinuing(task) : ((task.Result.SaveResult != SaveResult.Success) ? SaveOutput.CreateFailed(new SaveError[1]
						{
							new SaveError(task.Result.Message)
						}, task.Result.SaveResult) : SaveOutput.CreateSuccessful(saveContext.SaveData)));
					}
					catch (Exception ex)
					{
						saveOutput = SaveOutput.CreateFailed(new SaveError[1]
						{
							new SaveError(ex.Message)
						}, SaveResult.GeneralFailure);
					}
				}
				else
				{
					saveOutput = SaveOutput.CreateFailed(new SaveError[1]
					{
						new SaveError(errorMessage)
					}, SaveResult.GeneralFailure);
				}
			}
			OperatingVersion = ApplicationVersion.Empty;
			return saveOutput;
		}

		public static bool ShouldResolveConflicts()
		{
			return _isLoading;
		}

		public static MetaData LoadMetaData(string saveName, ISaveDriver driver)
		{
			return driver.LoadMetaData(saveName);
		}

		public static LoadResult Load(string saveName, ISaveDriver driver)
		{
			return Load(saveName, driver, loadAsLateInitialize: false);
		}

		public static LoadResult Load(string saveName, ISaveDriver driver, bool loadAsLateInitialize)
		{
			_isLoading = true;
			DefinitionContext definitionContext = new DefinitionContext();
			definitionContext.FillWithCurrentTypes();
			LoadResult loadResult = null;
			LoadData loadData = driver.Load(saveName);
			OperatingVersion = loadData.MetaData.GetApplicationVersion();
			LoadContext loadContext = new LoadContext(definitionContext, driver);
			if (loadContext.Load(loadData, loadAsLateInitialize))
			{
				LoadCallbackInitializator loadCallbackInitializator = null;
				if (loadAsLateInitialize)
				{
					loadCallbackInitializator = loadContext.CreateLoadCallbackInitializator(loadData);
				}
				loadResult = LoadResult.CreateSuccessful(loadContext.RootObject, loadData.MetaData, loadCallbackInitializator);
			}
			else
			{
				loadResult = LoadResult.CreateFailed(new LoadError[1]
				{
					new LoadError("Not implemented")
				});
			}
			_isLoading = false;
			OperatingVersion = ApplicationVersion.Empty;
			return loadResult;
		}
	}
	internal class AutoGeneratedSaveManager : IAutoGeneratedSaveManager
	{
		public void Initialize(DefinitionContext definitionContext)
		{
			SaveId saveId = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30001 "));
			ContainerDefinition obj = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId);
			CollectObjectsDelegate collectObjectsDelegate = AutoGeneratedStaticCollectObjectsForList0;
			obj.InitializeForAutoGeneration(collectObjectsDelegate, hasNoChildObject: true);
			SaveId saveId2 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30001 "));
			ContainerDefinition obj2 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId2);
			CollectObjectsDelegate collectObjectsDelegate2 = AutoGeneratedStaticCollectObjectsForList1;
			obj2.InitializeForAutoGeneration(collectObjectsDelegate2, hasNoChildObject: true);
			SaveId saveId3 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30001 "));
			ContainerDefinition obj3 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId3);
			CollectObjectsDelegate collectObjectsDelegate3 = AutoGeneratedStaticCollectObjectsForList2;
			obj3.InitializeForAutoGeneration(collectObjectsDelegate3, hasNoChildObject: true);
			SaveId saveId4 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30002 "));
			ContainerDefinition obj4 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId4);
			CollectObjectsDelegate collectObjectsDelegate4 = AutoGeneratedStaticCollectObjectsForList3;
			obj4.InitializeForAutoGeneration(collectObjectsDelegate4, hasNoChildObject: true);
			SaveId saveId5 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30002 "));
			ContainerDefinition obj5 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId5);
			CollectObjectsDelegate collectObjectsDelegate5 = AutoGeneratedStaticCollectObjectsForList4;
			obj5.InitializeForAutoGeneration(collectObjectsDelegate5, hasNoChildObject: true);
			SaveId saveId6 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30002 "));
			ContainerDefinition obj6 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId6);
			CollectObjectsDelegate collectObjectsDelegate6 = AutoGeneratedStaticCollectObjectsForList5;
			obj6.InitializeForAutoGeneration(collectObjectsDelegate6, hasNoChildObject: true);
			SaveId saveId7 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30003 "));
			ContainerDefinition obj7 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId7);
			CollectObjectsDelegate collectObjectsDelegate7 = AutoGeneratedStaticCollectObjectsForList6;
			obj7.InitializeForAutoGeneration(collectObjectsDelegate7, hasNoChildObject: true);
			SaveId saveId8 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30003 "));
			ContainerDefinition obj8 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId8);
			CollectObjectsDelegate collectObjectsDelegate8 = AutoGeneratedStaticCollectObjectsForList7;
			obj8.InitializeForAutoGeneration(collectObjectsDelegate8, hasNoChildObject: true);
			SaveId saveId9 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30003 "));
			ContainerDefinition obj9 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId9);
			CollectObjectsDelegate collectObjectsDelegate9 = AutoGeneratedStaticCollectObjectsForList8;
			obj9.InitializeForAutoGeneration(collectObjectsDelegate9, hasNoChildObject: true);
			SaveId saveId10 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30004 "));
			ContainerDefinition obj10 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId10);
			CollectObjectsDelegate collectObjectsDelegate10 = AutoGeneratedStaticCollectObjectsForList9;
			obj10.InitializeForAutoGeneration(collectObjectsDelegate10, hasNoChildObject: true);
			SaveId saveId11 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30004 "));
			ContainerDefinition obj11 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId11);
			CollectObjectsDelegate collectObjectsDelegate11 = AutoGeneratedStaticCollectObjectsForList10;
			obj11.InitializeForAutoGeneration(collectObjectsDelegate11, hasNoChildObject: true);
			SaveId saveId12 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30004 "));
			ContainerDefinition obj12 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId12);
			CollectObjectsDelegate collectObjectsDelegate12 = AutoGeneratedStaticCollectObjectsForList11;
			obj12.InitializeForAutoGeneration(collectObjectsDelegate12, hasNoChildObject: true);
			SaveId saveId13 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30005 "));
			ContainerDefinition obj13 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId13);
			CollectObjectsDelegate collectObjectsDelegate13 = AutoGeneratedStaticCollectObjectsForList12;
			obj13.InitializeForAutoGeneration(collectObjectsDelegate13, hasNoChildObject: true);
			SaveId saveId14 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30005 "));
			ContainerDefinition obj14 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId14);
			CollectObjectsDelegate collectObjectsDelegate14 = AutoGeneratedStaticCollectObjectsForList13;
			obj14.InitializeForAutoGeneration(collectObjectsDelegate14, hasNoChildObject: true);
			SaveId saveId15 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30005 "));
			ContainerDefinition obj15 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId15);
			CollectObjectsDelegate collectObjectsDelegate15 = AutoGeneratedStaticCollectObjectsForList14;
			obj15.InitializeForAutoGeneration(collectObjectsDelegate15, hasNoChildObject: true);
			SaveId saveId16 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30006 "));
			ContainerDefinition obj16 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId16);
			CollectObjectsDelegate collectObjectsDelegate16 = AutoGeneratedStaticCollectObjectsForList15;
			obj16.InitializeForAutoGeneration(collectObjectsDelegate16, hasNoChildObject: true);
			SaveId saveId17 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30006 "));
			ContainerDefinition obj17 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId17);
			CollectObjectsDelegate collectObjectsDelegate17 = AutoGeneratedStaticCollectObjectsForList16;
			obj17.InitializeForAutoGeneration(collectObjectsDelegate17, hasNoChildObject: true);
			SaveId saveId18 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30006 "));
			ContainerDefinition obj18 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId18);
			CollectObjectsDelegate collectObjectsDelegate18 = AutoGeneratedStaticCollectObjectsForList17;
			obj18.InitializeForAutoGeneration(collectObjectsDelegate18, hasNoChildObject: true);
			SaveId saveId19 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30007 "));
			ContainerDefinition obj19 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId19);
			CollectObjectsDelegate collectObjectsDelegate19 = AutoGeneratedStaticCollectObjectsForList18;
			obj19.InitializeForAutoGeneration(collectObjectsDelegate19, hasNoChildObject: true);
			SaveId saveId20 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30007 "));
			ContainerDefinition obj20 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId20);
			CollectObjectsDelegate collectObjectsDelegate20 = AutoGeneratedStaticCollectObjectsForList19;
			obj20.InitializeForAutoGeneration(collectObjectsDelegate20, hasNoChildObject: true);
			SaveId saveId21 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30007 "));
			ContainerDefinition obj21 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId21);
			CollectObjectsDelegate collectObjectsDelegate21 = AutoGeneratedStaticCollectObjectsForList20;
			obj21.InitializeForAutoGeneration(collectObjectsDelegate21, hasNoChildObject: true);
			SaveId saveId22 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30008 "));
			ContainerDefinition obj22 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId22);
			CollectObjectsDelegate collectObjectsDelegate22 = AutoGeneratedStaticCollectObjectsForList21;
			obj22.InitializeForAutoGeneration(collectObjectsDelegate22, hasNoChildObject: true);
			SaveId saveId23 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30008 "));
			ContainerDefinition obj23 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId23);
			CollectObjectsDelegate collectObjectsDelegate23 = AutoGeneratedStaticCollectObjectsForList22;
			obj23.InitializeForAutoGeneration(collectObjectsDelegate23, hasNoChildObject: true);
			SaveId saveId24 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30008 "));
			ContainerDefinition obj24 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId24);
			CollectObjectsDelegate collectObjectsDelegate24 = AutoGeneratedStaticCollectObjectsForList23;
			obj24.InitializeForAutoGeneration(collectObjectsDelegate24, hasNoChildObject: true);
			SaveId saveId25 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30009 "));
			ContainerDefinition obj25 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId25);
			CollectObjectsDelegate collectObjectsDelegate25 = AutoGeneratedStaticCollectObjectsForList24;
			obj25.InitializeForAutoGeneration(collectObjectsDelegate25, hasNoChildObject: true);
			SaveId saveId26 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30009 "));
			ContainerDefinition obj26 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId26);
			CollectObjectsDelegate collectObjectsDelegate26 = AutoGeneratedStaticCollectObjectsForList25;
			obj26.InitializeForAutoGeneration(collectObjectsDelegate26, hasNoChildObject: true);
			SaveId saveId27 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30009 "));
			ContainerDefinition obj27 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId27);
			CollectObjectsDelegate collectObjectsDelegate27 = AutoGeneratedStaticCollectObjectsForList26;
			obj27.InitializeForAutoGeneration(collectObjectsDelegate27, hasNoChildObject: true);
			SaveId saveId28 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30010 "));
			ContainerDefinition obj28 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId28);
			CollectObjectsDelegate collectObjectsDelegate28 = AutoGeneratedStaticCollectObjectsForList27;
			obj28.InitializeForAutoGeneration(collectObjectsDelegate28, hasNoChildObject: true);
			SaveId saveId29 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30010 "));
			ContainerDefinition obj29 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId29);
			CollectObjectsDelegate collectObjectsDelegate29 = AutoGeneratedStaticCollectObjectsForList28;
			obj29.InitializeForAutoGeneration(collectObjectsDelegate29, hasNoChildObject: true);
			SaveId saveId30 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30010 "));
			ContainerDefinition obj30 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId30);
			CollectObjectsDelegate collectObjectsDelegate30 = AutoGeneratedStaticCollectObjectsForList29;
			obj30.InitializeForAutoGeneration(collectObjectsDelegate30, hasNoChildObject: true);
			SaveId saveId31 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30011 "));
			ContainerDefinition obj31 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId31);
			CollectObjectsDelegate collectObjectsDelegate31 = AutoGeneratedStaticCollectObjectsForList30;
			obj31.InitializeForAutoGeneration(collectObjectsDelegate31, hasNoChildObject: true);
			SaveId saveId32 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30011 "));
			ContainerDefinition obj32 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId32);
			CollectObjectsDelegate collectObjectsDelegate32 = AutoGeneratedStaticCollectObjectsForList31;
			obj32.InitializeForAutoGeneration(collectObjectsDelegate32, hasNoChildObject: true);
			SaveId saveId33 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30011 "));
			ContainerDefinition obj33 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId33);
			CollectObjectsDelegate collectObjectsDelegate33 = AutoGeneratedStaticCollectObjectsForList32;
			obj33.InitializeForAutoGeneration(collectObjectsDelegate33, hasNoChildObject: true);
			SaveId saveId34 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30012 "));
			ContainerDefinition obj34 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId34);
			CollectObjectsDelegate collectObjectsDelegate34 = AutoGeneratedStaticCollectObjectsForList33;
			obj34.InitializeForAutoGeneration(collectObjectsDelegate34, hasNoChildObject: true);
			SaveId saveId35 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30012 "));
			ContainerDefinition obj35 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId35);
			CollectObjectsDelegate collectObjectsDelegate35 = AutoGeneratedStaticCollectObjectsForList34;
			obj35.InitializeForAutoGeneration(collectObjectsDelegate35, hasNoChildObject: true);
			SaveId saveId36 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30012 "));
			ContainerDefinition obj36 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId36);
			CollectObjectsDelegate collectObjectsDelegate36 = AutoGeneratedStaticCollectObjectsForList35;
			obj36.InitializeForAutoGeneration(collectObjectsDelegate36, hasNoChildObject: true);
			SaveId saveId37 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30013 "));
			ContainerDefinition obj37 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId37);
			CollectObjectsDelegate collectObjectsDelegate37 = AutoGeneratedStaticCollectObjectsForList36;
			obj37.InitializeForAutoGeneration(collectObjectsDelegate37, hasNoChildObject: true);
			SaveId saveId38 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30013 "));
			ContainerDefinition obj38 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId38);
			CollectObjectsDelegate collectObjectsDelegate38 = AutoGeneratedStaticCollectObjectsForList37;
			obj38.InitializeForAutoGeneration(collectObjectsDelegate38, hasNoChildObject: true);
			SaveId saveId39 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30013 "));
			ContainerDefinition obj39 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId39);
			CollectObjectsDelegate collectObjectsDelegate39 = AutoGeneratedStaticCollectObjectsForList38;
			obj39.InitializeForAutoGeneration(collectObjectsDelegate39, hasNoChildObject: true);
			SaveId saveId40 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30014 "));
			ContainerDefinition obj40 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId40);
			CollectObjectsDelegate collectObjectsDelegate40 = AutoGeneratedStaticCollectObjectsForList39;
			obj40.InitializeForAutoGeneration(collectObjectsDelegate40, hasNoChildObject: true);
			SaveId saveId41 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30014 "));
			ContainerDefinition obj41 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId41);
			CollectObjectsDelegate collectObjectsDelegate41 = AutoGeneratedStaticCollectObjectsForList40;
			obj41.InitializeForAutoGeneration(collectObjectsDelegate41, hasNoChildObject: true);
			SaveId saveId42 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30014 "));
			ContainerDefinition obj42 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId42);
			CollectObjectsDelegate collectObjectsDelegate42 = AutoGeneratedStaticCollectObjectsForList41;
			obj42.InitializeForAutoGeneration(collectObjectsDelegate42, hasNoChildObject: true);
			SaveId saveId43 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30015 "));
			ContainerDefinition obj43 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId43);
			CollectObjectsDelegate collectObjectsDelegate43 = AutoGeneratedStaticCollectObjectsForList42;
			obj43.InitializeForAutoGeneration(collectObjectsDelegate43, hasNoChildObject: true);
			SaveId saveId44 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30015 "));
			ContainerDefinition obj44 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId44);
			CollectObjectsDelegate collectObjectsDelegate44 = AutoGeneratedStaticCollectObjectsForList43;
			obj44.InitializeForAutoGeneration(collectObjectsDelegate44, hasNoChildObject: true);
			SaveId saveId45 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30015 "));
			ContainerDefinition obj45 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId45);
			CollectObjectsDelegate collectObjectsDelegate45 = AutoGeneratedStaticCollectObjectsForList44;
			obj45.InitializeForAutoGeneration(collectObjectsDelegate45, hasNoChildObject: true);
			SaveId saveId46 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30016 "));
			ContainerDefinition obj46 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId46);
			CollectObjectsDelegate collectObjectsDelegate46 = AutoGeneratedStaticCollectObjectsForList45;
			obj46.InitializeForAutoGeneration(collectObjectsDelegate46, hasNoChildObject: true);
			SaveId saveId47 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30016 "));
			ContainerDefinition obj47 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId47);
			CollectObjectsDelegate collectObjectsDelegate47 = AutoGeneratedStaticCollectObjectsForList46;
			obj47.InitializeForAutoGeneration(collectObjectsDelegate47, hasNoChildObject: true);
			SaveId saveId48 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30016 "));
			ContainerDefinition obj48 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId48);
			CollectObjectsDelegate collectObjectsDelegate48 = AutoGeneratedStaticCollectObjectsForList47;
			obj48.InitializeForAutoGeneration(collectObjectsDelegate48, hasNoChildObject: true);
			SaveId saveId49 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30017 "));
			ContainerDefinition obj49 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId49);
			CollectObjectsDelegate collectObjectsDelegate49 = AutoGeneratedStaticCollectObjectsForList48;
			obj49.InitializeForAutoGeneration(collectObjectsDelegate49, hasNoChildObject: true);
			SaveId saveId50 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30017 "));
			ContainerDefinition obj50 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId50);
			CollectObjectsDelegate collectObjectsDelegate50 = AutoGeneratedStaticCollectObjectsForList49;
			obj50.InitializeForAutoGeneration(collectObjectsDelegate50, hasNoChildObject: true);
			SaveId saveId51 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30017 "));
			ContainerDefinition obj51 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId51);
			CollectObjectsDelegate collectObjectsDelegate51 = AutoGeneratedStaticCollectObjectsForList50;
			obj51.InitializeForAutoGeneration(collectObjectsDelegate51, hasNoChildObject: true);
			SaveId saveId52 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30018 "));
			ContainerDefinition obj52 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId52);
			CollectObjectsDelegate collectObjectsDelegate52 = AutoGeneratedStaticCollectObjectsForList51;
			obj52.InitializeForAutoGeneration(collectObjectsDelegate52, hasNoChildObject: true);
			SaveId saveId53 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30018 "));
			ContainerDefinition obj53 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId53);
			CollectObjectsDelegate collectObjectsDelegate53 = AutoGeneratedStaticCollectObjectsForList52;
			obj53.InitializeForAutoGeneration(collectObjectsDelegate53, hasNoChildObject: true);
			SaveId saveId54 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30018 "));
			ContainerDefinition obj54 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId54);
			CollectObjectsDelegate collectObjectsDelegate54 = AutoGeneratedStaticCollectObjectsForList53;
			obj54.InitializeForAutoGeneration(collectObjectsDelegate54, hasNoChildObject: true);
			SaveId saveId55 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30019 "));
			ContainerDefinition obj55 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId55);
			CollectObjectsDelegate collectObjectsDelegate55 = AutoGeneratedStaticCollectObjectsForList54;
			obj55.InitializeForAutoGeneration(collectObjectsDelegate55, hasNoChildObject: true);
			SaveId saveId56 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30019 "));
			ContainerDefinition obj56 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId56);
			CollectObjectsDelegate collectObjectsDelegate56 = AutoGeneratedStaticCollectObjectsForList55;
			obj56.InitializeForAutoGeneration(collectObjectsDelegate56, hasNoChildObject: true);
			SaveId saveId57 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30019 "));
			ContainerDefinition obj57 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId57);
			CollectObjectsDelegate collectObjectsDelegate57 = AutoGeneratedStaticCollectObjectsForList56;
			obj57.InitializeForAutoGeneration(collectObjectsDelegate57, hasNoChildObject: true);
			SaveId saveId58 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30020 "));
			ContainerDefinition obj58 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId58);
			CollectObjectsDelegate collectObjectsDelegate58 = AutoGeneratedStaticCollectObjectsForList57;
			obj58.InitializeForAutoGeneration(collectObjectsDelegate58, hasNoChildObject: true);
			SaveId saveId59 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30020 "));
			ContainerDefinition obj59 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId59);
			CollectObjectsDelegate collectObjectsDelegate59 = AutoGeneratedStaticCollectObjectsForList58;
			obj59.InitializeForAutoGeneration(collectObjectsDelegate59, hasNoChildObject: true);
			SaveId saveId60 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30020 "));
			ContainerDefinition obj60 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId60);
			CollectObjectsDelegate collectObjectsDelegate60 = AutoGeneratedStaticCollectObjectsForList59;
			obj60.InitializeForAutoGeneration(collectObjectsDelegate60, hasNoChildObject: true);
			SaveId saveId61 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 0 30021 "));
			ContainerDefinition obj61 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId61);
			CollectObjectsDelegate collectObjectsDelegate61 = AutoGeneratedStaticCollectObjectsForList60;
			obj61.InitializeForAutoGeneration(collectObjectsDelegate61, hasNoChildObject: true);
			SaveId saveId62 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 0 30021 "));
			ContainerDefinition obj62 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId62);
			CollectObjectsDelegate collectObjectsDelegate62 = AutoGeneratedStaticCollectObjectsForList61;
			obj62.InitializeForAutoGeneration(collectObjectsDelegate62, hasNoChildObject: true);
			SaveId saveId63 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 0 30021 "));
			ContainerDefinition obj63 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId63);
			CollectObjectsDelegate collectObjectsDelegate63 = AutoGeneratedStaticCollectObjectsForList62;
			obj63.InitializeForAutoGeneration(collectObjectsDelegate63, hasNoChildObject: true);
			SaveId saveId64 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 1 0 30102 2 0 30021 0 30021 "));
			ContainerDefinition obj64 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId64);
			CollectObjectsDelegate collectObjectsDelegate64 = AutoGeneratedStaticCollectObjectsForList63;
			obj64.InitializeForAutoGeneration(collectObjectsDelegate64, hasNoChildObject: true);
			SaveId saveId65 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 1 0 30102 2 0 30021 0 30021 "));
			ContainerDefinition obj65 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId65);
			CollectObjectsDelegate collectObjectsDelegate65 = AutoGeneratedStaticCollectObjectsForList64;
			obj65.InitializeForAutoGeneration(collectObjectsDelegate65, hasNoChildObject: true);
			SaveId saveId66 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 1 0 30102 2 0 30021 0 30021 "));
			ContainerDefinition obj66 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId66);
			CollectObjectsDelegate collectObjectsDelegate66 = AutoGeneratedStaticCollectObjectsForList65;
			obj66.InitializeForAutoGeneration(collectObjectsDelegate66, hasNoChildObject: true);
			SaveId saveId67 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 1 0 30102 2 0 30021 0 30001 "));
			ContainerDefinition obj67 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId67);
			CollectObjectsDelegate collectObjectsDelegate67 = AutoGeneratedStaticCollectObjectsForList66;
			obj67.InitializeForAutoGeneration(collectObjectsDelegate67, hasNoChildObject: true);
			SaveId saveId68 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 1 0 30102 2 0 30021 0 30001 "));
			ContainerDefinition obj68 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId68);
			CollectObjectsDelegate collectObjectsDelegate68 = AutoGeneratedStaticCollectObjectsForList67;
			obj68.InitializeForAutoGeneration(collectObjectsDelegate68, hasNoChildObject: true);
			SaveId saveId69 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 1 0 30102 2 0 30021 0 30001 "));
			ContainerDefinition obj69 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId69);
			CollectObjectsDelegate collectObjectsDelegate69 = AutoGeneratedStaticCollectObjectsForList68;
			obj69.InitializeForAutoGeneration(collectObjectsDelegate69, hasNoChildObject: true);
			SaveId saveId70 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 1 0 30102 2 0 30001 0 30021 "));
			ContainerDefinition obj70 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId70);
			CollectObjectsDelegate collectObjectsDelegate70 = AutoGeneratedStaticCollectObjectsForList69;
			obj70.InitializeForAutoGeneration(collectObjectsDelegate70, hasNoChildObject: true);
			SaveId saveId71 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 1 0 30102 2 0 30001 0 30021 "));
			ContainerDefinition obj71 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId71);
			CollectObjectsDelegate collectObjectsDelegate71 = AutoGeneratedStaticCollectObjectsForList70;
			obj71.InitializeForAutoGeneration(collectObjectsDelegate71, hasNoChildObject: true);
			SaveId saveId72 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 1 0 30102 2 0 30001 0 30021 "));
			ContainerDefinition obj72 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId72);
			CollectObjectsDelegate collectObjectsDelegate72 = AutoGeneratedStaticCollectObjectsForList71;
			obj72.InitializeForAutoGeneration(collectObjectsDelegate72, hasNoChildObject: true);
			SaveId saveId73 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 1 0 30102 2 0 30001 0 30001 "));
			ContainerDefinition obj73 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId73);
			CollectObjectsDelegate collectObjectsDelegate73 = AutoGeneratedStaticCollectObjectsForList72;
			obj73.InitializeForAutoGeneration(collectObjectsDelegate73, hasNoChildObject: true);
			SaveId saveId74 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 1 0 30102 2 0 30001 0 30001 "));
			ContainerDefinition obj74 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId74);
			CollectObjectsDelegate collectObjectsDelegate74 = AutoGeneratedStaticCollectObjectsForList73;
			obj74.InitializeForAutoGeneration(collectObjectsDelegate74, hasNoChildObject: true);
			SaveId saveId75 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 1 0 30102 2 0 30001 0 30001 "));
			ContainerDefinition obj75 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId75);
			CollectObjectsDelegate collectObjectsDelegate75 = AutoGeneratedStaticCollectObjectsForList74;
			obj75.InitializeForAutoGeneration(collectObjectsDelegate75, hasNoChildObject: true);
			SaveId saveId76 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 1 1 0 30100 2 0 30020 0 30007 "));
			ContainerDefinition obj76 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId76);
			CollectObjectsDelegate collectObjectsDelegate76 = AutoGeneratedStaticCollectObjectsForList75;
			obj76.InitializeForAutoGeneration(collectObjectsDelegate76, hasNoChildObject: false);
			SaveId saveId77 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 5 1 0 30100 2 0 30020 0 30007 "));
			ContainerDefinition obj77 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId77);
			CollectObjectsDelegate collectObjectsDelegate77 = AutoGeneratedStaticCollectObjectsForList76;
			obj77.InitializeForAutoGeneration(collectObjectsDelegate77, hasNoChildObject: false);
			SaveId saveId78 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 6 1 0 30100 2 0 30020 0 30007 "));
			ContainerDefinition obj78 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId78);
			CollectObjectsDelegate collectObjectsDelegate78 = AutoGeneratedStaticCollectObjectsForList77;
			obj78.InitializeForAutoGeneration(collectObjectsDelegate78, hasNoChildObject: false);
			SaveId saveId79 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30001 "));
			ContainerDefinition obj79 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId79);
			CollectObjectsDelegate collectObjectsDelegate79 = AutoGeneratedStaticCollectObjectsForQueue78;
			obj79.InitializeForAutoGeneration(collectObjectsDelegate79, hasNoChildObject: true);
			SaveId saveId80 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30002 "));
			ContainerDefinition obj80 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId80);
			CollectObjectsDelegate collectObjectsDelegate80 = AutoGeneratedStaticCollectObjectsForQueue79;
			obj80.InitializeForAutoGeneration(collectObjectsDelegate80, hasNoChildObject: true);
			SaveId saveId81 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30003 "));
			ContainerDefinition obj81 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId81);
			CollectObjectsDelegate collectObjectsDelegate81 = AutoGeneratedStaticCollectObjectsForQueue80;
			obj81.InitializeForAutoGeneration(collectObjectsDelegate81, hasNoChildObject: true);
			SaveId saveId82 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30004 "));
			ContainerDefinition obj82 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId82);
			CollectObjectsDelegate collectObjectsDelegate82 = AutoGeneratedStaticCollectObjectsForQueue81;
			obj82.InitializeForAutoGeneration(collectObjectsDelegate82, hasNoChildObject: true);
			SaveId saveId83 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30005 "));
			ContainerDefinition obj83 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId83);
			CollectObjectsDelegate collectObjectsDelegate83 = AutoGeneratedStaticCollectObjectsForQueue82;
			obj83.InitializeForAutoGeneration(collectObjectsDelegate83, hasNoChildObject: true);
			SaveId saveId84 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30006 "));
			ContainerDefinition obj84 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId84);
			CollectObjectsDelegate collectObjectsDelegate84 = AutoGeneratedStaticCollectObjectsForQueue83;
			obj84.InitializeForAutoGeneration(collectObjectsDelegate84, hasNoChildObject: true);
			SaveId saveId85 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30007 "));
			ContainerDefinition obj85 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId85);
			CollectObjectsDelegate collectObjectsDelegate85 = AutoGeneratedStaticCollectObjectsForQueue84;
			obj85.InitializeForAutoGeneration(collectObjectsDelegate85, hasNoChildObject: true);
			SaveId saveId86 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30008 "));
			ContainerDefinition obj86 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId86);
			CollectObjectsDelegate collectObjectsDelegate86 = AutoGeneratedStaticCollectObjectsForQueue85;
			obj86.InitializeForAutoGeneration(collectObjectsDelegate86, hasNoChildObject: true);
			SaveId saveId87 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30009 "));
			ContainerDefinition obj87 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId87);
			CollectObjectsDelegate collectObjectsDelegate87 = AutoGeneratedStaticCollectObjectsForQueue86;
			obj87.InitializeForAutoGeneration(collectObjectsDelegate87, hasNoChildObject: true);
			SaveId saveId88 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30010 "));
			ContainerDefinition obj88 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId88);
			CollectObjectsDelegate collectObjectsDelegate88 = AutoGeneratedStaticCollectObjectsForQueue87;
			obj88.InitializeForAutoGeneration(collectObjectsDelegate88, hasNoChildObject: true);
			SaveId saveId89 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30011 "));
			ContainerDefinition obj89 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId89);
			CollectObjectsDelegate collectObjectsDelegate89 = AutoGeneratedStaticCollectObjectsForQueue88;
			obj89.InitializeForAutoGeneration(collectObjectsDelegate89, hasNoChildObject: true);
			SaveId saveId90 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30012 "));
			ContainerDefinition obj90 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId90);
			CollectObjectsDelegate collectObjectsDelegate90 = AutoGeneratedStaticCollectObjectsForQueue89;
			obj90.InitializeForAutoGeneration(collectObjectsDelegate90, hasNoChildObject: true);
			SaveId saveId91 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30013 "));
			ContainerDefinition obj91 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId91);
			CollectObjectsDelegate collectObjectsDelegate91 = AutoGeneratedStaticCollectObjectsForQueue90;
			obj91.InitializeForAutoGeneration(collectObjectsDelegate91, hasNoChildObject: true);
			SaveId saveId92 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30014 "));
			ContainerDefinition obj92 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId92);
			CollectObjectsDelegate collectObjectsDelegate92 = AutoGeneratedStaticCollectObjectsForQueue91;
			obj92.InitializeForAutoGeneration(collectObjectsDelegate92, hasNoChildObject: true);
			SaveId saveId93 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30015 "));
			ContainerDefinition obj93 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId93);
			CollectObjectsDelegate collectObjectsDelegate93 = AutoGeneratedStaticCollectObjectsForQueue92;
			obj93.InitializeForAutoGeneration(collectObjectsDelegate93, hasNoChildObject: true);
			SaveId saveId94 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30016 "));
			ContainerDefinition obj94 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId94);
			CollectObjectsDelegate collectObjectsDelegate94 = AutoGeneratedStaticCollectObjectsForQueue93;
			obj94.InitializeForAutoGeneration(collectObjectsDelegate94, hasNoChildObject: true);
			SaveId saveId95 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30017 "));
			ContainerDefinition obj95 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId95);
			CollectObjectsDelegate collectObjectsDelegate95 = AutoGeneratedStaticCollectObjectsForQueue94;
			obj95.InitializeForAutoGeneration(collectObjectsDelegate95, hasNoChildObject: true);
			SaveId saveId96 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30018 "));
			ContainerDefinition obj96 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId96);
			CollectObjectsDelegate collectObjectsDelegate96 = AutoGeneratedStaticCollectObjectsForQueue95;
			obj96.InitializeForAutoGeneration(collectObjectsDelegate96, hasNoChildObject: true);
			SaveId saveId97 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30019 "));
			ContainerDefinition obj97 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId97);
			CollectObjectsDelegate collectObjectsDelegate97 = AutoGeneratedStaticCollectObjectsForQueue96;
			obj97.InitializeForAutoGeneration(collectObjectsDelegate97, hasNoChildObject: true);
			SaveId saveId98 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30020 "));
			ContainerDefinition obj98 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId98);
			CollectObjectsDelegate collectObjectsDelegate98 = AutoGeneratedStaticCollectObjectsForQueue97;
			obj98.InitializeForAutoGeneration(collectObjectsDelegate98, hasNoChildObject: true);
			SaveId saveId99 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 4 0 30021 "));
			ContainerDefinition obj99 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId99);
			CollectObjectsDelegate collectObjectsDelegate99 = AutoGeneratedStaticCollectObjectsForQueue98;
			obj99.InitializeForAutoGeneration(collectObjectsDelegate99, hasNoChildObject: true);
			SaveId saveId100 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30001 "));
			ContainerDefinition obj100 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId100);
			CollectObjectsDelegate collectObjectsDelegate100 = AutoGeneratedStaticCollectObjectsForArray99;
			obj100.InitializeForAutoGeneration(collectObjectsDelegate100, hasNoChildObject: true);
			SaveId saveId101 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30002 "));
			ContainerDefinition obj101 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId101);
			CollectObjectsDelegate collectObjectsDelegate101 = AutoGeneratedStaticCollectObjectsForArray100;
			obj101.InitializeForAutoGeneration(collectObjectsDelegate101, hasNoChildObject: true);
			SaveId saveId102 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30003 "));
			ContainerDefinition obj102 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId102);
			CollectObjectsDelegate collectObjectsDelegate102 = AutoGeneratedStaticCollectObjectsForArray101;
			obj102.InitializeForAutoGeneration(collectObjectsDelegate102, hasNoChildObject: true);
			SaveId saveId103 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30004 "));
			ContainerDefinition obj103 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId103);
			CollectObjectsDelegate collectObjectsDelegate103 = AutoGeneratedStaticCollectObjectsForArray102;
			obj103.InitializeForAutoGeneration(collectObjectsDelegate103, hasNoChildObject: true);
			SaveId saveId104 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30005 "));
			ContainerDefinition obj104 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId104);
			CollectObjectsDelegate collectObjectsDelegate104 = AutoGeneratedStaticCollectObjectsForArray103;
			obj104.InitializeForAutoGeneration(collectObjectsDelegate104, hasNoChildObject: true);
			SaveId saveId105 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30006 "));
			ContainerDefinition obj105 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId105);
			CollectObjectsDelegate collectObjectsDelegate105 = AutoGeneratedStaticCollectObjectsForArray104;
			obj105.InitializeForAutoGeneration(collectObjectsDelegate105, hasNoChildObject: true);
			SaveId saveId106 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30007 "));
			ContainerDefinition obj106 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId106);
			CollectObjectsDelegate collectObjectsDelegate106 = AutoGeneratedStaticCollectObjectsForArray105;
			obj106.InitializeForAutoGeneration(collectObjectsDelegate106, hasNoChildObject: true);
			SaveId saveId107 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30008 "));
			ContainerDefinition obj107 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId107);
			CollectObjectsDelegate collectObjectsDelegate107 = AutoGeneratedStaticCollectObjectsForArray106;
			obj107.InitializeForAutoGeneration(collectObjectsDelegate107, hasNoChildObject: true);
			SaveId saveId108 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30009 "));
			ContainerDefinition obj108 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId108);
			CollectObjectsDelegate collectObjectsDelegate108 = AutoGeneratedStaticCollectObjectsForArray107;
			obj108.InitializeForAutoGeneration(collectObjectsDelegate108, hasNoChildObject: true);
			SaveId saveId109 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30010 "));
			ContainerDefinition obj109 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId109);
			CollectObjectsDelegate collectObjectsDelegate109 = AutoGeneratedStaticCollectObjectsForArray108;
			obj109.InitializeForAutoGeneration(collectObjectsDelegate109, hasNoChildObject: true);
			SaveId saveId110 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30011 "));
			ContainerDefinition obj110 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId110);
			CollectObjectsDelegate collectObjectsDelegate110 = AutoGeneratedStaticCollectObjectsForArray109;
			obj110.InitializeForAutoGeneration(collectObjectsDelegate110, hasNoChildObject: true);
			SaveId saveId111 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30012 "));
			ContainerDefinition obj111 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId111);
			CollectObjectsDelegate collectObjectsDelegate111 = AutoGeneratedStaticCollectObjectsForArray110;
			obj111.InitializeForAutoGeneration(collectObjectsDelegate111, hasNoChildObject: true);
			SaveId saveId112 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30013 "));
			ContainerDefinition obj112 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId112);
			CollectObjectsDelegate collectObjectsDelegate112 = AutoGeneratedStaticCollectObjectsForArray111;
			obj112.InitializeForAutoGeneration(collectObjectsDelegate112, hasNoChildObject: true);
			SaveId saveId113 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30014 "));
			ContainerDefinition obj113 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId113);
			CollectObjectsDelegate collectObjectsDelegate113 = AutoGeneratedStaticCollectObjectsForArray112;
			obj113.InitializeForAutoGeneration(collectObjectsDelegate113, hasNoChildObject: true);
			SaveId saveId114 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30015 "));
			ContainerDefinition obj114 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId114);
			CollectObjectsDelegate collectObjectsDelegate114 = AutoGeneratedStaticCollectObjectsForArray113;
			obj114.InitializeForAutoGeneration(collectObjectsDelegate114, hasNoChildObject: true);
			SaveId saveId115 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30016 "));
			ContainerDefinition obj115 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId115);
			CollectObjectsDelegate collectObjectsDelegate115 = AutoGeneratedStaticCollectObjectsForArray114;
			obj115.InitializeForAutoGeneration(collectObjectsDelegate115, hasNoChildObject: true);
			SaveId saveId116 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30017 "));
			ContainerDefinition obj116 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId116);
			CollectObjectsDelegate collectObjectsDelegate116 = AutoGeneratedStaticCollectObjectsForArray115;
			obj116.InitializeForAutoGeneration(collectObjectsDelegate116, hasNoChildObject: true);
			SaveId saveId117 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30018 "));
			ContainerDefinition obj117 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId117);
			CollectObjectsDelegate collectObjectsDelegate117 = AutoGeneratedStaticCollectObjectsForArray116;
			obj117.InitializeForAutoGeneration(collectObjectsDelegate117, hasNoChildObject: true);
			SaveId saveId118 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30019 "));
			ContainerDefinition obj118 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId118);
			CollectObjectsDelegate collectObjectsDelegate118 = AutoGeneratedStaticCollectObjectsForArray117;
			obj118.InitializeForAutoGeneration(collectObjectsDelegate118, hasNoChildObject: true);
			SaveId saveId119 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30020 "));
			ContainerDefinition obj119 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId119);
			CollectObjectsDelegate collectObjectsDelegate119 = AutoGeneratedStaticCollectObjectsForArray118;
			obj119.InitializeForAutoGeneration(collectObjectsDelegate119, hasNoChildObject: true);
			SaveId saveId120 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 3 0 30021 "));
			ContainerDefinition obj120 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId120);
			CollectObjectsDelegate collectObjectsDelegate120 = AutoGeneratedStaticCollectObjectsForArray119;
			obj120.InitializeForAutoGeneration(collectObjectsDelegate120, hasNoChildObject: true);
			SaveId saveId121 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30001 0 30021 "));
			ContainerDefinition obj121 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId121);
			CollectObjectsDelegate collectObjectsDelegate121 = AutoGeneratedStaticCollectObjectsForDictionary120;
			obj121.InitializeForAutoGeneration(collectObjectsDelegate121, hasNoChildObject: true);
			SaveId saveId122 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30021 0 30001 "));
			ContainerDefinition obj122 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId122);
			CollectObjectsDelegate collectObjectsDelegate122 = AutoGeneratedStaticCollectObjectsForDictionary121;
			obj122.InitializeForAutoGeneration(collectObjectsDelegate122, hasNoChildObject: true);
			SaveId saveId123 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30001 0 30001 "));
			ContainerDefinition obj123 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId123);
			CollectObjectsDelegate collectObjectsDelegate123 = AutoGeneratedStaticCollectObjectsForDictionary122;
			obj123.InitializeForAutoGeneration(collectObjectsDelegate123, hasNoChildObject: true);
			SaveId saveId124 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30021 0 30021 "));
			ContainerDefinition obj124 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId124);
			CollectObjectsDelegate collectObjectsDelegate124 = AutoGeneratedStaticCollectObjectsForDictionary123;
			obj124.InitializeForAutoGeneration(collectObjectsDelegate124, hasNoChildObject: true);
			SaveId saveId125 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30009 0 30001 "));
			ContainerDefinition obj125 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId125);
			CollectObjectsDelegate collectObjectsDelegate125 = AutoGeneratedStaticCollectObjectsForDictionary124;
			obj125.InitializeForAutoGeneration(collectObjectsDelegate125, hasNoChildObject: true);
			SaveId saveId126 = SaveId.ReadSaveIdFrom(new TaleWorlds.Library.StringReader("2 2 0 30021 0 30007 "));
			ContainerDefinition obj126 = (ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId126);
			CollectObjectsDelegate collectObjectsDelegate126 = AutoGeneratedStaticCollectObjectsForDictionary125;
			obj126.InitializeForAutoGeneration(collectObjectsDelegate126, hasNoChildObject: true);
		}

		private static void AutoGeneratedStaticCollectObjectsForList0(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList1(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList2(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList3(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList4(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList5(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList6(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList7(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList8(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList9(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList10(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList11(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList12(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList13(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList14(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList15(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList16(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList17(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList18(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList19(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList20(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList21(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList22(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList23(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList24(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList25(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList26(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList27(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList28(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList29(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList30(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList31(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList32(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList33(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList34(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList35(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList36(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList37(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList38(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList39(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList40(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList41(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList42(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList43(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList44(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList45(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList46(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList47(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList48(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList49(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList50(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList51(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList52(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList53(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList54(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList55(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList56(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList57(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList58(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList59(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList60(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList61(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList62(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList63(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList64(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList65(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList66(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList67(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList68(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList69(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList70(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList71(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList72(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList73(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList74(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForList75(object o, List<object> collectedObjects)
		{
			IList list = (IList)o;
			for (int i = 0; i < list.Count; i++)
			{
				Tuple<bool, float> tuple = (Tuple<bool, float>)list[i];
				if (tuple != null)
				{
					collectedObjects.Add(tuple);
					_ = tuple.Item1;
					_ = tuple.Item2;
				}
			}
		}

		private static void AutoGeneratedStaticCollectObjectsForList76(object o, List<object> collectedObjects)
		{
			IList list = (IList)o;
			for (int i = 0; i < list.Count; i++)
			{
				Tuple<bool, float> tuple = (Tuple<bool, float>)list[i];
				if (tuple != null)
				{
					collectedObjects.Add(tuple);
					_ = tuple.Item1;
					_ = tuple.Item2;
				}
			}
		}

		private static void AutoGeneratedStaticCollectObjectsForList77(object o, List<object> collectedObjects)
		{
			IList list = (IList)o;
			for (int i = 0; i < list.Count; i++)
			{
				Tuple<bool, float> tuple = (Tuple<bool, float>)list[i];
				if (tuple != null)
				{
					collectedObjects.Add(tuple);
					_ = tuple.Item1;
					_ = tuple.Item2;
				}
			}
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue78(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue79(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue80(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue81(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue82(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue83(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue84(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue85(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue86(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue87(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue88(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue89(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue90(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue91(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue92(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue93(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue94(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue95(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue96(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue97(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForQueue98(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray99(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray100(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray101(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray102(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray103(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray104(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray105(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray106(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray107(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray108(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray109(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray110(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray111(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray112(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray113(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray114(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray115(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray116(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray117(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray118(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForArray119(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary120(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary121(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary122(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary123(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary124(object o, List<object> collectedObjects)
		{
		}

		private static void AutoGeneratedStaticCollectObjectsForDictionary125(object o, List<object> collectedObjects)
		{
		}
	}
	internal static class TypeExtensions
	{
		internal static bool IsContainer(this Type type)
		{
			ContainerType containerType;
			return type.IsContainer(out containerType);
		}

		internal static bool IsContainer(this Type type, out ContainerType containerType)
		{
			containerType = ContainerType.None;
			if (type.IsGenericType && !type.IsGenericTypeDefinition)
			{
				Type genericTypeDefinition = type.GetGenericTypeDefinition();
				if (genericTypeDefinition == typeof(Dictionary<, >))
				{
					containerType = ContainerType.Dictionary;
					return true;
				}
				if (genericTypeDefinition == typeof(List<>))
				{
					containerType = ContainerType.List;
					return true;
				}
				if (genericTypeDefinition == typeof(MBList<>))
				{
					containerType = ContainerType.CustomList;
					return true;
				}
				if (genericTypeDefinition == typeof(MBReadOnlyList<>))
				{
					containerType = ContainerType.CustomReadOnlyList;
					return true;
				}
				if (genericTypeDefinition == typeof(Queue<>))
				{
					containerType = ContainerType.Queue;
					return true;
				}
			}
			else if (type.IsArray)
			{
				containerType = ContainerType.Array;
				return true;
			}
			return false;
		}
	}
	internal static class ZipExtensions
	{
		public static void FillFrom(this ZipArchiveEntry entry, byte[] data)
		{
			using Stream stream = entry.Open();
			stream.Write(data, 0, data.Length);
		}

		public static void FillFrom(this ZipArchiveEntry entry, TaleWorlds.Library.BinaryWriter writer)
		{
			using Stream stream = entry.Open();
			byte[] finalData = writer.GetFinalData();
			stream.Write(finalData, 0, finalData.Length);
		}

		public static TaleWorlds.Library.BinaryReader GetBinaryReader(this ZipArchiveEntry entry)
		{
			TaleWorlds.Library.BinaryReader binaryReader = null;
			using Stream stream = entry.Open();
			using MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			return new TaleWorlds.Library.BinaryReader(memoryStream.ToArray());
		}

		public static byte[] GetBinaryData(this ZipArchiveEntry entry)
		{
			byte[] array = null;
			using Stream stream = entry.Open();
			using MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			return memoryStream.ToArray();
		}
	}
}
namespace TaleWorlds.SaveSystem.Save
{
	internal class ContainerSaveData
	{
		private ContainerType _containerType;

		private ElementSaveData[] _keys;

		private ElementSaveData[] _values;

		private ContainerDefinition _typeDefinition;

		private int _elementCount;

		private List<ObjectSaveData> _childStructs;

		public int ObjectId { get; private set; }

		public ISaveContext Context { get; private set; }

		public object Target { get; private set; }

		public Type Type { get; private set; }

		internal int ElementPropertyCount
		{
			get
			{
				if (_childStructs.Count <= 0)
				{
					return 0;
				}
				return _childStructs[0].PropertyCount;
			}
		}

		internal int ElementFieldCount
		{
			get
			{
				if (_childStructs.Count <= 0)
				{
					return 0;
				}
				return _childStructs[0].FieldCount;
			}
		}

		public ContainerSaveData(ISaveContext context, int objectId, object target, ContainerType containerType)
		{
			ObjectId = objectId;
			Context = context;
			Target = target;
			_containerType = containerType;
			Type = target.GetType();
			_elementCount = GetElementCount();
			_childStructs = new List<ObjectSaveData>();
			_typeDefinition = context.DefinitionContext.GetContainerDefinition(Type);
			if (_typeDefinition == null)
			{
				throw new Exception("Could not find type definition of container type: " + Type);
			}
		}

		public void CollectChildren()
		{
			_keys = new ElementSaveData[_elementCount];
			_values = new ElementSaveData[_elementCount];
			if (_containerType == ContainerType.Dictionary)
			{
				IDictionary obj = (IDictionary)Target;
				int num = 0;
				{
					foreach (DictionaryEntry item in obj)
					{
						object key = item.Key;
						object value = item.Value;
						ElementSaveData elementSaveData = new ElementSaveData(this, key, num);
						ElementSaveData elementSaveData2 = new ElementSaveData(this, value, _elementCount + num);
						_keys[num] = elementSaveData;
						_values[num] = elementSaveData2;
						num++;
					}
					return;
				}
			}
			if (_containerType == ContainerType.List || _containerType == ContainerType.CustomList || _containerType == ContainerType.CustomReadOnlyList)
			{
				IList list = (IList)Target;
				for (int i = 0; i < _elementCount; i++)
				{
					object value2 = list[i];
					ElementSaveData elementSaveData3 = new ElementSaveData(this, value2, i);
					_values[i] = elementSaveData3;
				}
				return;
			}
			if (_containerType == ContainerType.Queue)
			{
				ICollection obj2 = (ICollection)Target;
				int num2 = 0;
				{
					foreach (object? item2 in obj2)
					{
						ElementSaveData elementSaveData4 = new ElementSaveData(this, item2, num2);
						_values[num2] = elementSaveData4;
						num2++;
					}
					return;
				}
			}
			if (_containerType == ContainerType.Array)
			{
				Array array = (Array)Target;
				for (int j = 0; j < _elementCount; j++)
				{
					object value3 = array.GetValue(j);
					ElementSaveData elementSaveData5 = new ElementSaveData(this, value3, j);
					_values[j] = elementSaveData5;
				}
			}
		}

		public void SaveHeaderTo(SaveEntryFolder parentFolder, IArchiveContext archiveContext)
		{
			SaveEntryFolder saveEntryFolder = archiveContext.CreateFolder(parentFolder, new FolderId(ObjectId, SaveFolderExtension.Container), 1);
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			_typeDefinition.SaveId.WriteTo(binaryWriter);
			binaryWriter.WriteByte((byte)_containerType);
			binaryWriter.WriteInt(GetElementCount());
			saveEntryFolder.CreateEntry(new EntryId(-1, SaveEntryExtension.Object)).FillFrom(binaryWriter);
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
		}

		public void SaveHeaderDataTo(TaleWorlds.Library.BinaryWriter headerWriter, int folderId)
		{
			headerWriter.Write3ByteInt(folderId);
			headerWriter.Write3ByteInt(-1);
			headerWriter.WriteByte(9);
			headerWriter.WriteShort((short)GetHeaderDataSize());
			_typeDefinition.SaveId.WriteTo(headerWriter);
			headerWriter.WriteByte((byte)_containerType);
			headerWriter.WriteInt(GetElementCount());
		}

		public void SaveHeaderFolderTo(TaleWorlds.Library.BinaryWriter headerWriter, int folderId)
		{
			headerWriter.Write3ByteInt(-1);
			headerWriter.Write3ByteInt(folderId);
			headerWriter.Write3ByteInt(ObjectId);
			headerWriter.WriteByte(3);
		}

		private int GetHeaderDataSize()
		{
			return 5 + _typeDefinition.SaveId.GetSizeInBytes();
		}

		public int GetHeaderSize()
		{
			return GetHeaderDataSize() + 19;
		}

		public int GetDataSize()
		{
			int num = 18;
			for (int i = 0; i < _elementCount; i++)
			{
				num += _values[i].GetDataSize();
				num += GetMemberEntrySize();
				if (_containerType == ContainerType.Dictionary)
				{
					num += _keys[i].GetDataSize();
					num += GetMemberEntrySize();
				}
			}
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					num += childStruct.GetDataSize() - 8;
				}
			}
			return num;
		}

		private int GetMemberEntrySize()
		{
			return 9;
		}

		public int GetEntryCount()
		{
			int num = ((_containerType == ContainerType.Dictionary) ? (_elementCount * 2) : _elementCount);
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					num += childStruct.GetEntryCount();
				}
			}
			return num;
		}

		public int GetFolderCount()
		{
			int num = 1;
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					num += childStruct.GetFolderCount();
				}
			}
			return num;
		}

		public void SaveDataFolder(TaleWorlds.Library.BinaryWriter writer, ref int folderId)
		{
			writer.Write3ByteInt(-1);
			writer.Write3ByteInt(0);
			writer.Write3ByteInt(ObjectId);
			writer.WriteByte(3);
			folderId++;
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					childStruct.SaveDataFolder(writer, 0, ref folderId);
				}
			}
		}

		public void SaveTo(TaleWorlds.Library.BinaryWriter writer, ref int folderId)
		{
			for (int i = 0; i < _elementCount; i++)
			{
				WriteElementEntry(writer, _values[i], folderId, i, SaveEntryExtension.Value);
				_values[i].SaveTo(writer);
				if (_containerType == ContainerType.Dictionary)
				{
					WriteElementEntry(writer, _keys[i], folderId, i, SaveEntryExtension.Key);
					_keys[i].SaveTo(writer);
				}
			}
			folderId++;
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					childStruct.SaveTo(writer, ref folderId);
				}
			}
		}

		public void SaveTo(SaveEntryFolder parentFolder, IArchiveContext archiveContext)
		{
			int entryCount = ((_containerType == ContainerType.Dictionary) ? (_elementCount * 2) : _elementCount);
			SaveEntryFolder saveEntryFolder = archiveContext.CreateFolder(parentFolder, new FolderId(ObjectId, SaveFolderExtension.Container), entryCount);
			for (int i = 0; i < _elementCount; i++)
			{
				ElementSaveData obj = _values[i];
				TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
				obj.SaveTo(binaryWriter);
				saveEntryFolder.CreateEntry(new EntryId(i, SaveEntryExtension.Value)).FillFrom(binaryWriter);
				BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
				if (_containerType == ContainerType.Dictionary)
				{
					ElementSaveData obj2 = _keys[i];
					TaleWorlds.Library.BinaryWriter binaryWriter2 = BinaryWriterFactory.GetBinaryWriter();
					obj2.SaveTo(binaryWriter2);
					saveEntryFolder.CreateEntry(new EntryId(i, SaveEntryExtension.Key)).FillFrom(binaryWriter2);
					BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter2);
				}
			}
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				TypeDefinition structDefinition = Context.DefinitionContext.GetStructDefinition(childStruct.Type);
				if (structDefinition == null || !(structDefinition is StructDefinition) || !(childStruct.Target is ISavedStruct savedStruct) || !savedStruct.IsDefault())
				{
					childStruct.SaveTo(saveEntryFolder, archiveContext);
				}
			}
		}

		private void WriteElementEntry(TaleWorlds.Library.BinaryWriter writer, ElementSaveData data, int parentFolderId, int id, SaveEntryExtension extension)
		{
			writer.Write3ByteInt(parentFolderId);
			writer.Write3ByteInt(id);
			writer.WriteByte((byte)extension);
			writer.WriteShort((short)data.GetDataSize());
		}

		internal int GetElementCount()
		{
			if (_containerType == ContainerType.List || _containerType == ContainerType.CustomList || _containerType == ContainerType.CustomReadOnlyList)
			{
				return ((IList)Target).Count;
			}
			if (_containerType == ContainerType.Queue)
			{
				return ((ICollection)Target).Count;
			}
			if (_containerType == ContainerType.Dictionary)
			{
				return ((IDictionary)Target).Count;
			}
			if (_containerType == ContainerType.Array)
			{
				return ((Array)Target).GetLength(0);
			}
			return 0;
		}

		public void CollectStrings()
		{
			foreach (string item in GetChildString())
			{
				Context.AddOrGetStringId(item);
			}
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				childStruct.CollectStrings();
			}
		}

		public void CollectStringsInto(List<string> collection)
		{
			foreach (string item in GetChildString())
			{
				collection.Add(item);
			}
		}

		public void CollectStructs()
		{
			foreach (ElementSaveData childElementSaveData in GetChildElementSaveDatas())
			{
				if (childElementSaveData.MemberType == SavedMemberType.CustomStruct)
				{
					object elementValue = childElementSaveData.ElementValue;
					ObjectSaveData item = new ObjectSaveData(Context, childElementSaveData.ElementIndex, elementValue, isClass: false);
					_childStructs.Add(item);
				}
			}
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				childStruct.CollectStructs();
			}
		}

		public void CollectMembers()
		{
			foreach (ObjectSaveData childStruct in _childStructs)
			{
				childStruct.CollectMembers();
			}
		}

		public IEnumerable<ElementSaveData> GetChildElementSaveDatas()
		{
			for (int i = 0; i < _elementCount; i++)
			{
				ElementSaveData elementSaveData = _keys[i];
				ElementSaveData value = _values[i];
				if (elementSaveData != null)
				{
					yield return elementSaveData;
				}
				if (value != null)
				{
					yield return value;
				}
			}
		}

		public IEnumerable<object> GetChildElements()
		{
			return GetChildElements(_containerType, Target);
		}

		public static IEnumerable<object> GetChildElements(ContainerType containerType, object target)
		{
			switch (containerType)
			{
			case ContainerType.List:
			case ContainerType.CustomList:
			case ContainerType.CustomReadOnlyList:
			{
				IList list = (IList)target;
				for (int i = 0; i < list.Count; i++)
				{
					object obj = list[i];
					if (obj != null)
					{
						yield return obj;
					}
				}
				break;
			}
			case ContainerType.Queue:
			{
				ICollection collection = (ICollection)target;
				foreach (object? item in collection)
				{
					if (item != null)
					{
						yield return item;
					}
				}
				break;
			}
			case ContainerType.Dictionary:
			{
				IDictionary dictionary = (IDictionary)target;
				foreach (DictionaryEntry entry in dictionary)
				{
					yield return entry.Key;
					object value2 = entry.Value;
					if (value2 != null)
					{
						yield return value2;
					}
				}
				break;
			}
			case ContainerType.Array:
			{
				Array array = (Array)target;
				for (int i = 0; i < array.Length; i++)
				{
					object value = array.GetValue(i);
					if (value != null)
					{
						yield return value;
					}
				}
				break;
			}
			}
		}

		public IEnumerable<object> GetChildObjects(ISaveContext context)
		{
			List<object> list = new List<object>();
			GetChildObjects(context, _typeDefinition, _containerType, Target, list);
			return list;
		}

		public static void GetChildObjects(ISaveContext context, ContainerDefinition containerDefinition, ContainerType containerType, object target, List<object> collectedObjects)
		{
			if (containerDefinition.CollectObjectsMethod != null)
			{
				if (!containerDefinition.HasNoChildObject)
				{
					containerDefinition.CollectObjectsMethod(target, collectedObjects);
				}
				return;
			}
			switch (containerType)
			{
			case ContainerType.List:
			case ContainerType.CustomList:
			case ContainerType.CustomReadOnlyList:
			{
				IList list = (IList)target;
				for (int j = 0; j < list.Count; j++)
				{
					object obj = list[j];
					if (obj != null)
					{
						ProcessChildObjectElement(obj, context, collectedObjects);
					}
				}
				return;
			}
			case ContainerType.Queue:
			{
				foreach (object? item in (ICollection)target)
				{
					if (item != null)
					{
						ProcessChildObjectElement(item, context, collectedObjects);
					}
				}
				return;
			}
			case ContainerType.Dictionary:
			{
				foreach (DictionaryEntry item2 in (IDictionary)target)
				{
					ProcessChildObjectElement(item2.Key, context, collectedObjects);
					object value2 = item2.Value;
					if (value2 != null)
					{
						ProcessChildObjectElement(value2, context, collectedObjects);
					}
				}
				return;
			}
			case ContainerType.Array:
			{
				Array array = (Array)target;
				for (int i = 0; i < array.Length; i++)
				{
					object value = array.GetValue(i);
					if (value != null)
					{
						ProcessChildObjectElement(value, context, collectedObjects);
					}
				}
				return;
			}
			}
			foreach (object childElement in GetChildElements(containerType, target))
			{
				ProcessChildObjectElement(childElement, context, collectedObjects);
			}
		}

		private static void ProcessChildObjectElement(object childElement, ISaveContext context, List<object> collectedObjects)
		{
			Type type = childElement.GetType();
			bool isClass = type.IsClass;
			if (isClass && type != typeof(string))
			{
				collectedObjects.Add(childElement);
			}
			else
			{
				if (isClass)
				{
					return;
				}
				TypeDefinition structDefinition = context.DefinitionContext.GetStructDefinition(type);
				if (structDefinition == null)
				{
					return;
				}
				if (structDefinition.CollectObjectsMethod != null)
				{
					structDefinition.CollectObjectsMethod(childElement, collectedObjects);
					return;
				}
				for (int i = 0; i < structDefinition.MemberDefinitions.Count; i++)
				{
					MemberDefinition memberDefinition = structDefinition.MemberDefinitions[i];
					ObjectSaveData.GetChildObjectFrom(context, childElement, memberDefinition, collectedObjects);
				}
			}
		}

		private IEnumerable<object> GetChildString()
		{
			foreach (object childElement in GetChildElements())
			{
				if (childElement.GetType() == typeof(string))
				{
					yield return childElement;
				}
			}
		}
	}
	internal class ElementSaveData : VariableSaveData
	{
		public object ElementValue { get; private set; }

		public int ElementIndex { get; private set; }

		public ElementSaveData(ContainerSaveData containerSaveData, object value, int index)
			: base(containerSaveData.Context)
		{
			ElementValue = value;
			ElementIndex = index;
			if (value == null)
			{
				InitializeDataAsNullObject(MemberTypeId.Invalid);
				return;
			}
			TypeDefinitionBase typeDefinition = containerSaveData.Context.DefinitionContext.GetTypeDefinition(value.GetType());
			if (typeDefinition is TypeDefinition { IsClassDefinition: false })
			{
				InitializeDataAsCustomStruct(MemberTypeId.Invalid, index, typeDefinition);
			}
			else
			{
				InitializeData(MemberTypeId.Invalid, value.GetType(), typeDefinition, value);
			}
		}
	}
	internal class FieldSaveData : MemberSaveData
	{
		public FieldDefinition FieldDefinition { get; private set; }

		public MemberTypeId SaveId { get; private set; }

		public FieldSaveData(ObjectSaveData objectSaveData, FieldDefinition fieldDefinition, MemberTypeId saveId)
			: base(objectSaveData)
		{
			FieldDefinition = fieldDefinition;
			SaveId = saveId;
		}

		public override void Initialize(TypeDefinitionBase typeDefinition)
		{
			object value = FieldDefinition.GetValue(base.ObjectSaveData.Target);
			Type fieldType = FieldDefinition.FieldInfo.FieldType;
			InitializeData(SaveId, fieldType, typeDefinition, value);
		}

		public override void InitializeAsCustomStruct(int structId)
		{
			InitializeDataAsCustomStruct(SaveId, structId, base.TypeDefinition);
		}
	}
	internal interface ISaveContext
	{
		DefinitionContext DefinitionContext { get; }

		GameData SaveData { get; }

		int AddOrGetStringId(string text);

		int GetObjectId(object target);

		int GetContainerId(object target);

		int GetStringId(string target);

		bool Save(object target, MetaData metaData, out string errorMessage);
	}
	public class LegacySaveContext : ISaveContext
	{
		public struct SaveStatistics
		{
			private Dictionary<string, (int, int, int, long)> _typeStatistics;

			private Dictionary<string, (int, int, int, int, long)> _containerStatistics;

			public SaveStatistics(Dictionary<string, (int, int, int, long)> typeStatistics, Dictionary<string, (int, int, int, int, long)> containerStatistics)
			{
				_typeStatistics = typeStatistics;
				_containerStatistics = containerStatistics;
			}

			public (int, int, int, long) GetObjectCounts(string key)
			{
				if (_typeStatistics.ContainsKey(key))
				{
					return _typeStatistics[key];
				}
				return default((int, int, int, long));
			}

			public (int, int, int, int, long) GetContainerCounts(string key)
			{
				return _containerStatistics[key];
			}

			public long GetContainerSize(string key)
			{
				return _containerStatistics[key].Item5;
			}

			public List<string> GetTypeKeys()
			{
				return _typeStatistics.Keys.ToList();
			}

			public List<string> GetContainerKeys()
			{
				return _containerStatistics.Keys.ToList();
			}
		}

		private List<object> _childObjects;

		private Dictionary<object, int> _idsOfChildObjects;

		private List<object> _childContainers;

		private Dictionary<object, int> _idsOfChildContainers;

		private List<string> _strings;

		private Dictionary<string, int> _idsOfStrings;

		private List<object> _temporaryCollectedObjects;

		private object _locker;

		private static Dictionary<string, (int, int, int, long)> _typeStatistics;

		private static Dictionary<string, (int, int, int, int, long)> _containerStatistics;

		private Queue<object> _objectsToIterate;

		public object RootObject { get; private set; }

		public GameData SaveData { get; private set; }

		public DefinitionContext DefinitionContext { get; private set; }

		public static bool EnableSaveStatistics => false;

		public static SaveStatistics GetStatistics()
		{
			return new SaveStatistics(_typeStatistics, _containerStatistics);
		}

		public LegacySaveContext(DefinitionContext definitionContext)
		{
			DefinitionContext = definitionContext;
			_childObjects = new List<object>(131072);
			_idsOfChildObjects = new Dictionary<object, int>(131072);
			_strings = new List<string>(131072);
			_idsOfStrings = new Dictionary<string, int>(131072);
			_childContainers = new List<object>(131072);
			_idsOfChildContainers = new Dictionary<object, int>(131072);
			_temporaryCollectedObjects = new List<object>(4096);
			_locker = new object();
		}

		private void CollectObjects()
		{
			using (new PerformanceTestBlock("SaveContext::CollectObjects"))
			{
				_objectsToIterate = new Queue<object>(1024);
				_objectsToIterate.Enqueue(RootObject);
				while (_objectsToIterate.Count > 0)
				{
					object obj = _objectsToIterate.Dequeue();
					if (obj.GetType().IsContainer(out var containerType))
					{
						CollectContainerObjects(containerType, obj);
					}
					else
					{
						CollectObjects(obj);
					}
				}
			}
		}

		private void CollectContainerObjects(ContainerType containerType, object parent)
		{
			if (_idsOfChildContainers.ContainsKey(parent))
			{
				return;
			}
			int count = _childContainers.Count;
			_childContainers.Add(parent);
			_idsOfChildContainers.Add(parent, count);
			Type type = parent.GetType();
			ContainerDefinition containerDefinition = DefinitionContext.GetContainerDefinition(type);
			if (containerDefinition == null)
			{
				string message = "Cant find definition for " + type.FullName;
				TaleWorlds.Library.Debug.Print(message, 0, TaleWorlds.Library.Debug.DebugColor.Red);
				TaleWorlds.Library.Debug.FailedAssert(message, "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\LegacySaveContext.cs", "CollectContainerObjects", 151);
			}
			ContainerSaveData.GetChildObjects(this, containerDefinition, containerType, parent, _temporaryCollectedObjects);
			for (int i = 0; i < _temporaryCollectedObjects.Count; i++)
			{
				object obj = _temporaryCollectedObjects[i];
				if (obj != null)
				{
					_objectsToIterate.Enqueue(obj);
				}
			}
			_temporaryCollectedObjects.Clear();
		}

		private void CollectObjects(object parent)
		{
			if (_idsOfChildObjects.ContainsKey(parent))
			{
				return;
			}
			int count = _childObjects.Count;
			_childObjects.Add(parent);
			_idsOfChildObjects.Add(parent, count);
			Type type = parent.GetType();
			TypeDefinition classDefinition = DefinitionContext.GetClassDefinition(type);
			if (classDefinition == null)
			{
				throw new Exception("Could not find type definition of type: " + type);
			}
			ObjectSaveData.GetChildObjects(this, classDefinition, parent, _temporaryCollectedObjects);
			for (int i = 0; i < _temporaryCollectedObjects.Count; i++)
			{
				object obj = _temporaryCollectedObjects[i];
				if (obj != null)
				{
					_objectsToIterate.Enqueue(obj);
				}
			}
			_temporaryCollectedObjects.Clear();
		}

		public void AddStrings(List<string> texts)
		{
			lock (_locker)
			{
				for (int i = 0; i < texts.Count; i++)
				{
					string text = texts[i];
					if (text != null && !_idsOfStrings.ContainsKey(text))
					{
						int count = _strings.Count;
						_idsOfStrings.Add(text, count);
						_strings.Add(text);
					}
				}
			}
		}

		public int AddOrGetStringId(string text)
		{
			int num = -1;
			if (text == null)
			{
				num = -1;
			}
			else
			{
				lock (_locker)
				{
					if (_idsOfStrings.TryGetValue(text, out var value))
					{
						num = value;
					}
					else
					{
						num = _strings.Count;
						_idsOfStrings.Add(text, num);
						_strings.Add(text);
					}
				}
			}
			return num;
		}

		public int GetObjectId(object target)
		{
			if (!_idsOfChildObjects.TryGetValue(target, out var value))
			{
				TaleWorlds.Library.Debug.Print($"SAVE ERROR. Cant find {target} with type {target.GetType()}");
				TaleWorlds.Library.Debug.FailedAssert("SAVE ERROR. Cant find target object on save", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\LegacySaveContext.cs", "GetObjectId", 258);
			}
			return value;
		}

		public int GetContainerId(object target)
		{
			return _idsOfChildContainers[target];
		}

		public int GetStringId(string target)
		{
			if (target == null)
			{
				return -1;
			}
			int num = -1;
			lock (_locker)
			{
				return _idsOfStrings[target];
			}
		}

		private static void SaveStringTo(SaveEntryFolder stringsFolder, int id, string value)
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			binaryWriter.WriteString(value);
			stringsFolder.CreateEntry(new EntryId(id, SaveEntryExtension.Txt)).FillFrom(binaryWriter);
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
		}

		public bool Save(object target, MetaData metaData, out string errorMessage)
		{
			errorMessage = "";
			bool flag = false;
			if (EnableSaveStatistics)
			{
				_typeStatistics = new Dictionary<string, (int, int, int, long)>();
				_containerStatistics = new Dictionary<string, (int, int, int, int, long)>();
			}
			try
			{
				RootObject = target;
				using (new PerformanceTestBlock("SaveContext::Save"))
				{
					BinaryWriterFactory.Initialize();
					CollectObjects();
					ArchiveConcurrentSerializer headerSerializer = new ArchiveConcurrentSerializer();
					byte[][] objectData = new byte[_childObjects.Count][];
					using (new PerformanceTestBlock("SaveContext::Saving Objects"))
					{
						if (!EnableSaveStatistics)
						{
							TWParallel.ForWithoutRenderThread(0, _childObjects.Count, delegate(int startInclusive, int endExclusive)
							{
								for (int i = startInclusive; i < endExclusive; i++)
								{
									SaveSingleObject(headerSerializer, objectData, i);
								}
							});
						}
						else
						{
							for (int num = 0; num < _childObjects.Count; num++)
							{
								SaveSingleObject(headerSerializer, objectData, num);
							}
						}
					}
					byte[][] containerData = new byte[_childContainers.Count][];
					using (new PerformanceTestBlock("SaveContext::Saving Containers"))
					{
						if (!EnableSaveStatistics)
						{
							TWParallel.ForWithoutRenderThread(0, _childContainers.Count, delegate(int startInclusive, int endExclusive)
							{
								for (int i = startInclusive; i < endExclusive; i++)
								{
									SaveSingleContainer(headerSerializer, containerData, i);
								}
							});
						}
						else
						{
							for (int num2 = 0; num2 < _childContainers.Count; num2++)
							{
								SaveSingleContainer(headerSerializer, containerData, num2);
							}
						}
					}
					SaveEntryFolder saveEntryFolder = SaveEntryFolder.CreateRootFolder();
					TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
					binaryWriter.WriteInt(_idsOfChildObjects.Count);
					binaryWriter.WriteInt(_strings.Count);
					binaryWriter.WriteInt(_idsOfChildContainers.Count);
					saveEntryFolder.CreateEntry(new EntryId(-1, SaveEntryExtension.Config)).FillFrom(binaryWriter);
					headerSerializer.SerializeFolderConcurrent(saveEntryFolder);
					BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
					ArchiveSerializer archiveSerializer = new ArchiveSerializer();
					SaveEntryFolder saveEntryFolder2 = SaveEntryFolder.CreateRootFolder();
					SaveEntryFolder stringsFolder = archiveSerializer.CreateFolder(saveEntryFolder2, new FolderId(-1, SaveFolderExtension.Strings), _strings.Count);
					for (int num3 = 0; num3 < _strings.Count; num3++)
					{
						string value = _strings[num3];
						SaveStringTo(stringsFolder, num3, value);
					}
					archiveSerializer.SerializeFolder(saveEntryFolder2);
					byte[] array = null;
					byte[] array2 = null;
					array = headerSerializer.FinalizeAndGetBinaryDataConcurrent();
					array2 = archiveSerializer.FinalizeAndGetBinaryData();
					SaveData = new GameData(array, array2, objectData, containerData);
					BinaryWriterFactory.Release();
				}
				return true;
			}
			catch (Exception ex)
			{
				errorMessage = "SaveContext Error\n";
				errorMessage += ex.Message;
				return false;
			}
		}

		private void SaveSingleObject(ArchiveConcurrentSerializer headerSerializer, byte[][] objectData, int id)
		{
			object target = _childObjects[id];
			ArchiveSerializer archiveSerializer = new ArchiveSerializer();
			SaveEntryFolder saveEntryFolder = SaveEntryFolder.CreateRootFolder();
			SaveEntryFolder saveEntryFolder2 = SaveEntryFolder.CreateRootFolder();
			ObjectSaveData objectSaveData = new ObjectSaveData(this, id, target, isClass: true);
			objectSaveData.CollectStructs();
			objectSaveData.CollectMembers();
			objectSaveData.CollectStrings();
			objectSaveData.SaveHeaderTo(saveEntryFolder2, headerSerializer);
			objectSaveData.SaveTo(saveEntryFolder, archiveSerializer);
			headerSerializer.SerializeFolderConcurrent(saveEntryFolder2);
			archiveSerializer.SerializeFolder(saveEntryFolder);
			byte[] array = (objectData[id] = archiveSerializer.FinalizeAndGetBinaryData());
			if (EnableSaveStatistics)
			{
				string name = objectSaveData.Type.Name;
				int num = array.Length;
				if (_typeStatistics.TryGetValue(name, out var value))
				{
					_typeStatistics[name] = (value.Item1 + 1, value.Item2, value.Item3, value.Item4 + num);
				}
				else
				{
					_typeStatistics[name] = (1, objectSaveData.FieldCount, objectSaveData.PropertyCount, num);
				}
			}
		}

		private void SaveSingleContainer(ArchiveConcurrentSerializer headerSerializer, byte[][] containerData, int id)
		{
			object obj = _childContainers[id];
			ArchiveSerializer archiveSerializer = new ArchiveSerializer();
			SaveEntryFolder saveEntryFolder = SaveEntryFolder.CreateRootFolder();
			SaveEntryFolder saveEntryFolder2 = SaveEntryFolder.CreateRootFolder();
			obj.GetType().IsContainer(out var containerType);
			ContainerSaveData containerSaveData = new ContainerSaveData(this, id, obj, containerType);
			containerSaveData.CollectChildren();
			containerSaveData.CollectStructs();
			containerSaveData.CollectMembers();
			containerSaveData.CollectStrings();
			containerSaveData.SaveHeaderTo(saveEntryFolder2, headerSerializer);
			containerSaveData.SaveTo(saveEntryFolder, archiveSerializer);
			headerSerializer.SerializeFolderConcurrent(saveEntryFolder2);
			archiveSerializer.SerializeFolder(saveEntryFolder);
			byte[] array = (containerData[id] = archiveSerializer.FinalizeAndGetBinaryData());
			if (EnableSaveStatistics)
			{
				string containerName = GetContainerName(containerSaveData.Type);
				long num = array.Length;
				if (_containerStatistics.TryGetValue(containerName, out var value))
				{
					_containerStatistics[containerName] = (value.Item1 + 1, value.Item2 + containerSaveData.GetElementCount(), value.Item3, value.Item4, _containerStatistics[containerName].Item5 + num);
				}
				else
				{
					_containerStatistics[containerName] = (1, containerSaveData.GetElementCount(), containerSaveData.ElementFieldCount, containerSaveData.ElementPropertyCount, num);
				}
			}
		}

		private string GetContainerName(Type t)
		{
			string text = t.Name;
			Type[] genericArguments = t.GetGenericArguments();
			foreach (Type type in genericArguments)
			{
				text = ((!t.IsContainer()) ? (text + type.Name + ".") : (text + GetContainerName(type)));
			}
			return text.TrimEnd(new char[1] { '.' });
		}
	}
	internal abstract class MemberSaveData : VariableSaveData
	{
		public ObjectSaveData ObjectSaveData { get; private set; }

		protected MemberSaveData(ObjectSaveData objectSaveData)
			: base(objectSaveData.Context)
		{
			ObjectSaveData = objectSaveData;
		}

		public abstract void Initialize(TypeDefinitionBase typeDefinition);

		public abstract void InitializeAsCustomStruct(int structId);
	}
	internal class ObjectSaveData
	{
		private Dictionary<PropertyInfo, PropertySaveData> _propertyValues;

		private Dictionary<FieldInfo, FieldSaveData> _fieldValues;

		private List<MemberSaveData> _stringMembers;

		private TypeDefinition _typeDefinition;

		private Dictionary<MemberDefinition, ObjectSaveData> _childStructs;

		public int ObjectId { get; private set; }

		public ISaveContext Context { get; private set; }

		public object Target { get; private set; }

		public Type Type { get; private set; }

		public bool IsClass { get; private set; }

		internal int PropertyCount => _propertyValues.Count;

		internal int FieldCount => _fieldValues.Count;

		internal int ChildCount => _childStructs.Count;

		public int GetFolderCount()
		{
			int num = 1;
			foreach (KeyValuePair<MemberDefinition, ObjectSaveData> childStruct in _childStructs)
			{
				num += childStruct.Value.GetFolderCount();
			}
			return num;
		}

		public ObjectSaveData(ISaveContext context, int objectId, object target, bool isClass)
		{
			ObjectId = objectId;
			Context = context;
			Target = target;
			IsClass = isClass;
			_stringMembers = new List<MemberSaveData>();
			Type = target.GetType();
			if (IsClass)
			{
				_typeDefinition = context.DefinitionContext.GetClassDefinition(Type);
			}
			else
			{
				_typeDefinition = context.DefinitionContext.GetStructDefinition(Type);
			}
			_childStructs = new Dictionary<MemberDefinition, ObjectSaveData>(3);
			_propertyValues = new Dictionary<PropertyInfo, PropertySaveData>(_typeDefinition.PropertyDefinitions.Count);
			_fieldValues = new Dictionary<FieldInfo, FieldSaveData>(_typeDefinition.FieldDefinitions.Count);
			if (_typeDefinition == null)
			{
				throw new Exception("Could not find type definition of type: " + Type);
			}
		}

		public int GetEntryCount()
		{
			int num = 1 + PropertyCount + FieldCount;
			foreach (KeyValuePair<MemberDefinition, ObjectSaveData> childStruct in _childStructs)
			{
				num += childStruct.Value.GetEntryCount();
			}
			return num;
		}

		public void CollectMembers()
		{
			for (int i = 0; i < _typeDefinition.MemberDefinitions.Count; i++)
			{
				MemberDefinition memberDefinition = _typeDefinition.MemberDefinitions[i];
				MemberSaveData memberSaveData = null;
				if (memberDefinition is PropertyDefinition)
				{
					PropertyDefinition propertyDefinition = (PropertyDefinition)memberDefinition;
					PropertyInfo propertyInfo = propertyDefinition.PropertyInfo;
					MemberTypeId id = propertyDefinition.Id;
					PropertySaveData propertySaveData = new PropertySaveData(this, propertyDefinition, id);
					_propertyValues.Add(propertyInfo, propertySaveData);
					memberSaveData = propertySaveData;
				}
				else if (memberDefinition is FieldDefinition)
				{
					FieldDefinition fieldDefinition = (FieldDefinition)memberDefinition;
					FieldInfo fieldInfo = fieldDefinition.FieldInfo;
					MemberTypeId id2 = fieldDefinition.Id;
					FieldSaveData fieldSaveData = new FieldSaveData(this, fieldDefinition, id2);
					_fieldValues.Add(fieldInfo, fieldSaveData);
					memberSaveData = fieldSaveData;
				}
				Type memberType = memberDefinition.GetMemberType();
				TypeDefinitionBase typeDefinition = Context.DefinitionContext.GetTypeDefinition(memberType);
				if (typeDefinition is TypeDefinition { IsClassDefinition: false })
				{
					ObjectSaveData objectSaveData = _childStructs[memberDefinition];
					memberSaveData.InitializeAsCustomStruct(objectSaveData.ObjectId);
				}
				else
				{
					memberSaveData.Initialize(typeDefinition);
				}
				if (memberSaveData.MemberType == SavedMemberType.String)
				{
					_stringMembers.Add(memberSaveData);
				}
			}
			foreach (ObjectSaveData value in _childStructs.Values)
			{
				value.CollectMembers();
			}
		}

		public void CollectStringsInto(List<string> collection)
		{
			for (int i = 0; i < _stringMembers.Count; i++)
			{
				string item = (string)_stringMembers[i].Value;
				collection.Add(item);
			}
			foreach (ObjectSaveData value in _childStructs.Values)
			{
				value.CollectStringsInto(collection);
			}
		}

		public void CollectStrings()
		{
			for (int i = 0; i < _stringMembers.Count; i++)
			{
				string text = (string)_stringMembers[i].Value;
				Context.AddOrGetStringId(text);
			}
			foreach (ObjectSaveData value in _childStructs.Values)
			{
				value.CollectStrings();
			}
		}

		public void CollectStructs()
		{
			int num = 0;
			for (int i = 0; i < _typeDefinition.MemberDefinitions.Count; i++)
			{
				MemberDefinition memberDefinition = _typeDefinition.MemberDefinitions[i];
				Type memberType = memberDefinition.GetMemberType();
				if (Context.DefinitionContext.GetStructDefinition(memberType) != null)
				{
					object value = memberDefinition.GetValue(Target);
					ObjectSaveData value2 = new ObjectSaveData(Context, num, value, isClass: false);
					_childStructs.Add(memberDefinition, value2);
					num++;
				}
			}
			foreach (ObjectSaveData value3 in _childStructs.Values)
			{
				value3.CollectStructs();
			}
		}

		public void SaveHeaderTo(SaveEntryFolder parentFolder, IArchiveContext archiveContext)
		{
			SaveFolderExtension extension = (IsClass ? SaveFolderExtension.Object : SaveFolderExtension.Struct);
			SaveEntryFolder saveEntryFolder = archiveContext.CreateFolder(parentFolder, new FolderId(ObjectId, extension), 1);
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			_typeDefinition.SaveId.WriteTo(binaryWriter);
			binaryWriter.WriteShort((short)_propertyValues.Count);
			binaryWriter.WriteShort((short)_childStructs.Count);
			saveEntryFolder.CreateEntry(new EntryId(-1, SaveEntryExtension.Basics)).FillFrom(binaryWriter);
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
		}

		public void SaveHeaderFolderTo(TaleWorlds.Library.BinaryWriter headerWriter, int folderId)
		{
			headerWriter.Write3ByteInt(-1);
			headerWriter.Write3ByteInt(folderId);
			headerWriter.Write3ByteInt(ObjectId);
			SaveFolderExtension value = (IsClass ? SaveFolderExtension.Object : SaveFolderExtension.Struct);
			headerWriter.WriteByte((byte)value);
		}

		public void SaveHeaderDataTo(TaleWorlds.Library.BinaryWriter headerWriter, int folderId)
		{
			headerWriter.Write3ByteInt(folderId);
			headerWriter.Write3ByteInt(-1);
			headerWriter.WriteByte(8);
			WriteHeader(headerWriter);
		}

		private int GetHeaderDataSize()
		{
			return 4 + _typeDefinition.SaveId.GetSizeInBytes();
		}

		public int GetHeaderSize()
		{
			return GetHeaderDataSize() + 19;
		}

		public int GetDataSize()
		{
			int num = 31 + _typeDefinition.SaveId.GetSizeInBytes();
			foreach (KeyValuePair<FieldInfo, FieldSaveData> fieldValue in _fieldValues)
			{
				num += GetMemberEntrySize();
				num += fieldValue.Value.GetDataSize();
			}
			foreach (KeyValuePair<PropertyInfo, PropertySaveData> propertyValue in _propertyValues)
			{
				num += GetMemberEntrySize();
				num += propertyValue.Value.GetDataSize();
			}
			foreach (KeyValuePair<MemberDefinition, ObjectSaveData> childStruct in _childStructs)
			{
				num += childStruct.Value.GetDataSize() - 8;
			}
			return num;
		}

		public void SaveDataFolder(TaleWorlds.Library.BinaryWriter writer, int parentFolderId, ref int folderId)
		{
			writer.Write3ByteInt(parentFolderId);
			writer.Write3ByteInt(folderId);
			writer.Write3ByteInt(ObjectId);
			SaveFolderExtension value = (IsClass ? SaveFolderExtension.Object : SaveFolderExtension.Struct);
			writer.WriteByte((byte)value);
			int parentFolderId2 = folderId;
			folderId++;
			foreach (KeyValuePair<MemberDefinition, ObjectSaveData> childStruct in _childStructs)
			{
				childStruct.Value.SaveDataFolder(writer, parentFolderId2, ref folderId);
			}
		}

		public void SaveTo(TaleWorlds.Library.BinaryWriter writer, ref int folderId)
		{
			SaveHeaderDataTo(writer, folderId);
			int num = 0;
			foreach (KeyValuePair<FieldInfo, FieldSaveData> fieldValue in _fieldValues)
			{
				WriteMemberEntry(writer, fieldValue.Value, folderId, num++, SaveEntryExtension.Field);
				fieldValue.Value.SaveTo(writer);
			}
			num = 0;
			foreach (KeyValuePair<PropertyInfo, PropertySaveData> propertyValue in _propertyValues)
			{
				WriteMemberEntry(writer, propertyValue.Value, folderId, num++, SaveEntryExtension.Property);
				propertyValue.Value.SaveTo(writer);
			}
			folderId++;
			foreach (KeyValuePair<MemberDefinition, ObjectSaveData> childStruct in _childStructs)
			{
				childStruct.Value.SaveTo(writer, ref folderId);
			}
		}

		public void SaveTo(SaveEntryFolder parentFolder, IArchiveContext archiveContext)
		{
			SaveFolderExtension extension = (IsClass ? SaveFolderExtension.Object : SaveFolderExtension.Struct);
			int entryCount = 1 + _fieldValues.Values.Count + _propertyValues.Values.Count;
			SaveEntryFolder saveEntryFolder = archiveContext.CreateFolder(parentFolder, new FolderId(ObjectId, extension), entryCount);
			TaleWorlds.Library.BinaryWriter binaryWriter = BinaryWriterFactory.GetBinaryWriter();
			_typeDefinition.SaveId.WriteTo(binaryWriter);
			binaryWriter.WriteShort((short)_propertyValues.Count);
			binaryWriter.WriteShort((short)_childStructs.Count);
			saveEntryFolder.CreateEntry(new EntryId(-1, SaveEntryExtension.Basics)).FillFrom(binaryWriter);
			BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter);
			int num = 0;
			foreach (FieldSaveData value in _fieldValues.Values)
			{
				TaleWorlds.Library.BinaryWriter binaryWriter2 = BinaryWriterFactory.GetBinaryWriter();
				value.SaveTo(binaryWriter2);
				saveEntryFolder.CreateEntry(new EntryId(num, SaveEntryExtension.Field)).FillFrom(binaryWriter2);
				BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter2);
				num++;
			}
			int num2 = 0;
			foreach (PropertySaveData value2 in _propertyValues.Values)
			{
				TaleWorlds.Library.BinaryWriter binaryWriter3 = BinaryWriterFactory.GetBinaryWriter();
				value2.SaveTo(binaryWriter3);
				saveEntryFolder.CreateEntry(new EntryId(num2, SaveEntryExtension.Property)).FillFrom(binaryWriter3);
				BinaryWriterFactory.ReleaseBinaryWriter(binaryWriter3);
				num2++;
			}
			foreach (ObjectSaveData value3 in _childStructs.Values)
			{
				value3.SaveTo(saveEntryFolder, archiveContext);
			}
		}

		private void WriteHeader(TaleWorlds.Library.BinaryWriter writer)
		{
			writer.WriteShort((short)GetHeaderDataSize());
			_typeDefinition.SaveId.WriteTo(writer);
			writer.WriteShort((short)_propertyValues.Count);
			writer.WriteShort((short)_childStructs.Count);
		}

		private void WriteMemberEntry(TaleWorlds.Library.BinaryWriter writer, VariableSaveData data, int parentFolderId, int id, SaveEntryExtension extension)
		{
			writer.Write3ByteInt(parentFolderId);
			writer.Write3ByteInt(id);
			writer.WriteByte((byte)extension);
			writer.WriteShort((short)data.GetDataSize());
		}

		private int GetMemberEntrySize()
		{
			return 9;
		}

		internal static void GetChildObjectFrom(ISaveContext context, object target, MemberDefinition memberDefinition, List<object> collectedObjects)
		{
			Type memberType = memberDefinition.GetMemberType();
			if (memberType.IsClass || memberType.IsInterface)
			{
				if (memberType != typeof(string))
				{
					object value = memberDefinition.GetValue(target);
					if (value != null)
					{
						collectedObjects.Add(value);
					}
				}
				return;
			}
			TypeDefinition structDefinition = context.DefinitionContext.GetStructDefinition(memberType);
			if (structDefinition != null)
			{
				object value2 = memberDefinition.GetValue(target);
				for (int i = 0; i < structDefinition.MemberDefinitions.Count; i++)
				{
					MemberDefinition memberDefinition2 = structDefinition.MemberDefinitions[i];
					GetChildObjectFrom(context, value2, memberDefinition2, collectedObjects);
				}
			}
		}

		public IEnumerable<object> GetChildObjects()
		{
			List<object> list = new List<object>();
			GetChildObjects(Context, _typeDefinition, Target, list);
			return list;
		}

		public static void GetChildObjects(ISaveContext context, TypeDefinition typeDefinition, object target, List<object> collectedObjects)
		{
			if (typeDefinition.CollectObjectsMethod != null)
			{
				typeDefinition.CollectObjectsMethod(target, collectedObjects);
				return;
			}
			for (int i = 0; i < typeDefinition.MemberDefinitions.Count; i++)
			{
				MemberDefinition memberDefinition = typeDefinition.MemberDefinitions[i];
				GetChildObjectFrom(context, target, memberDefinition, collectedObjects);
			}
		}
	}
	internal class PropertySaveData : MemberSaveData
	{
		public PropertyDefinition PropertyDefinition { get; private set; }

		public MemberTypeId SaveId { get; private set; }

		public PropertySaveData(ObjectSaveData objectSaveData, PropertyDefinition propertyDefinition, MemberTypeId saveId)
			: base(objectSaveData)
		{
			PropertyDefinition = propertyDefinition;
			SaveId = saveId;
		}

		public override void Initialize(TypeDefinitionBase typeDefinition)
		{
			object value = PropertyDefinition.GetValue(base.ObjectSaveData.Target);
			InitializeData(SaveId, PropertyDefinition.PropertyInfo.PropertyType, typeDefinition, value);
		}

		public override void InitializeAsCustomStruct(int structId)
		{
			InitializeDataAsCustomStruct(SaveId, structId, base.TypeDefinition);
		}
	}
	public class SaveContext : ISaveContext
	{
		private struct SaveDataSizeRecord
		{
			public int HeaderSize;

			public int StringSize;

			public int ObjectSize;

			public int ContainerSize;
		}

		public struct SaveStatistics
		{
			private Dictionary<string, (int, int, int, long)> _typeStatistics;

			private Dictionary<string, (int, int, int, int, long)> _containerStatistics;

			public SaveStatistics(Dictionary<string, (int, int, int, long)> typeStatistics, Dictionary<string, (int, int, int, int, long)> containerStatistics)
			{
				_typeStatistics = typeStatistics;
				_containerStatistics = containerStatistics;
			}

			public (int, int, int, long) GetObjectCounts(string key)
			{
				if (_typeStatistics.ContainsKey(key))
				{
					return _typeStatistics[key];
				}
				return default((int, int, int, long));
			}

			public (int, int, int, int, long) GetContainerCounts(string key)
			{
				return _containerStatistics[key];
			}

			public long GetContainerSize(string key)
			{
				return _containerStatistics[key].Item5;
			}

			public List<string> GetTypeKeys()
			{
				return _typeStatistics.Keys.ToList();
			}

			public List<string> GetContainerKeys()
			{
				return _containerStatistics.Keys.ToList();
			}
		}

		private static SaveDataSizeRecord SizeRecord;

		private List<object> _childObjects;

		private Dictionary<object, int> _idsOfChildObjects;

		private List<object> _childContainers;

		private Dictionary<object, int> _idsOfChildContainers;

		private List<string> _strings;

		private Dictionary<string, int> _idsOfStrings;

		private List<object> _temporaryCollectedObjects;

		private ObjectSaveData[] _objectSaveDataList;

		private ContainerSaveData[] _containerSaveDataList;

		private object _locker;

		private static Dictionary<string, (int, int, int, long)> _typeStatistics;

		private static Dictionary<string, (int, int, int, int, long)> _containerStatistics;

		private Queue<object> _objectsToIterate;

		public object RootObject { get; private set; }

		public GameData SaveData { get; private set; }

		public DefinitionContext DefinitionContext { get; private set; }

		public static bool EnableSaveStatistics => false;

		public static SaveStatistics GetStatistics()
		{
			return new SaveStatistics(_typeStatistics, _containerStatistics);
		}

		public SaveContext(DefinitionContext definitionContext)
		{
			DefinitionContext = definitionContext;
			_childObjects = new List<object>(131072);
			_idsOfChildObjects = new Dictionary<object, int>(131072);
			_strings = new List<string>(131072);
			_idsOfStrings = new Dictionary<string, int>(131072);
			_childContainers = new List<object>(131072);
			_idsOfChildContainers = new Dictionary<object, int>(131072);
			_temporaryCollectedObjects = new List<object>(4096);
			_locker = new object();
		}

		private SaveDataSizeRecord CollectSaveDatas()
		{
			SaveDataSizeRecord record = default(SaveDataSizeRecord);
			record.HeaderSize = GetConfigEntrySize();
			record.StringSize = GetStringFolderSize();
			record.ObjectSize = 0;
			record.ContainerSize = 0;
			using (new PerformanceTestBlock("SaveContext::CollectSaveDataForObject::Objects"))
			{
				if (!EnableSaveStatistics)
				{
					TWParallel.ForWithoutRenderThread(0, _childObjects.Count, delegate(int startInclusive, int endExclusive)
					{
						for (int i = startInclusive; i < endExclusive; i++)
						{
							CollectSaveDataForObject(i, ref record);
						}
					});
				}
				else
				{
					for (int num = 0; num < _childObjects.Count; num++)
					{
						CollectSaveDataForObject(num, ref record);
					}
				}
			}
			using (new PerformanceTestBlock("SaveContext::CollectSaveDataForObject::Containers"))
			{
				if (!EnableSaveStatistics)
				{
					TWParallel.ForWithoutRenderThread(0, _childContainers.Count, delegate(int startInclusive, int endExclusive)
					{
						for (int i = startInclusive; i < endExclusive; i++)
						{
							CollectSaveDataForContainer(i, ref record);
						}
					});
				}
				else
				{
					for (int num2 = 0; num2 < _childContainers.Count; num2++)
					{
						CollectSaveDataForContainer(num2, ref record);
					}
				}
			}
			return record;
		}

		private void CollectObjects()
		{
			using (new PerformanceTestBlock("SaveContext::CollectObjects"))
			{
				_objectsToIterate = new Queue<object>(1024);
				_objectsToIterate.Enqueue(RootObject);
				while (_objectsToIterate.Count > 0)
				{
					object obj = _objectsToIterate.Dequeue();
					if (obj.GetType().IsContainer(out var containerType))
					{
						CollectContainerObjects(containerType, obj);
					}
					else
					{
						CollectObjects(obj);
					}
				}
			}
		}

		private void CollectContainerObjects(ContainerType containerType, object parent)
		{
			if (_idsOfChildContainers.ContainsKey(parent))
			{
				return;
			}
			int count = _childContainers.Count;
			_childContainers.Add(parent);
			_idsOfChildContainers.Add(parent, count);
			Type type = parent.GetType();
			ContainerDefinition containerDefinition = DefinitionContext.GetContainerDefinition(type);
			if (containerDefinition == null)
			{
				string message = "Cant find definition for " + type.FullName;
				TaleWorlds.Library.Debug.Print(message, 0, TaleWorlds.Library.Debug.DebugColor.Red);
				TaleWorlds.Library.Debug.FailedAssert(message, "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\SaveContext.cs", "CollectContainerObjects", 217);
			}
			ContainerSaveData.GetChildObjects(this, containerDefinition, containerType, parent, _temporaryCollectedObjects);
			for (int i = 0; i < _temporaryCollectedObjects.Count; i++)
			{
				object obj = _temporaryCollectedObjects[i];
				if (obj != null)
				{
					_objectsToIterate.Enqueue(obj);
				}
			}
			_temporaryCollectedObjects.Clear();
		}

		private void CollectObjects(object parent)
		{
			if (_idsOfChildObjects.ContainsKey(parent))
			{
				return;
			}
			int count = _childObjects.Count;
			_childObjects.Add(parent);
			_idsOfChildObjects.Add(parent, count);
			Type type = parent.GetType();
			TypeDefinition classDefinition = DefinitionContext.GetClassDefinition(type);
			if (classDefinition == null)
			{
				throw new Exception("Could not find type definition of type: " + type);
			}
			ObjectSaveData.GetChildObjects(this, classDefinition, parent, _temporaryCollectedObjects);
			for (int i = 0; i < _temporaryCollectedObjects.Count; i++)
			{
				object obj = _temporaryCollectedObjects[i];
				if (obj != null)
				{
					_objectsToIterate.Enqueue(obj);
				}
			}
			_temporaryCollectedObjects.Clear();
		}

		public int AddOrGetStringId(string text)
		{
			int num = -1;
			if (text == null)
			{
				num = -1;
			}
			else
			{
				lock (_locker)
				{
					if (_idsOfStrings.TryGetValue(text, out var value))
					{
						num = value;
					}
					else
					{
						num = _strings.Count;
						_idsOfStrings.Add(text, num);
						_strings.Add(text);
						int stringSizeWithOverhead = GetStringSizeWithOverhead(text);
						Interlocked.Add(ref SizeRecord.StringSize, stringSizeWithOverhead);
					}
				}
			}
			return num;
		}

		public int GetObjectId(object target)
		{
			if (!_idsOfChildObjects.TryGetValue(target, out var value))
			{
				TaleWorlds.Library.Debug.Print($"SAVE ERROR. Cant find {target} with type {target.GetType()}");
				TaleWorlds.Library.Debug.FailedAssert("SAVE ERROR. Cant find target object on save", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\SaveContext.cs", "GetObjectId", 305);
			}
			return value;
		}

		public int GetContainerId(object target)
		{
			return _idsOfChildContainers[target];
		}

		public int GetStringId(string target)
		{
			if (target == null)
			{
				return -1;
			}
			int num = -1;
			lock (_locker)
			{
				return _idsOfStrings[target];
			}
		}

		private static void SaveStringTo(TaleWorlds.Library.BinaryWriter stringWriter, int id, string text)
		{
			stringWriter.Write3ByteInt(0);
			stringWriter.Write3ByteInt(id);
			stringWriter.WriteByte(10);
			int stringSizeInBytes = GetStringSizeInBytes(text);
			stringWriter.WriteShort((short)stringSizeInBytes);
			stringWriter.WriteString(text);
		}

		public static int GetStringSizeInBytes(string text)
		{
			return 4 + Encoding.UTF8.GetByteCount(text);
		}

		private static int GetStringSizeWithOverhead(string text)
		{
			return GetStringSizeInBytes(text) + 9;
		}

		public bool Save(object target, MetaData metaData, out string errorMessage)
		{
			errorMessage = "";
			bool flag = false;
			if (EnableSaveStatistics)
			{
				_typeStatistics = new Dictionary<string, (int, int, int, long)>();
				_containerStatistics = new Dictionary<string, (int, int, int, int, long)>();
			}
			try
			{
				RootObject = target;
				using (new PerformanceTestBlock("SaveContext::Save"))
				{
					CollectObjects();
					_objectSaveDataList = new ObjectSaveData[_childObjects.Count];
					_containerSaveDataList = new ContainerSaveData[_childContainers.Count];
					SizeRecord = CollectSaveDatas();
					byte[][] objectData = WriteObjects();
					byte[][] containerData = WriteContainers();
					new List<int>();
					byte[] header = WriteHeaders(_objectSaveDataList, _containerSaveDataList, SizeRecord.HeaderSize, _strings.Count);
					byte[] strings = WriteAllStrings(_strings, SizeRecord.StringSize);
					SaveData = new GameData(header, strings, objectData, containerData);
				}
				return true;
			}
			catch (Exception ex)
			{
				errorMessage = "SaveContext Error\n";
				errorMessage += ex.Message;
				return false;
			}
		}

		private byte[][] WriteObjects()
		{
			byte[][] objectData = new byte[_childObjects.Count][];
			using (new PerformanceTestBlock("SaveContext::Saving Objects"))
			{
				if (!EnableSaveStatistics)
				{
					TWParallel.ForWithoutRenderThread(0, _childObjects.Count, delegate(int startInclusive, int endExclusive)
					{
						for (int i = startInclusive; i < endExclusive; i++)
						{
							SaveSingleObject(objectData, i);
						}
					});
				}
				else
				{
					for (int num = 0; num < _childObjects.Count; num++)
					{
						SaveSingleObject(objectData, num);
					}
				}
			}
			return objectData;
		}

		private byte[][] WriteContainers()
		{
			byte[][] containerData = new byte[_childContainers.Count][];
			using (new PerformanceTestBlock("SaveContext::Saving Containers"))
			{
				if (!EnableSaveStatistics)
				{
					TWParallel.ForWithoutRenderThread(0, _childContainers.Count, delegate(int startInclusive, int endExclusive)
					{
						for (int i = startInclusive; i < endExclusive; i++)
						{
							SaveSingleContainer(containerData, i);
						}
					});
				}
				else
				{
					for (int num = 0; num < _childContainers.Count; num++)
					{
						SaveSingleContainer(containerData, num);
					}
				}
			}
			return containerData;
		}

		private static byte[] WriteHeaders(ObjectSaveData[] objects, ContainerSaveData[] containers, int headerSize, int stringCount)
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter(SizeRecord.HeaderSize);
			binaryWriter.WriteInt(objects.Length + containers.Length);
			for (int i = 0; i < objects.Length; i++)
			{
				objects[i].SaveHeaderFolderTo(binaryWriter, i);
			}
			for (int j = 0; j < containers.Length; j++)
			{
				containers[j].SaveHeaderFolderTo(binaryWriter, objects.Length + j);
			}
			binaryWriter.WriteInt(objects.Length + containers.Length + 1);
			for (int k = 0; k < objects.Length; k++)
			{
				objects[k].SaveHeaderDataTo(binaryWriter, k);
			}
			for (int l = 0; l < containers.Length; l++)
			{
				containers[l].SaveHeaderDataTo(binaryWriter, objects.Length + l);
			}
			WriteConfigEntry(binaryWriter, objects.Length, stringCount, containers.Length);
			return binaryWriter.Data;
		}

		private static byte[] WriteAllStrings(List<string> strings, int stringSize)
		{
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter(stringSize);
			WriteStringsEntry(binaryWriter, strings.Count);
			for (int i = 0; i < strings.Count; i++)
			{
				string text = strings[i];
				SaveStringTo(binaryWriter, i, text);
			}
			return binaryWriter.Data;
		}

		private static void WriteConfigEntry(TaleWorlds.Library.BinaryWriter headerWriter, int objects, int strings, int containers)
		{
			headerWriter.Write3ByteInt(-1);
			headerWriter.Write3ByteInt(-1);
			headerWriter.WriteByte(7);
			headerWriter.WriteShort(12);
			headerWriter.WriteInt(objects);
			headerWriter.WriteInt(strings);
			headerWriter.WriteInt(containers);
		}

		private static void WriteStringsEntry(TaleWorlds.Library.BinaryWriter headerWriter, int strings)
		{
			headerWriter.WriteInt(1);
			headerWriter.Write3ByteInt(-1);
			headerWriter.Write3ByteInt(0);
			headerWriter.Write3ByteInt(-1);
			headerWriter.WriteByte(4);
			headerWriter.WriteInt(strings);
		}

		private static int GetConfigEntrySize()
		{
			return 29;
		}

		private static int GetStringFolderSize()
		{
			return 18;
		}

		private void CollectSaveDataForObject(int id, ref SaveDataSizeRecord headerSize)
		{
			object target = _childObjects[id];
			ObjectSaveData objectSaveData = new ObjectSaveData(this, id, target, isClass: true);
			objectSaveData.CollectStructs();
			objectSaveData.CollectMembers();
			objectSaveData.CollectStrings();
			_objectSaveDataList[id] = objectSaveData;
			Interlocked.Add(ref headerSize.HeaderSize, objectSaveData.GetHeaderSize());
			Interlocked.Add(ref headerSize.ObjectSize, objectSaveData.GetDataSize());
		}

		private void CollectSaveDataForContainer(int id, ref SaveDataSizeRecord headerSize)
		{
			object obj = _childContainers[id];
			obj.GetType().IsContainer(out var containerType);
			ContainerSaveData containerSaveData = new ContainerSaveData(this, id, obj, containerType);
			containerSaveData.CollectChildren();
			containerSaveData.CollectStructs();
			containerSaveData.CollectMembers();
			containerSaveData.CollectStrings();
			_containerSaveDataList[id] = containerSaveData;
			Interlocked.Add(ref headerSize.HeaderSize, containerSaveData.GetHeaderSize());
		}

		private void SaveSingleObject(byte[][] objectData, int id)
		{
			_ = _childObjects[id];
			ObjectSaveData objectSaveData = _objectSaveDataList[id];
			int dataSize = objectSaveData.GetDataSize();
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter(dataSize);
			int folderCount = objectSaveData.GetFolderCount();
			binaryWriter.WriteInt(folderCount);
			int folderId = 0;
			objectSaveData.SaveDataFolder(binaryWriter, -1, ref folderId);
			int entryCount = objectSaveData.GetEntryCount();
			binaryWriter.WriteInt(entryCount);
			folderId = 0;
			objectSaveData.SaveTo(binaryWriter, ref folderId);
			objectData[id] = binaryWriter.Data;
			if (EnableSaveStatistics)
			{
				string name = objectSaveData.Type.Name;
				if (_typeStatistics.TryGetValue(name, out var value))
				{
					_typeStatistics[name] = (value.Item1 + 1, value.Item2, value.Item3, value.Item4 + dataSize);
				}
				else
				{
					_typeStatistics[name] = (1, objectSaveData.FieldCount, objectSaveData.PropertyCount, dataSize);
				}
			}
		}

		private void SaveSingleContainer(byte[][] containerData, int id)
		{
			_ = _childContainers[id];
			ContainerSaveData containerSaveData = _containerSaveDataList[id];
			int dataSize = containerSaveData.GetDataSize();
			TaleWorlds.Library.BinaryWriter binaryWriter = new TaleWorlds.Library.BinaryWriter(dataSize);
			binaryWriter.WriteInt(containerSaveData.GetFolderCount());
			int folderId = 0;
			containerSaveData.SaveDataFolder(binaryWriter, ref folderId);
			int entryCount = containerSaveData.GetEntryCount();
			binaryWriter.WriteInt(entryCount);
			folderId = 0;
			containerSaveData.SaveTo(binaryWriter, ref folderId);
			containerData[id] = binaryWriter.Data;
			if (EnableSaveStatistics)
			{
				string containerName = GetContainerName(containerSaveData.Type);
				if (_containerStatistics.TryGetValue(containerName, out var value))
				{
					_containerStatistics[containerName] = (value.Item1 + 1, value.Item2 + containerSaveData.GetElementCount(), value.Item3, value.Item4, _containerStatistics[containerName].Item5 + dataSize);
				}
				else
				{
					_containerStatistics[containerName] = (1, containerSaveData.GetElementCount(), containerSaveData.ElementFieldCount, containerSaveData.ElementPropertyCount, dataSize);
				}
			}
		}

		private string GetContainerName(Type t)
		{
			string text = t.Name;
			Type[] genericArguments = t.GetGenericArguments();
			foreach (Type type in genericArguments)
			{
				text = ((!t.IsContainer()) ? (text + type.Name + ".") : (text + GetContainerName(type)));
			}
			return text.TrimEnd(new char[1] { '.' });
		}
	}
	public class SaveError
	{
		public string Message { get; private set; }

		internal SaveError(string message)
		{
			Message = message;
		}
	}
	public class SaveOutput
	{
		private Task<SaveResultWithMessage> _continuingTask;

		public GameData Data { get; private set; }

		public SaveResult Result { get; private set; }

		public SaveError[] Errors { get; private set; }

		public bool Successful => Result == SaveResult.Success;

		public bool IsContinuing
		{
			get
			{
				Task<SaveResultWithMessage> continuingTask = _continuingTask;
				if (continuingTask == null)
				{
					return false;
				}
				return !continuingTask.IsCompleted;
			}
		}

		private SaveOutput()
		{
		}

		internal static SaveOutput CreateSuccessful(GameData data)
		{
			return new SaveOutput
			{
				Data = data,
				Result = SaveResult.Success
			};
		}

		internal static SaveOutput CreateFailed(IEnumerable<SaveError> errors, SaveResult result)
		{
			return new SaveOutput
			{
				Result = result,
				Errors = errors.ToArray()
			};
		}

		internal static SaveOutput CreateContinuing(Task<SaveResultWithMessage> continuingTask)
		{
			SaveOutput saveOutput = new SaveOutput();
			saveOutput._continuingTask = continuingTask;
			saveOutput._continuingTask.ContinueWith(delegate(Task<SaveResultWithMessage> t)
			{
				saveOutput.Result = t.Result.SaveResult;
			});
			return saveOutput;
		}

		public void PrintStatus()
		{
			Task<SaveResultWithMessage> continuingTask = _continuingTask;
			if (continuingTask != null && continuingTask.IsCompleted)
			{
				Result = _continuingTask.Result.SaveResult;
				Errors = new SaveError[0];
			}
			if (Result == SaveResult.Success)
			{
				TaleWorlds.Library.Debug.Print("------Successfully saved------");
				return;
			}
			TaleWorlds.Library.Debug.Print("Couldn't save because of errors listed below.");
			for (int i = 0; i < Errors.Length; i++)
			{
				SaveError saveError = Errors[i];
				TaleWorlds.Library.Debug.Print("[" + i + "]" + saveError.Message);
				TaleWorlds.Library.Debug.FailedAssert("SAVE FAILED: [" + i + "]" + saveError.Message + "\n", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\SaveOutput.cs", "PrintStatus", 74);
			}
			TaleWorlds.Library.Debug.Print("--------------------");
		}
	}
	internal abstract class VariableSaveData
	{
		public ISaveContext Context { get; private set; }

		public SavedMemberType MemberType { get; private set; }

		public object Value { get; private set; }

		public MemberTypeId MemberSaveId { get; private set; }

		public TypeDefinitionBase TypeDefinition { get; private set; }

		protected VariableSaveData(ISaveContext context)
		{
			Context = context;
		}

		protected void InitializeDataAsNullObject(MemberTypeId memberSaveId)
		{
			MemberSaveId = memberSaveId;
			MemberType = SavedMemberType.Object;
			Value = -1;
		}

		protected void InitializeDataAsCustomStruct(MemberTypeId memberSaveId, int structId, TypeDefinitionBase typeDefinition)
		{
			MemberSaveId = memberSaveId;
			MemberType = SavedMemberType.CustomStruct;
			Value = structId;
			TypeDefinition = typeDefinition;
		}

		protected void InitializeData(MemberTypeId memberSaveId, Type memberType, TypeDefinitionBase definition, object data)
		{
			MemberSaveId = memberSaveId;
			TypeDefinition = definition;
			TypeDefinition typeDefinition = TypeDefinition as TypeDefinition;
			if (TypeDefinition is ContainerDefinition)
			{
				int num = -1;
				if (data != null)
				{
					num = Context.GetContainerId(data);
				}
				MemberType = SavedMemberType.Container;
				Value = num;
			}
			else if (typeof(string) == memberType)
			{
				MemberType = SavedMemberType.String;
				Value = data;
			}
			else if ((typeDefinition != null && typeDefinition.IsClassDefinition) || TypeDefinition is InterfaceDefinition || (TypeDefinition == null && memberType.IsInterface))
			{
				int num2 = -1;
				if (data != null)
				{
					num2 = Context.GetObjectId(data);
				}
				MemberType = SavedMemberType.Object;
				Value = num2;
			}
			else if (TypeDefinition is EnumDefinition)
			{
				MemberType = SavedMemberType.Enum;
				Value = data;
			}
			else if (TypeDefinition is BasicTypeDefinition)
			{
				MemberType = SavedMemberType.BasicType;
				Value = data;
			}
			else
			{
				MemberType = SavedMemberType.CustomStruct;
				Value = data;
			}
			if (TypeDefinition == null && !memberType.IsInterface)
			{
				string message = $"Cant find definition for: {memberType.Name}. Save id: {MemberSaveId}";
				TaleWorlds.Library.Debug.Print(message, 0, TaleWorlds.Library.Debug.DebugColor.Red);
				TaleWorlds.Library.Debug.FailedAssert(message, "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\VariableSaveData.cs", "InitializeData", 98);
			}
		}

		public void SaveTo(IWriter writer)
		{
			writer.WriteByte((byte)MemberType);
			writer.WriteByte(MemberSaveId.TypeLevel);
			writer.WriteShort(MemberSaveId.LocalSaveId);
			if (MemberType == SavedMemberType.Object)
			{
				writer.WriteInt((int)Value);
			}
			else if (MemberType == SavedMemberType.Container)
			{
				writer.WriteInt((int)Value);
			}
			else if (MemberType == SavedMemberType.String)
			{
				int stringId = Context.GetStringId((string)Value);
				writer.WriteInt(stringId);
			}
			else if (MemberType == SavedMemberType.Enum)
			{
				TypeDefinition.SaveId.WriteTo(writer);
				writer.WriteString(Value.ToString());
			}
			else if (MemberType == SavedMemberType.BasicType)
			{
				TypeDefinition.SaveId.WriteTo(writer);
				if (Context.DefinitionContext.TryGetTypeDefinition(TypeDefinition.SaveId) == null)
				{
					TaleWorlds.Library.Debug.FailedAssert("Basic type definition cant be found: " + TypeDefinition.SaveId.GetStringId(), "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Save\\VariableSaveData.cs", "SaveTo", 132);
				}
				((BasicTypeDefinition)TypeDefinition).Serializer.Serialize(writer, Value);
			}
			else if (MemberType == SavedMemberType.CustomStruct)
			{
				writer.WriteInt((int)Value);
			}
		}

		public int GetDataSize()
		{
			int num = 4;
			if (MemberType == SavedMemberType.Object || MemberType == SavedMemberType.Container || MemberType == SavedMemberType.String || MemberType == SavedMemberType.CustomStruct)
			{
				num += 4;
			}
			else if (MemberType == SavedMemberType.Enum)
			{
				num += TypeDefinition.SaveId.GetSizeInBytes() + SaveContext.GetStringSizeInBytes(Value.ToString());
			}
			else if (MemberType == SavedMemberType.BasicType)
			{
				num += TypeDefinition.SaveId.GetSizeInBytes();
				BasicTypeDefinition basicTypeDefinition = (BasicTypeDefinition)TypeDefinition;
				num += basicTypeDefinition.Serializer.GetSizeInBytes();
			}
			return num;
		}
	}
}
namespace TaleWorlds.SaveSystem.Resolvers
{
	public interface IConflictResolver
	{
		bool IsApplicable(ApplicationVersion version);

		Type GetNewType();

		MemberTypeId GetFieldMemberWithId(MemberTypeId memberTypeId);

		MemberTypeId GetPropertyMemberWithId(MemberTypeId memberTypeId);
	}
	public interface IEnumResolver
	{
		string ResolveObject(string originalObject);
	}
	public interface IObjectResolver
	{
		bool CheckIfRequiresAdvancedResolving(object originalObject);

		object ResolveObject(object originalObject);

		object AdvancedResolveObject(object originalObject, MetaData metaData, ObjectLoadData objectLoadData);
	}
}
namespace TaleWorlds.SaveSystem.Load
{
	public class ContainerHeaderLoadData
	{
		public int Id { get; private set; }

		public object Target { get; private set; }

		public LoadContext Context { get; private set; }

		public ContainerDefinition TypeDefinition { get; private set; }

		public SaveId SaveId { get; private set; }

		public int ElementCount { get; private set; }

		public ContainerType ContainerType { get; private set; }

		public ContainerHeaderLoadData(LoadContext context, int id)
		{
			Context = context;
			Id = id;
		}

		public bool GetObjectTypeDefinition()
		{
			TypeDefinition = Context.DefinitionContext.TryGetTypeDefinition(SaveId) as ContainerDefinition;
			return TypeDefinition != null;
		}

		public void CreateObject()
		{
			Type type = TypeDefinition.Type;
			if (ContainerType == ContainerType.Array)
			{
				Target = Activator.CreateInstance(type, ElementCount);
			}
			else if (ContainerType == ContainerType.List)
			{
				Target = Activator.CreateInstance(typeof(MBList<>).MakeGenericType(type.GetGenericArguments()));
			}
			else
			{
				Target = Activator.CreateInstance(type);
			}
		}

		public void InitialieReaders(SaveEntryFolder saveEntryFolder)
		{
			TaleWorlds.Library.BinaryReader binaryReader = saveEntryFolder.GetEntry(new EntryId(-1, SaveEntryExtension.Object)).GetBinaryReader();
			SaveId = SaveId.ReadSaveIdFrom(binaryReader);
			ContainerType = (ContainerType)binaryReader.ReadByte();
			ElementCount = binaryReader.ReadInt();
		}
	}
	internal class ContainerLoadData
	{
		private SaveId _saveId;

		private int _elementCount;

		private ContainerType _containerType;

		private ElementLoadData[] _keys;

		private ElementLoadData[] _values;

		private Dictionary<int, ObjectLoadData> _childStructs;

		public int Id => ContainerHeaderLoadData.Id;

		public object Target => ContainerHeaderLoadData.Target;

		public LoadContext Context => ContainerHeaderLoadData.Context;

		public ContainerDefinition TypeDefinition => ContainerHeaderLoadData.TypeDefinition;

		public ContainerHeaderLoadData ContainerHeaderLoadData { get; private set; }

		public ContainerLoadData(ContainerHeaderLoadData headerLoadData)
		{
			ContainerHeaderLoadData = headerLoadData;
			_childStructs = new Dictionary<int, ObjectLoadData>();
			_saveId = headerLoadData.SaveId;
			_containerType = headerLoadData.ContainerType;
			_elementCount = headerLoadData.ElementCount;
			_keys = new ElementLoadData[_elementCount];
			_values = new ElementLoadData[_elementCount];
		}

		private FolderId[] GetChildStructNames(SaveEntryFolder saveEntryFolder)
		{
			List<FolderId> list = new List<FolderId>();
			foreach (SaveEntryFolder childFolder in saveEntryFolder.ChildFolders)
			{
				if (childFolder.FolderId.Extension == SaveFolderExtension.Struct && !list.Contains(childFolder.FolderId))
				{
					list.Add(childFolder.FolderId);
				}
			}
			return list.ToArray();
		}

		public void InitializeReaders(SaveEntryFolder saveEntryFolder)
		{
			FolderId[] childStructNames = GetChildStructNames(saveEntryFolder);
			foreach (FolderId folderId in childStructNames)
			{
				int localId = folderId.LocalId;
				ObjectLoadData value = new ObjectLoadData(Context, localId);
				_childStructs.Add(localId, value);
			}
			for (int j = 0; j < _elementCount; j++)
			{
				TaleWorlds.Library.BinaryReader binaryReader = saveEntryFolder.GetEntry(new EntryId(j, SaveEntryExtension.Value)).GetBinaryReader();
				ElementLoadData elementLoadData = new ElementLoadData(this, binaryReader);
				_values[j] = elementLoadData;
				if (_containerType == ContainerType.Dictionary)
				{
					TaleWorlds.Library.BinaryReader binaryReader2 = saveEntryFolder.GetEntry(new EntryId(j, SaveEntryExtension.Key)).GetBinaryReader();
					ElementLoadData elementLoadData2 = new ElementLoadData(this, binaryReader2);
					_keys[j] = elementLoadData2;
				}
			}
			foreach (KeyValuePair<int, ObjectLoadData> childStruct in _childStructs)
			{
				int key = childStruct.Key;
				ObjectLoadData value2 = childStruct.Value;
				SaveEntryFolder childFolder = saveEntryFolder.GetChildFolder(new FolderId(key, SaveFolderExtension.Struct));
				value2.InitializeReaders(childFolder);
			}
		}

		public void FillCreatedObject()
		{
			foreach (ObjectLoadData value in _childStructs.Values)
			{
				value.CreateStruct();
			}
		}

		public void Read()
		{
			for (int i = 0; i < _elementCount; i++)
			{
				_values[i].Read();
				if (_containerType == ContainerType.Dictionary)
				{
					_keys[i].Read();
				}
			}
			foreach (ObjectLoadData value in _childStructs.Values)
			{
				value.Read();
			}
		}

		private static Assembly GetAssemblyByName(string name)
		{
			return AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault((Assembly assembly) => assembly.GetName().FullName == name);
		}

		public void FillObject()
		{
			foreach (ObjectLoadData value6 in _childStructs.Values)
			{
				value6.FillObject();
			}
			for (int i = 0; i < _elementCount; i++)
			{
				if (_containerType == ContainerType.List || _containerType == ContainerType.CustomList || _containerType == ContainerType.CustomReadOnlyList)
				{
					IList obj = (IList)Target;
					ElementLoadData elementLoadData = _values[i];
					if (elementLoadData.SavedMemberType == SavedMemberType.CustomStruct)
					{
						int key = (int)elementLoadData.Data;
						object obj2 = null;
						obj2 = ((!_childStructs.TryGetValue(key, out var value)) ? GetDefaultObject(_saveId, Context) : value.Target);
						elementLoadData.SetCustomStructData(obj2);
					}
					object dataToUse = elementLoadData.GetDataToUse();
					obj?.Add(dataToUse);
				}
				else if (_containerType == ContainerType.Dictionary)
				{
					IDictionary dictionary = (IDictionary)Target;
					ElementLoadData elementLoadData2 = _keys[i];
					ElementLoadData elementLoadData3 = _values[i];
					if (elementLoadData2.SavedMemberType == SavedMemberType.CustomStruct)
					{
						int key2 = (int)elementLoadData2.Data;
						object obj3 = null;
						obj3 = ((!_childStructs.TryGetValue(key2, out var value2)) ? GetDefaultObject(_saveId, Context) : value2.Target);
						elementLoadData2.SetCustomStructData(obj3);
					}
					if (elementLoadData3.SavedMemberType == SavedMemberType.CustomStruct)
					{
						int key3 = (int)elementLoadData3.Data;
						object obj4 = null;
						obj4 = ((!_childStructs.TryGetValue(key3, out var value3)) ? GetDefaultObject(_saveId, Context, getValueId: true) : value3.Target);
						elementLoadData3.SetCustomStructData(obj4);
					}
					object dataToUse2 = elementLoadData2.GetDataToUse();
					object dataToUse3 = elementLoadData3.GetDataToUse();
					if (dictionary != null && dataToUse2 != null)
					{
						dictionary.Add(dataToUse2, dataToUse3);
					}
				}
				else if (_containerType == ContainerType.Array)
				{
					Array obj5 = (Array)Target;
					ElementLoadData elementLoadData4 = _values[i];
					if (elementLoadData4.SavedMemberType == SavedMemberType.CustomStruct)
					{
						int key4 = (int)elementLoadData4.Data;
						object obj6 = null;
						obj6 = ((!_childStructs.TryGetValue(key4, out var value4)) ? GetDefaultObject(_saveId, Context) : value4.Target);
						elementLoadData4.SetCustomStructData(obj6);
					}
					object dataToUse4 = elementLoadData4.GetDataToUse();
					obj5.SetValue(dataToUse4, i);
				}
				else if (_containerType == ContainerType.Queue)
				{
					ICollection collection = (ICollection)Target;
					ElementLoadData elementLoadData5 = _values[i];
					if (elementLoadData5.SavedMemberType == SavedMemberType.CustomStruct)
					{
						int key5 = (int)elementLoadData5.Data;
						object obj7 = null;
						obj7 = ((!_childStructs.TryGetValue(key5, out var value5)) ? GetDefaultObject(_saveId, Context) : value5.Target);
						elementLoadData5.SetCustomStructData(obj7);
					}
					object dataToUse5 = elementLoadData5.GetDataToUse();
					collection.GetType().GetMethod("Enqueue").Invoke(collection, new object[1] { dataToUse5 });
				}
			}
		}

		private static object GetDefaultObject(SaveId saveId, LoadContext context, bool getValueId = false)
		{
			ContainerSaveId containerSaveId = (ContainerSaveId)saveId;
			TypeDefinitionBase typeDefinitionBase = null;
			typeDefinitionBase = ((!getValueId) ? context.DefinitionContext.TryGetTypeDefinition(containerSaveId.KeyId) : context.DefinitionContext.TryGetTypeDefinition(containerSaveId.ValueId));
			return Activator.CreateInstance(((StructDefinition)typeDefinitionBase).Type);
		}
	}
	internal class ElementLoadData : VariableLoadData
	{
		public ContainerLoadData ContainerLoadData { get; private set; }

		internal ElementLoadData(ContainerLoadData containerLoadData, IReader reader)
			: base(containerLoadData.Context, reader)
		{
			ContainerLoadData = containerLoadData;
		}
	}
	internal class FieldLoadData : MemberLoadData
	{
		public FieldLoadData(ObjectLoadData objectLoadData, IReader reader)
			: base(objectLoadData, reader)
		{
		}

		public void FillObject()
		{
			FieldDefinition fieldDefinitionWithId;
			if (base.ObjectLoadData.TypeDefinition != null && (fieldDefinitionWithId = base.ObjectLoadData.TypeDefinition.GetFieldDefinitionWithId(GetMemberTypeId())) != null)
			{
				FieldInfo fieldInfo = fieldDefinitionWithId.FieldInfo;
				object target = base.ObjectLoadData.Target;
				object data = GetDataToUse();
				if (data == null || fieldInfo.FieldType.IsInstanceOfType(data) || LoadContext.TryConvertType(data.GetType(), fieldInfo.FieldType, ref data))
				{
					fieldInfo.SetValue(target, data);
				}
			}
		}

		private MemberTypeId GetMemberTypeId()
		{
			MemberTypeId memberTypeId = base.MemberSaveId;
			base.Context.DefinitionContext.GetConflictedFieldMemberTypeId(base.ObjectLoadData.TypeDefinition, ref memberTypeId);
			return memberTypeId;
		}
	}
	internal class LoadCallbackInitializator
	{
		private ObjectHeaderLoadData[] _objectHeaderLoadDatas;

		private int _objectCount;

		private LoadData _loadData;

		private Dictionary<int, ObjectLoadData> _objectLoadDatas;

		public LoadCallbackInitializator(LoadData loadData, ObjectHeaderLoadData[] objectHeaderLoadDatas, int objectCount)
		{
			_loadData = loadData;
			_objectHeaderLoadDatas = objectHeaderLoadDatas;
			_objectCount = objectCount;
			_objectLoadDatas = new Dictionary<int, ObjectLoadData>();
		}

		public void InitializeObjects()
		{
			using (new PerformanceTestBlock("LoadContext::Callbacks"))
			{
				for (int i = 0; i < _objectCount; i++)
				{
					ObjectHeaderLoadData objectHeaderLoadData = _objectHeaderLoadDatas[i];
					if (objectHeaderLoadData.Target == null)
					{
						continue;
					}
					IEnumerable<MethodInfo> enumerable = objectHeaderLoadData.TypeDefinition?.InitializationCallbacks;
					if (enumerable == null)
					{
						continue;
					}
					foreach (MethodInfo item in enumerable)
					{
						ParameterInfo[] parameters = item.GetParameters();
						if (parameters.Length > 1 && parameters[1].ParameterType == typeof(ObjectLoadData))
						{
							ObjectLoadData objectLoadData = GetObjectLoadData(objectHeaderLoadData, i);
							item.Invoke(objectHeaderLoadData.Target, new object[2] { _loadData.MetaData, objectLoadData });
						}
						else if (parameters.Length == 1)
						{
							item.Invoke(objectHeaderLoadData.Target, new object[1] { _loadData.MetaData });
						}
						else
						{
							item.Invoke(objectHeaderLoadData.Target, null);
						}
					}
				}
			}
			GC.Collect();
		}

		public void AfterInitializeObjects()
		{
			using (new PerformanceTestBlock("LoadContext::AfterCallbacks"))
			{
				for (int i = 0; i < _objectCount; i++)
				{
					ObjectHeaderLoadData objectHeaderLoadData = _objectHeaderLoadDatas[i];
					if (objectHeaderLoadData.Target == null)
					{
						continue;
					}
					IEnumerable<MethodInfo> enumerable = objectHeaderLoadData.TypeDefinition?.LateInitializationCallbacks;
					if (enumerable == null)
					{
						continue;
					}
					foreach (MethodInfo item in enumerable)
					{
						ParameterInfo[] parameters = item.GetParameters();
						if (parameters.Length > 1 && parameters[1].ParameterType == typeof(ObjectLoadData))
						{
							ObjectLoadData objectLoadData = GetObjectLoadData(objectHeaderLoadData, i);
							item.Invoke(objectHeaderLoadData.Target, new object[2] { _loadData.MetaData, objectLoadData });
						}
						else if (parameters.Length == 1)
						{
							item.Invoke(objectHeaderLoadData.Target, new object[1] { _loadData.MetaData });
						}
						else
						{
							item.Invoke(objectHeaderLoadData.Target, null);
						}
					}
				}
			}
			_objectLoadDatas.Clear();
			GC.Collect();
		}

		private ObjectLoadData GetObjectLoadData(ObjectHeaderLoadData objectHeaderLoadData, int i)
		{
			if (!_objectLoadDatas.TryGetValue(i, out var value))
			{
				value = LoadContext.CreateLoadData(_loadData, i, objectHeaderLoadData);
				_objectLoadDatas[i] = value;
			}
			return value;
		}
	}
	public class LoadContext
	{
		private int _objectCount;

		private int _stringCount;

		private int _containerCount;

		private ObjectHeaderLoadData[] _objectHeaderLoadDatas;

		private ContainerHeaderLoadData[] _containerHeaderLoadDatas;

		private string[] _strings;

		public static bool EnableLoadStatistics => false;

		public object RootObject { get; private set; }

		public DefinitionContext DefinitionContext { get; private set; }

		public ISaveDriver Driver { get; private set; }

		public LoadContext(DefinitionContext definitionContext, ISaveDriver driver)
		{
			DefinitionContext = definitionContext;
			_objectHeaderLoadDatas = null;
			_containerHeaderLoadDatas = null;
			_strings = null;
			Driver = driver;
		}

		internal static ObjectLoadData CreateLoadData(LoadData loadData, int i, ObjectHeaderLoadData header)
		{
			ArchiveDeserializer archiveDeserializer = new ArchiveDeserializer();
			archiveDeserializer.LoadFrom(loadData.GameData.ObjectData[i]);
			SaveEntryFolder rootFolder = archiveDeserializer.RootFolder;
			ObjectLoadData objectLoadData = new ObjectLoadData(header);
			SaveEntryFolder childFolder = rootFolder.GetChildFolder(new FolderId(i, SaveFolderExtension.Object));
			objectLoadData.InitializeReaders(childFolder);
			objectLoadData.FillCreatedObject();
			objectLoadData.Read();
			objectLoadData.FillObject();
			return objectLoadData;
		}

		public bool Load(LoadData loadData, bool loadAsLateInitialize)
		{
			bool flag = false;
			try
			{
				using (new PerformanceTestBlock("LoadContext::Load Headers"))
				{
					using (new PerformanceTestBlock("LoadContext::Load And Create Header"))
					{
						ArchiveDeserializer archiveDeserializer = new ArchiveDeserializer();
						archiveDeserializer.LoadFrom(loadData.GameData.Header);
						SaveEntryFolder headerRootFolder = archiveDeserializer.RootFolder;
						TaleWorlds.Library.BinaryReader binaryReader = headerRootFolder.GetEntry(new EntryId(-1, SaveEntryExtension.Config)).GetBinaryReader();
						_objectCount = binaryReader.ReadInt();
						_stringCount = binaryReader.ReadInt();
						_containerCount = binaryReader.ReadInt();
						_objectHeaderLoadDatas = new ObjectHeaderLoadData[_objectCount];
						_containerHeaderLoadDatas = new ContainerHeaderLoadData[_containerCount];
						_strings = new string[_stringCount];
						if (EnableLoadStatistics)
						{
							for (int i = 0; i < _objectCount; i++)
							{
								ObjectHeaderLoadData objectHeaderLoadData = new ObjectHeaderLoadData(this, i);
								SaveEntryFolder childFolder = headerRootFolder.GetChildFolder(new FolderId(i, SaveFolderExtension.Object));
								objectHeaderLoadData.InitialieReaders(childFolder);
								_objectHeaderLoadDatas[i] = objectHeaderLoadData;
							}
							for (int j = 0; j < _containerCount; j++)
							{
								ContainerHeaderLoadData containerHeaderLoadData = new ContainerHeaderLoadData(this, j);
								SaveEntryFolder childFolder2 = headerRootFolder.GetChildFolder(new FolderId(j, SaveFolderExtension.Container));
								containerHeaderLoadData.InitialieReaders(childFolder2);
								_containerHeaderLoadDatas[j] = containerHeaderLoadData;
							}
						}
						else
						{
							TWParallel.ForWithoutRenderThread(0, _objectCount, delegate(int startInclusive, int endExclusive)
							{
								for (int k = startInclusive; k < endExclusive; k++)
								{
									ObjectHeaderLoadData objectHeaderLoadData5 = new ObjectHeaderLoadData(this, k);
									SaveEntryFolder childFolder4 = headerRootFolder.GetChildFolder(new FolderId(k, SaveFolderExtension.Object));
									objectHeaderLoadData5.InitialieReaders(childFolder4);
									_objectHeaderLoadDatas[k] = objectHeaderLoadData5;
								}
							});
							TWParallel.ForWithoutRenderThread(0, _containerCount, delegate(int startInclusive, int endExclusive)
							{
								for (int k = startInclusive; k < endExclusive; k++)
								{
									ContainerHeaderLoadData containerHeaderLoadData3 = new ContainerHeaderLoadData(this, k);
									SaveEntryFolder childFolder4 = headerRootFolder.GetChildFolder(new FolderId(k, SaveFolderExtension.Container));
									containerHeaderLoadData3.InitialieReaders(childFolder4);
									_containerHeaderLoadDatas[k] = containerHeaderLoadData3;
								}
							});
						}
					}
					using (new PerformanceTestBlock("LoadContext::Create Objects"))
					{
						ObjectHeaderLoadData[] objectHeaderLoadDatas = _objectHeaderLoadDatas;
						foreach (ObjectHeaderLoadData objectHeaderLoadData2 in objectHeaderLoadDatas)
						{
							objectHeaderLoadData2.CreateObject();
							if (objectHeaderLoadData2.Id == 0)
							{
								RootObject = objectHeaderLoadData2.Target;
							}
						}
						ContainerHeaderLoadData[] containerHeaderLoadDatas = _containerHeaderLoadDatas;
						foreach (ContainerHeaderLoadData containerHeaderLoadData2 in containerHeaderLoadDatas)
						{
							if (containerHeaderLoadData2.GetObjectTypeDefinition())
							{
								containerHeaderLoadData2.CreateObject();
							}
						}
					}
				}
				GC.Collect();
				using (new PerformanceTestBlock("LoadContext::Load Strings"))
				{
					ArchiveDeserializer archiveDeserializer2 = new ArchiveDeserializer();
					archiveDeserializer2.LoadFrom(loadData.GameData.Strings);
					for (int num2 = 0; num2 < _stringCount; num2++)
					{
						string text = LoadString(archiveDeserializer2, num2);
						_strings[num2] = text;
					}
				}
				GC.Collect();
				using (new PerformanceTestBlock("LoadContext::Resolve Objects"))
				{
					for (int num3 = 0; num3 < _objectHeaderLoadDatas.Length; num3++)
					{
						ObjectHeaderLoadData objectHeaderLoadData3 = _objectHeaderLoadDatas[num3];
						TypeDefinition typeDefinition = objectHeaderLoadData3.TypeDefinition;
						if (typeDefinition != null)
						{
							object loadedObject = objectHeaderLoadData3.LoadedObject;
							if (typeDefinition.CheckIfRequiresAdvancedResolving(loadedObject))
							{
								ObjectLoadData objectLoadData = CreateLoadData(loadData, num3, objectHeaderLoadData3);
								objectHeaderLoadData3.AdvancedResolveObject(loadData.MetaData, objectLoadData);
							}
							else
							{
								objectHeaderLoadData3.ResolveObject();
							}
						}
					}
				}
				GC.Collect();
				using (new PerformanceTestBlock("LoadContext::Load Object Datas"))
				{
					if (EnableLoadStatistics)
					{
						for (int num4 = 0; num4 < _objectCount; num4++)
						{
							ObjectHeaderLoadData objectHeaderLoadData4 = _objectHeaderLoadDatas[num4];
							if (objectHeaderLoadData4.Target == objectHeaderLoadData4.LoadedObject)
							{
								CreateLoadData(loadData, num4, objectHeaderLoadData4);
							}
						}
					}
					else
					{
						TWParallel.ForWithoutRenderThread(0, _objectCount, delegate(int startInclusive, int endExclusive)
						{
							for (int k = startInclusive; k < endExclusive; k++)
							{
								ObjectHeaderLoadData objectHeaderLoadData5 = _objectHeaderLoadDatas[k];
								if (objectHeaderLoadData5.Target == objectHeaderLoadData5.LoadedObject)
								{
									CreateLoadData(loadData, k, objectHeaderLoadData5);
								}
							}
						});
					}
				}
				using (new PerformanceTestBlock("LoadContext::Load Container Datas"))
				{
					if (EnableLoadStatistics)
					{
						for (int num5 = 0; num5 < _containerCount; num5++)
						{
							byte[] binaryArchive = loadData.GameData.ContainerData[num5];
							ArchiveDeserializer archiveDeserializer3 = new ArchiveDeserializer();
							archiveDeserializer3.LoadFrom(binaryArchive);
							SaveEntryFolder rootFolder = archiveDeserializer3.RootFolder;
							ContainerLoadData containerLoadData = new ContainerLoadData(_containerHeaderLoadDatas[num5]);
							SaveEntryFolder childFolder3 = rootFolder.GetChildFolder(new FolderId(num5, SaveFolderExtension.Container));
							containerLoadData.InitializeReaders(childFolder3);
							containerLoadData.FillCreatedObject();
							containerLoadData.Read();
							containerLoadData.FillObject();
						}
					}
					else
					{
						TWParallel.ForWithoutRenderThread(0, _containerCount, delegate(int startInclusive, int endExclusive)
						{
							for (int k = startInclusive; k < endExclusive; k++)
							{
								byte[] binaryArchive2 = loadData.GameData.ContainerData[k];
								ArchiveDeserializer archiveDeserializer4 = new ArchiveDeserializer();
								archiveDeserializer4.LoadFrom(binaryArchive2);
								SaveEntryFolder rootFolder2 = archiveDeserializer4.RootFolder;
								ContainerLoadData containerLoadData2 = new ContainerLoadData(_containerHeaderLoadDatas[k]);
								SaveEntryFolder childFolder4 = rootFolder2.GetChildFolder(new FolderId(k, SaveFolderExtension.Container));
								containerLoadData2.InitializeReaders(childFolder4);
								containerLoadData2.FillCreatedObject();
								containerLoadData2.Read();
								containerLoadData2.FillObject();
							}
						});
					}
				}
				GC.Collect();
				if (!loadAsLateInitialize)
				{
					LoadCallbackInitializator loadCallbackInitializator = CreateLoadCallbackInitializator(loadData);
					loadCallbackInitializator.InitializeObjects();
					loadCallbackInitializator.AfterInitializeObjects();
				}
				return true;
			}
			catch (Exception ex)
			{
				TaleWorlds.Library.Debug.Print(ex.Message);
				return false;
			}
		}

		internal LoadCallbackInitializator CreateLoadCallbackInitializator(LoadData loadData)
		{
			return new LoadCallbackInitializator(loadData, _objectHeaderLoadDatas, _objectCount);
		}

		private static string LoadString(ArchiveDeserializer saveArchive, int id)
		{
			return saveArchive.RootFolder.GetChildFolder(new FolderId(-1, SaveFolderExtension.Strings)).GetEntry(new EntryId(id, SaveEntryExtension.Txt)).GetBinaryReader()
				.ReadString();
		}

		public static bool TryConvertType(Type sourceType, Type targetType, ref object data)
		{
			if (isNum(sourceType) && isNum(targetType))
			{
				try
				{
					data = Convert.ChangeType(data, targetType);
					return true;
				}
				catch
				{
					return false;
				}
			}
			if (isNum(sourceType) && targetType == typeof(string))
			{
				if (isInt(sourceType))
				{
					data = Convert.ToInt64(data).ToString();
				}
				else if (isFloat(sourceType))
				{
					data = Convert.ToDouble(data).ToString(CultureInfo.InvariantCulture);
				}
				return true;
			}
			if (sourceType.IsGenericType && sourceType.GetGenericTypeDefinition() == typeof(List<>) && targetType.IsGenericType)
			{
				_ = targetType.GetGenericTypeDefinition() == typeof(MBList<>);
			}
			return false;
			static bool isFloat(Type type)
			{
				if (!(type == typeof(double)))
				{
					return type == typeof(float);
				}
				return true;
			}
			static bool isInt(Type type)
			{
				if (!(type == typeof(long)) && !(type == typeof(int)) && !(type == typeof(short)) && !(type == typeof(ulong)) && !(type == typeof(uint)))
				{
					return type == typeof(ushort);
				}
				return true;
			}
			static bool isNum(Type type)
			{
				if (!isInt(type))
				{
					return isFloat(type);
				}
				return true;
			}
		}

		public ObjectHeaderLoadData GetObjectWithId(int id)
		{
			ObjectHeaderLoadData result = null;
			if (id != -1)
			{
				result = _objectHeaderLoadDatas[id];
			}
			return result;
		}

		public ContainerHeaderLoadData GetContainerWithId(int id)
		{
			ContainerHeaderLoadData result = null;
			if (id != -1)
			{
				result = _containerHeaderLoadDatas[id];
			}
			return result;
		}

		public string GetStringWithId(int id)
		{
			string result = null;
			if (id != -1)
			{
				result = _strings[id];
			}
			return result;
		}
	}
	public class LoadError
	{
		public string Message { get; private set; }

		internal LoadError(string message)
		{
			Message = message;
		}
	}
	public class LoadResult
	{
		private LoadCallbackInitializator _loadCallbackInitializator;

		public object Root { get; private set; }

		public bool Successful { get; private set; }

		public LoadError[] Errors { get; private set; }

		public MetaData MetaData { get; private set; }

		private LoadResult()
		{
		}

		internal static LoadResult CreateSuccessful(object root, MetaData metaData, LoadCallbackInitializator loadCallbackInitializator)
		{
			return new LoadResult
			{
				Root = root,
				Successful = true,
				MetaData = metaData,
				_loadCallbackInitializator = loadCallbackInitializator
			};
		}

		internal static LoadResult CreateFailed(IEnumerable<LoadError> errors)
		{
			return new LoadResult
			{
				Successful = false,
				Errors = errors.ToArray()
			};
		}

		public void InitializeObjects()
		{
			_loadCallbackInitializator.InitializeObjects();
		}

		public void AfterInitializeObjects()
		{
			_loadCallbackInitializator.AfterInitializeObjects();
		}
	}
	internal abstract class MemberLoadData : VariableLoadData
	{
		public ObjectLoadData ObjectLoadData { get; private set; }

		protected MemberLoadData(ObjectLoadData objectLoadData, IReader reader)
			: base(objectLoadData.Context, reader)
		{
			ObjectLoadData = objectLoadData;
		}
	}
	public class ObjectHeaderLoadData
	{
		public int Id { get; private set; }

		public object LoadedObject { get; private set; }

		public object Target { get; private set; }

		public short PropertyCount { get; private set; }

		public short ChildStructCount { get; private set; }

		public TypeDefinition TypeDefinition { get; private set; }

		public LoadContext Context { get; private set; }

		public SaveId SaveId { get; private set; }

		public ObjectHeaderLoadData(LoadContext context, int id)
		{
			Context = context;
			Id = id;
		}

		public void InitialieReaders(SaveEntryFolder saveEntryFolder)
		{
			TaleWorlds.Library.BinaryReader binaryReader = saveEntryFolder.GetEntry(new EntryId(-1, SaveEntryExtension.Basics)).GetBinaryReader();
			SaveId = SaveId.ReadSaveIdFrom(binaryReader);
			PropertyCount = binaryReader.ReadShort();
			ChildStructCount = binaryReader.ReadShort();
		}

		public void CreateObject()
		{
			TypeDefinition = Context.DefinitionContext.TryGetTypeDefinition(SaveId) as TypeDefinition;
			if (TypeDefinition != null)
			{
				Type type = TypeDefinition.Type;
				LoadedObject = FormatterServices.GetUninitializedObject(type);
				Target = LoadedObject;
			}
		}

		public void AdvancedResolveObject(MetaData metaData, ObjectLoadData objectLoadData)
		{
			Target = TypeDefinition.AdvancedResolveObject(LoadedObject, metaData, objectLoadData);
		}

		public void ResolveObject()
		{
			Target = TypeDefinition.ResolveObject(LoadedObject);
		}
	}
	public class ObjectLoadData
	{
		private short _propertyCount;

		private List<PropertyLoadData> _propertyValues;

		private List<FieldLoadData> _fieldValues;

		private List<MemberLoadData> _memberValues;

		private SaveId _saveId;

		private List<ObjectLoadData> _childStructs;

		private short _childStructCount;

		public int Id { get; private set; }

		public object Target { get; private set; }

		public LoadContext Context { get; private set; }

		public TypeDefinition TypeDefinition { get; private set; }

		public object GetDataBySaveId(int localSaveId)
		{
			return _memberValues.SingleOrDefault((MemberLoadData value) => value.MemberSaveId.LocalSaveId == localSaveId)?.GetDataToUse();
		}

		public object GetMemberValueBySaveId(int localSaveId)
		{
			return _memberValues.SingleOrDefault((MemberLoadData value) => value.MemberSaveId.LocalSaveId == localSaveId)?.GetDataToUse();
		}

		public object GetFieldValueBySaveId(int localSaveId)
		{
			return _fieldValues.SingleOrDefault((FieldLoadData value) => value.MemberSaveId.LocalSaveId == localSaveId)?.GetDataToUse();
		}

		public object GetPropertyValueBySaveId(int localSaveId)
		{
			return _propertyValues.SingleOrDefault((PropertyLoadData value) => value.MemberSaveId.LocalSaveId == localSaveId)?.GetDataToUse();
		}

		public bool HasMember(int localSaveId)
		{
			return _memberValues.Any((MemberLoadData x) => x.MemberSaveId.LocalSaveId == localSaveId);
		}

		public ObjectLoadData(LoadContext context, int id)
		{
			Context = context;
			Id = id;
			_propertyValues = new List<PropertyLoadData>();
			_fieldValues = new List<FieldLoadData>();
			_memberValues = new List<MemberLoadData>();
			_childStructs = new List<ObjectLoadData>();
		}

		public ObjectLoadData(ObjectHeaderLoadData headerLoadData)
		{
			Id = headerLoadData.Id;
			Target = headerLoadData.Target;
			Context = headerLoadData.Context;
			TypeDefinition = headerLoadData.TypeDefinition;
			_propertyValues = new List<PropertyLoadData>();
			_fieldValues = new List<FieldLoadData>();
			_memberValues = new List<MemberLoadData>();
			_childStructs = new List<ObjectLoadData>();
		}

		public void InitializeReaders(SaveEntryFolder saveEntryFolder)
		{
			TaleWorlds.Library.BinaryReader binaryReader = saveEntryFolder.GetEntry(new EntryId(-1, SaveEntryExtension.Basics)).GetBinaryReader();
			_saveId = SaveId.ReadSaveIdFrom(binaryReader);
			_propertyCount = binaryReader.ReadShort();
			_childStructCount = binaryReader.ReadShort();
			for (int i = 0; i < _childStructCount; i++)
			{
				ObjectLoadData item = new ObjectLoadData(Context, i);
				_childStructs.Add(item);
			}
			foreach (SaveEntry childEntry in saveEntryFolder.ChildEntries)
			{
				if (childEntry.Id.Extension == SaveEntryExtension.Property)
				{
					TaleWorlds.Library.BinaryReader binaryReader2 = childEntry.GetBinaryReader();
					PropertyLoadData item2 = new PropertyLoadData(this, binaryReader2);
					_propertyValues.Add(item2);
					_memberValues.Add(item2);
				}
				else if (childEntry.Id.Extension == SaveEntryExtension.Field)
				{
					TaleWorlds.Library.BinaryReader binaryReader3 = childEntry.GetBinaryReader();
					FieldLoadData item3 = new FieldLoadData(this, binaryReader3);
					_fieldValues.Add(item3);
					_memberValues.Add(item3);
				}
			}
			for (int j = 0; j < _childStructCount; j++)
			{
				ObjectLoadData objectLoadData = _childStructs[j];
				SaveEntryFolder childFolder = saveEntryFolder.GetChildFolder(new FolderId(j, SaveFolderExtension.Struct));
				objectLoadData.InitializeReaders(childFolder);
			}
		}

		public void CreateStruct()
		{
			TypeDefinition = Context.DefinitionContext.TryGetTypeDefinition(_saveId) as TypeDefinition;
			if (TypeDefinition != null)
			{
				Type type = TypeDefinition.Type;
				Target = FormatterServices.GetUninitializedObject(type);
			}
			foreach (ObjectLoadData childStruct in _childStructs)
			{
				childStruct.CreateStruct();
			}
		}

		public void FillCreatedObject()
		{
			foreach (ObjectLoadData childStruct in _childStructs)
			{
				childStruct.CreateStruct();
			}
		}

		public void Read()
		{
			foreach (ObjectLoadData childStruct in _childStructs)
			{
				childStruct.Read();
			}
			foreach (MemberLoadData memberValue in _memberValues)
			{
				memberValue.Read();
				if (memberValue.SavedMemberType == SavedMemberType.CustomStruct)
				{
					int index = (int)memberValue.Data;
					object target = _childStructs[index].Target;
					memberValue.SetCustomStructData(target);
				}
			}
		}

		public void FillObject()
		{
			foreach (ObjectLoadData childStruct in _childStructs)
			{
				childStruct.FillObject();
			}
			foreach (FieldLoadData fieldValue in _fieldValues)
			{
				fieldValue.FillObject();
			}
			foreach (PropertyLoadData propertyValue in _propertyValues)
			{
				propertyValue.FillObject();
			}
		}
	}
	internal class PropertyLoadData : MemberLoadData
	{
		public PropertyLoadData(ObjectLoadData objectLoadData, IReader reader)
			: base(objectLoadData, reader)
		{
		}

		public void FillObject()
		{
			PropertyDefinition propertyDefinitionWithId;
			if (base.ObjectLoadData.TypeDefinition != null && (propertyDefinitionWithId = base.ObjectLoadData.TypeDefinition.GetPropertyDefinitionWithId(GetMemberTypeId())) != null)
			{
				MethodInfo setMethod = propertyDefinitionWithId.SetMethod;
				object target = base.ObjectLoadData.Target;
				object data = GetDataToUse();
				if (data == null || propertyDefinitionWithId.PropertyInfo.PropertyType.IsInstanceOfType(data) || LoadContext.TryConvertType(data.GetType(), propertyDefinitionWithId.PropertyInfo.PropertyType, ref data))
				{
					setMethod.Invoke(target, new object[1] { data });
				}
			}
		}

		private MemberTypeId GetMemberTypeId()
		{
			MemberTypeId memberTypeId = base.MemberSaveId;
			base.Context.DefinitionContext.GetConflictedPropertyMemberTypeId(base.ObjectLoadData.TypeDefinition, ref memberTypeId);
			return memberTypeId;
		}
	}
	internal abstract class VariableLoadData
	{
		private IReader _reader;

		private TypeDefinitionBase _typeDefinition;

		private SaveId _saveId;

		private object _customStructObject;

		public LoadContext Context { get; private set; }

		public MemberTypeId MemberSaveId { get; private set; }

		public SavedMemberType SavedMemberType { get; private set; }

		public object Data { get; private set; }

		protected VariableLoadData(LoadContext context, IReader reader)
		{
			Context = context;
			_reader = reader;
		}

		public void Read()
		{
			SavedMemberType = (SavedMemberType)_reader.ReadByte();
			MemberSaveId = new MemberTypeId
			{
				TypeLevel = _reader.ReadByte(),
				LocalSaveId = _reader.ReadShort()
			};
			if (SavedMemberType == SavedMemberType.Object)
			{
				Data = _reader.ReadInt();
			}
			else if (SavedMemberType == SavedMemberType.Container)
			{
				Data = _reader.ReadInt();
			}
			else if (SavedMemberType == SavedMemberType.String)
			{
				Data = _reader.ReadInt();
			}
			else if (SavedMemberType == SavedMemberType.Enum)
			{
				_saveId = SaveId.ReadSaveIdFrom(_reader);
				_typeDefinition = Context.DefinitionContext.TryGetTypeDefinition(_saveId);
				string text = _reader.ReadString();
				EnumDefinition enumDefinition = (EnumDefinition)_typeDefinition;
				if (enumDefinition?.Resolver != null)
				{
					Data = enumDefinition.Resolver.ResolveObject(text);
				}
				else
				{
					Data = text;
				}
			}
			else if (SavedMemberType == SavedMemberType.BasicType)
			{
				_saveId = SaveId.ReadSaveIdFrom(_reader);
				_typeDefinition = Context.DefinitionContext.TryGetTypeDefinition(_saveId);
				BasicTypeDefinition basicTypeDefinition = (BasicTypeDefinition)_typeDefinition;
				Data = basicTypeDefinition.Serializer.Deserialize(_reader);
			}
			else if (SavedMemberType == SavedMemberType.CustomStruct)
			{
				Data = _reader.ReadInt();
			}
		}

		public void SetCustomStructData(object customStructObject)
		{
			_customStructObject = customStructObject;
		}

		public object GetDataToUse()
		{
			object result = null;
			if (SavedMemberType == SavedMemberType.Object)
			{
				ObjectHeaderLoadData objectWithId = Context.GetObjectWithId((int)Data);
				if (objectWithId != null)
				{
					result = objectWithId.Target;
				}
			}
			else if (SavedMemberType == SavedMemberType.Container)
			{
				ContainerHeaderLoadData containerWithId = Context.GetContainerWithId((int)Data);
				if (containerWithId != null)
				{
					result = containerWithId.Target;
				}
			}
			else if (SavedMemberType == SavedMemberType.String)
			{
				int id = (int)Data;
				result = Context.GetStringWithId(id);
			}
			else if (SavedMemberType == SavedMemberType.Enum)
			{
				if (_typeDefinition == null)
				{
					result = (string)Data;
				}
				else
				{
					EnumDefinition enumDefinition = (EnumDefinition)_typeDefinition;
					Type type = _typeDefinition.Type;
					if (Enum.IsDefined(type, Data) || enumDefinition.HasFlags)
					{
						result = Enum.Parse(type, (string)Data);
					}
				}
			}
			else if (SavedMemberType == SavedMemberType.BasicType)
			{
				result = Data;
			}
			else if (SavedMemberType == SavedMemberType.CustomStruct)
			{
				result = _customStructObject;
			}
			return result;
		}
	}
}
namespace TaleWorlds.SaveSystem.Definition
{
	internal class BasicTypeDefinition : TypeDefinitionBase
	{
		public IBasicTypeSerializer Serializer { get; private set; }

		public BasicTypeDefinition(Type type, int saveId, IBasicTypeSerializer serializer)
			: base(type, new TypeSaveId(saveId))
		{
			Serializer = serializer;
		}
	}
	public interface IBasicTypeSerializer
	{
		void Serialize(IWriter writer, object value);

		object Deserialize(IReader reader);

		int GetSizeInBytes();
	}
	internal class IntBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteInt((int)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadInt();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 4;
		}
	}
	internal class UintBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteUInt((uint)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadUInt();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 4;
		}
	}
	internal class ShortBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteShort((short)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadShort();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 2;
		}
	}
	internal class UshortBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteUShort((ushort)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadUShort();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 2;
		}
	}
	internal class ByteBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteByte((byte)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadByte();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 1;
		}
	}
	internal class SbyteBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteSByte((sbyte)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadSByte();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 1;
		}
	}
	internal class FloatBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteFloat((float)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadFloat();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 4;
		}
	}
	internal class DoubleBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteDouble((double)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadDouble();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 8;
		}
	}
	internal class LongBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteLong((long)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadLong();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 8;
		}
	}
	internal class UlongBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteULong((ulong)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadULong();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 8;
		}
	}
	internal class Vec2BasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Vec2 vec = (Vec2)value;
			writer.WriteVec2(vec);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadVec2();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 8;
		}
	}
	internal class Vec2iBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Vec2i vec2i = (Vec2i)value;
			writer.WriteFloat(vec2i.Item1);
			writer.WriteFloat(vec2i.Item2);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			int x = reader.ReadInt();
			int y = reader.ReadInt();
			return new Vec2i(x, y);
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 8;
		}
	}
	internal class Vec3BasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Vec3 vec = (Vec3)value;
			writer.WriteVec3(vec);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadVec3();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 16;
		}
	}
	internal class Vec3iBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Vec3i vec = (Vec3i)value;
			writer.WriteVec3Int(vec);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadVec3Int();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 12;
		}
	}
	internal class Mat2BasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Mat2 mat = (Mat2)value;
			writer.WriteVec2(mat.s);
			writer.WriteVec2(mat.f);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			Vec2 vec = reader.ReadVec2();
			Vec2 vec2 = reader.ReadVec2();
			return new Mat2(vec.x, vec.y, vec2.x, vec2.y);
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 16;
		}
	}
	internal class Mat3BasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Mat3 mat = (Mat3)value;
			writer.WriteVec3(mat.s);
			writer.WriteVec3(mat.f);
			writer.WriteVec3(mat.u);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return new Mat3(reader.ReadVec3(), reader.ReadVec3(), reader.ReadVec3());
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 48;
		}
	}
	internal class MatrixFrameBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			MatrixFrame matrixFrame = (MatrixFrame)value;
			writer.WriteVec3(matrixFrame.origin);
			writer.WriteVec3(matrixFrame.rotation.s);
			writer.WriteVec3(matrixFrame.rotation.f);
			writer.WriteVec3(matrixFrame.rotation.u);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			Vec3 o = reader.ReadVec3();
			Vec3 f = reader.ReadVec3();
			return new MatrixFrame(new Mat3(reader.ReadVec3(), in f, reader.ReadVec3()), in o);
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 48;
		}
	}
	internal class QuaternionBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Quaternion quaternion = (Quaternion)value;
			writer.WriteFloat(quaternion.X);
			writer.WriteFloat(quaternion.Y);
			writer.WriteFloat(quaternion.Z);
			writer.WriteFloat(quaternion.W);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			float x = reader.ReadFloat();
			float y = reader.ReadFloat();
			float z = reader.ReadFloat();
			float w = reader.ReadFloat();
			return new Quaternion(x, y, z, w);
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 16;
		}
	}
	internal class ColorBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			Color value2 = (Color)value;
			writer.WriteColor(value2);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadColor();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 16;
		}
	}
	internal class BoolBasicTypeSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
			writer.WriteBool((bool)value);
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return reader.ReadBool();
		}

		int IBasicTypeSerializer.GetSizeInBytes()
		{
			return 1;
		}
	}
	internal class StringSerializer : IBasicTypeSerializer
	{
		void IBasicTypeSerializer.Serialize(IWriter writer, object value)
		{
		}

		object IBasicTypeSerializer.Deserialize(IReader reader)
		{
			return null;
		}

		public int GetSizeInBytes()
		{
			return 0;
		}
	}
	public class ContainerDefinition : TypeDefinitionBase
	{
		public Assembly DefinedAssembly { get; private set; }

		public CollectObjectsDelegate CollectObjectsMethod { get; private set; }

		public bool HasNoChildObject { get; private set; }

		public ContainerDefinition(Type type, ContainerSaveId saveId, Assembly definedAssembly)
			: base(type, saveId)
		{
			DefinedAssembly = definedAssembly;
		}

		public void InitializeForAutoGeneration(CollectObjectsDelegate collectObjectsDelegate, bool hasNoChildObject)
		{
			CollectObjectsMethod = collectObjectsDelegate;
			HasNoChildObject = hasNoChildObject;
		}
	}
	public class ContainerSaveId : SaveId
	{
		private readonly string _stringId;

		public ContainerType ContainerType { get; set; }

		public SaveId KeyId { get; set; }

		public SaveId ValueId { get; set; }

		public ContainerSaveId(ContainerType containerType, SaveId elementId)
		{
			ContainerType = containerType;
			KeyId = elementId;
			_stringId = CalculateStringId();
		}

		public ContainerSaveId(ContainerType containerType, SaveId keyId, SaveId valueId)
		{
			ContainerType = containerType;
			KeyId = keyId;
			ValueId = valueId;
			_stringId = CalculateStringId();
		}

		private string CalculateStringId()
		{
			string text = "";
			if (ContainerType == ContainerType.Dictionary)
			{
				string stringId = KeyId.GetStringId();
				string stringId2 = ValueId.GetStringId();
				return "C(" + (int)ContainerType + ")-(" + stringId + "," + stringId2 + ")";
			}
			string stringId3 = KeyId.GetStringId();
			return "C(" + (int)ContainerType + ")-(" + stringId3 + ")";
		}

		public override string GetStringId()
		{
			return _stringId;
		}

		public override void WriteTo(IWriter writer)
		{
			writer.WriteByte(2);
			writer.WriteByte((byte)ContainerType);
			KeyId.WriteTo(writer);
			if (ContainerType == ContainerType.Dictionary)
			{
				ValueId.WriteTo(writer);
			}
		}

		public static ContainerSaveId ReadFrom(IReader reader)
		{
			ContainerType containerType = (ContainerType)reader.ReadByte();
			int num = ((containerType != ContainerType.Dictionary) ? 1 : 2);
			List<SaveId> list = new List<SaveId>();
			for (int i = 0; i < num; i++)
			{
				SaveId item = null;
				switch (reader.ReadByte())
				{
				case 0:
					item = TypeSaveId.ReadFrom(reader);
					break;
				case 1:
					item = GenericSaveId.ReadFrom(reader);
					break;
				case 2:
					item = ReadFrom(reader);
					break;
				}
				list.Add(item);
			}
			SaveId keyId = list[0];
			SaveId valueId = ((list.Count > 1) ? list[1] : null);
			return new ContainerSaveId(containerType, keyId, valueId);
		}

		public override int GetSizeInBytes()
		{
			int num = 2 + KeyId.GetSizeInBytes();
			if (ContainerType == ContainerType.Dictionary)
			{
				num += ValueId.GetSizeInBytes();
			}
			return num;
		}
	}
	public class DefinitionContext
	{
		private Dictionary<Type, TypeDefinition> _rootClassDefinitions;

		private Dictionary<Type, TypeDefinition> _classDefinitions;

		private Dictionary<SaveId, TypeDefinition> _classDefinitionsWithId;

		private Dictionary<Type, InterfaceDefinition> _interfaceDefinitions;

		private Dictionary<SaveId, InterfaceDefinition> _interfaceDefinitionsWithId;

		private Dictionary<Type, EnumDefinition> _enumDefinitions;

		private Dictionary<SaveId, EnumDefinition> _enumDefinitionsWithId;

		private Dictionary<Type, ContainerDefinition> _containerDefinitions;

		private Dictionary<SaveId, ContainerDefinition> _containerDefinitionsWithId;

		private Dictionary<Type, GenericTypeDefinition> _genericClassDefinitions;

		private Dictionary<Type, StructDefinition> _structDefinitions;

		private Dictionary<SaveId, StructDefinition> _structDefinitionsWithId;

		private Dictionary<Type, GenericTypeDefinition> _genericStructDefinitions;

		private Dictionary<Type, BasicTypeDefinition> _basicTypeDefinitions;

		private Dictionary<SaveId, BasicTypeDefinition> _basicTypeDefinitionsWithId;

		private Dictionary<Type, TypeDefinitionBase> _allTypeDefinitions;

		private Dictionary<SaveId, TypeDefinitionBase> _allTypeDefinitionsWithId;

		private Dictionary<SaveId, IConflictResolver> _conflictResolvers;

		private Dictionary<TypeDefinitionBase, IConflictResolver> _conflictResolversWithType;

		private List<IAutoGeneratedSaveManager> _autoGeneratedSaveManagers;

		private Assembly[] _assemblies;

		public List<string> _errors;

		private List<SaveableTypeDefiner> _saveableTypeDefiners;

		public bool GotError => _errors.Count > 0;

		public IEnumerable<string> Errors => _errors.AsReadOnly();

		public DefinitionContext()
		{
			_errors = new List<string>();
			_rootClassDefinitions = new Dictionary<Type, TypeDefinition>();
			_classDefinitions = new Dictionary<Type, TypeDefinition>();
			_classDefinitionsWithId = new Dictionary<SaveId, TypeDefinition>();
			_interfaceDefinitions = new Dictionary<Type, InterfaceDefinition>();
			_interfaceDefinitionsWithId = new Dictionary<SaveId, InterfaceDefinition>();
			_enumDefinitions = new Dictionary<Type, EnumDefinition>();
			_enumDefinitionsWithId = new Dictionary<SaveId, EnumDefinition>();
			_containerDefinitions = new Dictionary<Type, ContainerDefinition>();
			_containerDefinitionsWithId = new Dictionary<SaveId, ContainerDefinition>();
			_genericClassDefinitions = new Dictionary<Type, GenericTypeDefinition>();
			_structDefinitions = new Dictionary<Type, StructDefinition>();
			_structDefinitionsWithId = new Dictionary<SaveId, StructDefinition>();
			_genericStructDefinitions = new Dictionary<Type, GenericTypeDefinition>();
			_basicTypeDefinitions = new Dictionary<Type, BasicTypeDefinition>();
			_basicTypeDefinitionsWithId = new Dictionary<SaveId, BasicTypeDefinition>();
			_allTypeDefinitions = new Dictionary<Type, TypeDefinitionBase>();
			_allTypeDefinitionsWithId = new Dictionary<SaveId, TypeDefinitionBase>();
			_conflictResolvers = new Dictionary<SaveId, IConflictResolver>();
			_conflictResolversWithType = new Dictionary<TypeDefinitionBase, IConflictResolver>();
			_saveableTypeDefiners = new List<SaveableTypeDefiner>();
			_autoGeneratedSaveManagers = new List<IAutoGeneratedSaveManager>();
		}

		internal void AddRootClassDefinition(TypeDefinition rootClassDefinition)
		{
			_rootClassDefinitions.Add(rootClassDefinition.Type, rootClassDefinition);
			_allTypeDefinitions.Add(rootClassDefinition.Type, rootClassDefinition);
			_allTypeDefinitionsWithId.Add(rootClassDefinition.SaveId, rootClassDefinition);
		}

		internal void AddClassDefinition(TypeDefinition classDefinition)
		{
			_classDefinitions.Add(classDefinition.Type, classDefinition);
			_classDefinitionsWithId.Add(classDefinition.SaveId, classDefinition);
			_allTypeDefinitions.Add(classDefinition.Type, classDefinition);
			_allTypeDefinitionsWithId.Add(classDefinition.SaveId, classDefinition);
		}

		internal void AddStructDefinition(StructDefinition structDefinition)
		{
			_structDefinitions.Add(structDefinition.Type, structDefinition);
			_structDefinitionsWithId.Add(structDefinition.SaveId, structDefinition);
			_allTypeDefinitions.Add(structDefinition.Type, structDefinition);
			_allTypeDefinitionsWithId.Add(structDefinition.SaveId, structDefinition);
		}

		internal void AddInterfaceDefinition(InterfaceDefinition interfaceDefinition)
		{
			_interfaceDefinitions.Add(interfaceDefinition.Type, interfaceDefinition);
			_interfaceDefinitionsWithId.Add(interfaceDefinition.SaveId, interfaceDefinition);
			_allTypeDefinitions.Add(interfaceDefinition.Type, interfaceDefinition);
			_allTypeDefinitionsWithId.Add(interfaceDefinition.SaveId, interfaceDefinition);
		}

		internal void AddEnumDefinition(EnumDefinition enumDefinition)
		{
			_enumDefinitions.Add(enumDefinition.Type, enumDefinition);
			_enumDefinitionsWithId.Add(enumDefinition.SaveId, enumDefinition);
			_allTypeDefinitions.Add(enumDefinition.Type, enumDefinition);
			_allTypeDefinitionsWithId.Add(enumDefinition.SaveId, enumDefinition);
		}

		internal void AddContainerDefinition(ContainerDefinition containerDefinition)
		{
			_containerDefinitions.Add(containerDefinition.Type, containerDefinition);
			_containerDefinitionsWithId.Add(containerDefinition.SaveId, containerDefinition);
			_allTypeDefinitions.Add(containerDefinition.Type, containerDefinition);
			_allTypeDefinitionsWithId.Add(containerDefinition.SaveId, containerDefinition);
		}

		internal void AddBasicTypeDefinition(BasicTypeDefinition basicTypeDefinition)
		{
			_basicTypeDefinitions.Add(basicTypeDefinition.Type, basicTypeDefinition);
			_basicTypeDefinitionsWithId.Add(basicTypeDefinition.SaveId, basicTypeDefinition);
			_allTypeDefinitions.Add(basicTypeDefinition.Type, basicTypeDefinition);
			_allTypeDefinitionsWithId.Add(basicTypeDefinition.SaveId, basicTypeDefinition);
		}

		internal void AddConflictResolver(TypeSaveId saveId, IConflictResolver conflictResolver)
		{
			TypeDefinitionBase classDefinition = GetClassDefinition(conflictResolver.GetNewType());
			if (classDefinition != null)
			{
				_conflictResolvers.Add(saveId, conflictResolver);
				_conflictResolversWithType.Add(classDefinition, conflictResolver);
			}
		}

		internal bool GetConflictedFieldMemberTypeId(TypeDefinitionBase typeDefinition, ref MemberTypeId memberTypeId)
		{
			if (SaveManager.ShouldResolveConflicts() && _conflictResolversWithType.TryGetValue(typeDefinition, out var value) && value.IsApplicable(SaveManager.OperatingVersion))
			{
				memberTypeId = value.GetFieldMemberWithId(memberTypeId);
				return true;
			}
			return false;
		}

		internal bool GetConflictedPropertyMemberTypeId(TypeDefinitionBase typeDefinition, ref MemberTypeId memberTypeId)
		{
			if (SaveManager.ShouldResolveConflicts() && _conflictResolversWithType.TryGetValue(typeDefinition, out var value) && value.IsApplicable(SaveManager.OperatingVersion))
			{
				memberTypeId = value.GetPropertyMemberWithId(memberTypeId);
				return true;
			}
			return false;
		}

		private void AddGenericClassDefinition(GenericTypeDefinition genericClassDefinition)
		{
			_genericClassDefinitions.Add(genericClassDefinition.Type, genericClassDefinition);
			_allTypeDefinitions.Add(genericClassDefinition.Type, genericClassDefinition);
			_allTypeDefinitionsWithId.Add(genericClassDefinition.SaveId, genericClassDefinition);
		}

		private void AddGenericStructDefinition(GenericTypeDefinition genericStructDefinition)
		{
			_genericStructDefinitions.Add(genericStructDefinition.Type, genericStructDefinition);
			_allTypeDefinitions.Add(genericStructDefinition.Type, genericStructDefinition);
			_allTypeDefinitionsWithId.Add(genericStructDefinition.SaveId, genericStructDefinition);
		}

		public void FillWithCurrentTypes()
		{
			_assemblies = GetSaveableAssemblies();
			Assembly[] assemblies = _assemblies;
			foreach (Assembly assembly in assemblies)
			{
				CollectTypes(assembly);
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner in _saveableTypeDefiners)
			{
				saveableTypeDefiner.Initialize(this);
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner2 in _saveableTypeDefiners)
			{
				saveableTypeDefiner2.DefineBasicTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner3 in _saveableTypeDefiners)
			{
				saveableTypeDefiner3.DefineClassTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner4 in _saveableTypeDefiners)
			{
				saveableTypeDefiner4.DefineStructTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner5 in _saveableTypeDefiners)
			{
				saveableTypeDefiner5.DefineInterfaceTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner6 in _saveableTypeDefiners)
			{
				saveableTypeDefiner6.DefineEnumTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner7 in _saveableTypeDefiners)
			{
				saveableTypeDefiner7.DefineRootClassTypes();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner8 in _saveableTypeDefiners)
			{
				saveableTypeDefiner8.DefineGenericStructDefinitions();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner9 in _saveableTypeDefiners)
			{
				saveableTypeDefiner9.DefineGenericClassDefinitions();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner10 in _saveableTypeDefiners)
			{
				saveableTypeDefiner10.DefineContainerDefinitions();
			}
			foreach (SaveableTypeDefiner saveableTypeDefiner11 in _saveableTypeDefiners)
			{
				saveableTypeDefiner11.DefineConflictResolvers();
			}
			foreach (TypeDefinition value in _rootClassDefinitions.Values)
			{
				value.CollectInitializationCallbacks();
				value.CollectProperties();
				value.CollectFields();
			}
			TWParallel.ForEach(_classDefinitions.Values, delegate(TypeDefinition classDefinition)
			{
				classDefinition.CollectInitializationCallbacks();
				classDefinition.CollectProperties();
				classDefinition.CollectFields();
			});
			foreach (TypeDefinition value2 in _classDefinitions.Values)
			{
				_errors.AddRange(value2.Errors);
			}
			TWParallel.ForEach(_structDefinitions.Values, delegate(StructDefinition structDefinitions)
			{
				structDefinitions.CollectProperties();
				structDefinitions.CollectFields();
			});
			foreach (StructDefinition value3 in _structDefinitions.Values)
			{
				_errors.AddRange(value3.Errors);
			}
			FindAutoGeneratedSaveManagers();
			InitializeAutoGeneratedSaveManagers();
		}

		private Assembly[] GetSaveableAssemblies()
		{
			List<Assembly> list = new List<Assembly>();
			Assembly assembly = typeof(SaveableRootClassAttribute).Assembly;
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			list.Add(assembly);
			Assembly[] array = assemblies;
			foreach (Assembly assembly2 in array)
			{
				if (!(assembly2 != assembly))
				{
					continue;
				}
				AssemblyName[] referencedAssemblies = assembly2.GetReferencedAssemblies();
				for (int j = 0; j < referencedAssemblies.Length; j++)
				{
					if (referencedAssemblies[j].ToString() == assembly.GetName().ToString())
					{
						list.Add(assembly2);
						break;
					}
				}
			}
			return list.ToArray();
		}

		private void CollectTypes(Assembly assembly)
		{
			foreach (Type item2 in assembly.GetTypesSafe())
			{
				if (typeof(SaveableTypeDefiner).IsAssignableFrom(item2) && !item2.IsAbstract)
				{
					SaveableTypeDefiner item = (SaveableTypeDefiner)Activator.CreateInstance(item2);
					_saveableTypeDefiners.Add(item);
				}
			}
		}

		internal TypeDefinitionBase GetTypeDefinition(Type type)
		{
			if (_allTypeDefinitions.TryGetValue(type, out var value))
			{
				return value;
			}
			return null;
		}

		internal TypeDefinition GetClassDefinition(Type type)
		{
			if (type.IsContainer())
			{
				return null;
			}
			if (_rootClassDefinitions.TryGetValue(type, out var value))
			{
				return value;
			}
			if (_genericClassDefinitions.TryGetValue(type, out var value2))
			{
				return value2;
			}
			if (_classDefinitions.TryGetValue(type, out var value3))
			{
				return value3;
			}
			return null;
		}

		public TypeDefinitionBase TryGetTypeDefinition(SaveId saveId)
		{
			if (SaveManager.ShouldResolveConflicts() && _conflictResolvers.TryGetValue(saveId, out var value) && value.IsApplicable(SaveManager.OperatingVersion))
			{
				return GetTypeDefinition(value.GetNewType());
			}
			if (_allTypeDefinitionsWithId.TryGetValue(saveId, out var value2))
			{
				return value2;
			}
			if (saveId is GenericSaveId)
			{
				GenericSaveId genericSaveId = (GenericSaveId)saveId;
				SaveId baseId = genericSaveId.BaseId;
				if (TryGetTypeDefinition(baseId) is TypeDefinition baseClassDefinition)
				{
					TypeDefinitionBase[] array = new TypeDefinitionBase[genericSaveId.GenericTypeIDs.Length];
					for (int i = 0; i < genericSaveId.GenericTypeIDs.Length; i++)
					{
						SaveId saveId2 = genericSaveId.GenericTypeIDs[i];
						TypeDefinitionBase typeDefinitionBase = TryGetTypeDefinition(saveId2);
						if (typeDefinitionBase == null)
						{
							return null;
						}
						array[i] = typeDefinitionBase;
					}
					Type type = ConstructTypeFrom(baseClassDefinition, array);
					if (type != null)
					{
						GenericTypeDefinition genericTypeDefinition = new GenericTypeDefinition(type, genericSaveId);
						genericTypeDefinition.CollectInitializationCallbacks();
						genericTypeDefinition.CollectFields();
						genericTypeDefinition.CollectProperties();
						if (genericTypeDefinition.IsClassDefinition)
						{
							if (!_allTypeDefinitions.ContainsKey(genericTypeDefinition.Type))
							{
								AddGenericClassDefinition(genericTypeDefinition);
							}
						}
						else
						{
							AddGenericStructDefinition(genericTypeDefinition);
						}
						return genericTypeDefinition;
					}
				}
			}
			return null;
		}

		internal GenericTypeDefinition ConstructGenericClassDefinition(Type type)
		{
			Type genericTypeDefinition = type.GetGenericTypeDefinition();
			TypeDefinition classDefinition = GetClassDefinition(genericTypeDefinition);
			TypeSaveId baseId = (TypeSaveId)classDefinition.SaveId;
			SaveId[] array = new SaveId[type.GenericTypeArguments.Length];
			for (int i = 0; i < type.GenericTypeArguments.Length; i++)
			{
				Type type2 = type.GenericTypeArguments[i];
				TypeDefinitionBase typeDefinition = GetTypeDefinition(type2);
				array[i] = typeDefinition.SaveId;
			}
			GenericSaveId saveId = new GenericSaveId(baseId, array);
			GenericTypeDefinition genericTypeDefinition2 = new GenericTypeDefinition(type, saveId);
			foreach (CustomField customField in classDefinition.CustomFields)
			{
				genericTypeDefinition2.AddCustomField(customField.Name, customField.SaveId);
			}
			genericTypeDefinition2.CollectInitializationCallbacks();
			genericTypeDefinition2.CollectFields();
			genericTypeDefinition2.CollectProperties();
			AddGenericClassDefinition(genericTypeDefinition2);
			return genericTypeDefinition2;
		}

		internal bool HasDefinition(Type type)
		{
			return _allTypeDefinitions.ContainsKey(type);
		}

		internal ContainerDefinition ConstructContainerDefinition(Type type, Assembly definedAssembly)
		{
			type.IsContainer(out var containerType);
			SaveId keyId = null;
			SaveId valueId = null;
			switch (containerType)
			{
			case ContainerType.List:
			case ContainerType.Queue:
			case ContainerType.CustomList:
			case ContainerType.CustomReadOnlyList:
			{
				Type type4 = type.GenericTypeArguments[0];
				keyId = GetTypeDefinition(type4).SaveId;
				break;
			}
			case ContainerType.Dictionary:
			{
				Type type2 = type.GenericTypeArguments[0];
				keyId = GetTypeDefinition(type2).SaveId;
				Type type3 = type.GenericTypeArguments[1];
				valueId = GetTypeDefinition(type3).SaveId;
				break;
			}
			case ContainerType.Array:
			{
				Type elementType = type.GetElementType();
				keyId = GetTypeDefinition(elementType).SaveId;
				break;
			}
			}
			ContainerSaveId saveId = new ContainerSaveId(containerType, keyId, valueId);
			ContainerDefinition containerDefinition = new ContainerDefinition(type, saveId, definedAssembly);
			AddContainerDefinition(containerDefinition);
			if (containerType == ContainerType.List)
			{
				AddContainerDefinition(new ContainerDefinition(typeof(MBList<>).MakeGenericType(type.GetGenericArguments()), new ContainerSaveId(ContainerType.CustomList, keyId, valueId), definedAssembly));
				AddContainerDefinition(new ContainerDefinition(typeof(MBReadOnlyList<>).MakeGenericType(type.GetGenericArguments()), new ContainerSaveId(ContainerType.CustomReadOnlyList, keyId, valueId), definedAssembly));
			}
			return containerDefinition;
		}

		private Type ConstructTypeFrom(TypeDefinition baseClassDefinition, TypeDefinitionBase[] parameterDefinitions)
		{
			Type type = baseClassDefinition.Type;
			Type[] array = new Type[parameterDefinitions.Length];
			for (int i = 0; i < parameterDefinitions.Length; i++)
			{
				Type type2 = parameterDefinitions[i].Type;
				if (type2 == null)
				{
					return null;
				}
				array[i] = type2;
			}
			return type.MakeGenericType(array);
		}

		internal TypeDefinition GetStructDefinition(Type type)
		{
			if (_genericStructDefinitions.TryGetValue(type, out var value))
			{
				return value;
			}
			if (_structDefinitions.TryGetValue(type, out var value2))
			{
				return value2;
			}
			return null;
		}

		internal InterfaceDefinition GetInterfaceDefinition(Type type)
		{
			_interfaceDefinitions.TryGetValue(type, out var value);
			return value;
		}

		internal EnumDefinition GetEnumDefinition(Type type)
		{
			_enumDefinitions.TryGetValue(type, out var value);
			return value;
		}

		internal ContainerDefinition GetContainerDefinition(Type type)
		{
			_containerDefinitions.TryGetValue(type, out var value);
			return value;
		}

		internal GenericTypeDefinition ConstructGenericStructDefinition(Type type)
		{
			Type genericTypeDefinition = type.GetGenericTypeDefinition();
			TypeDefinition structDefinition = GetStructDefinition(genericTypeDefinition);
			TypeSaveId baseId = (TypeSaveId)structDefinition.SaveId;
			SaveId[] array = new SaveId[type.GenericTypeArguments.Length];
			for (int i = 0; i < type.GenericTypeArguments.Length; i++)
			{
				Type type2 = type.GenericTypeArguments[i];
				TypeDefinitionBase typeDefinition = GetTypeDefinition(type2);
				array[i] = typeDefinition.SaveId;
			}
			GenericSaveId saveId = new GenericSaveId(baseId, array);
			GenericTypeDefinition genericTypeDefinition2 = new GenericTypeDefinition(type, saveId);
			foreach (CustomField customField in structDefinition.CustomFields)
			{
				genericTypeDefinition2.AddCustomField(customField.Name, customField.SaveId);
			}
			genericTypeDefinition2.CollectFields();
			genericTypeDefinition2.CollectProperties();
			AddGenericStructDefinition(genericTypeDefinition2);
			return genericTypeDefinition2;
		}

		internal BasicTypeDefinition GetBasicTypeDefinition(Type type)
		{
			_basicTypeDefinitions.TryGetValue(type, out var value);
			return value;
		}

		private void FindAutoGeneratedSaveManagers()
		{
			Assembly[] assemblies = _assemblies;
			for (int i = 0; i < assemblies.Length; i++)
			{
				foreach (Type item2 in assemblies[i].GetTypesSafe())
				{
					if (typeof(IAutoGeneratedSaveManager).IsAssignableFrom(item2) && typeof(IAutoGeneratedSaveManager) != item2)
					{
						IAutoGeneratedSaveManager item = (IAutoGeneratedSaveManager)Activator.CreateInstance(item2);
						_autoGeneratedSaveManagers.Add(item);
					}
				}
			}
		}

		private void InitializeAutoGeneratedSaveManagers()
		{
			foreach (IAutoGeneratedSaveManager autoGeneratedSaveManager in _autoGeneratedSaveManagers)
			{
				autoGeneratedSaveManager.Initialize(this);
			}
		}

		public void GenerateCode(SaveCodeGenerationContext context)
		{
			foreach (TypeDefinition value in _classDefinitions.Values)
			{
				Assembly assembly = value.Type.Assembly;
				context.FindAssemblyInformation(assembly)?.AddClassDefinition(value);
			}
			foreach (StructDefinition value2 in _structDefinitions.Values)
			{
				Assembly assembly2 = value2.Type.Assembly;
				context.FindAssemblyInformation(assembly2)?.AddStructDefinition(value2);
			}
			foreach (ContainerDefinition value3 in _containerDefinitions.Values)
			{
				Assembly definedAssembly = value3.DefinedAssembly;
				context.FindAssemblyInformation(definedAssembly)?.AddContainerDefinition(value3);
			}
			context.FillFiles();
		}
	}
	public delegate void CollectObjectsDelegate(object o, List<object> collectedObjects);
	public delegate object GetPropertyValueDelegate(object o);
	public delegate object GetFieldValueDelegate(object o);
	public interface IAutoGeneratedSaveManager
	{
		void Initialize(DefinitionContext definitionContext);
	}
	internal class EnumDefinition : TypeDefinitionBase
	{
		public readonly IEnumResolver Resolver;

		public readonly bool HasFlags;

		public EnumDefinition(Type type, SaveId saveId, IEnumResolver resolver)
			: base(type, saveId)
		{
			Resolver = resolver;
			HasFlags = type.GetCustomAttribute<FlagsAttribute>() != null;
		}

		public EnumDefinition(Type type, int saveId, IEnumResolver resolver)
			: this(type, new TypeSaveId(saveId), resolver)
		{
		}
	}
	public class FieldDefinition : MemberDefinition
	{
		public FieldInfo FieldInfo { get; private set; }

		public SaveableFieldAttribute SaveableFieldAttribute { get; private set; }

		public GetFieldValueDelegate GetFieldValueMethod { get; private set; }

		public FieldDefinition(FieldInfo fieldInfo, MemberTypeId id)
			: base(fieldInfo, id)
		{
			FieldInfo = fieldInfo;
			SaveableFieldAttribute = fieldInfo.GetCustomAttribute<SaveableFieldAttribute>();
		}

		public override Type GetMemberType()
		{
			return FieldInfo.FieldType;
		}

		public override object GetValue(object target)
		{
			if (GetFieldValueMethod != null)
			{
				return GetFieldValueMethod(target);
			}
			return FieldInfo.GetValue(target);
		}

		public void InitializeForAutoGeneration(GetFieldValueDelegate getFieldValueMethod)
		{
			GetFieldValueMethod = getFieldValueMethod;
		}
	}
	internal class GenericSaveId : SaveId
	{
		private readonly string _stringId;

		public SaveId BaseId { get; set; }

		public SaveId[] GenericTypeIDs { get; set; }

		public GenericSaveId(TypeSaveId baseId, SaveId[] saveIds)
		{
			BaseId = baseId;
			GenericTypeIDs = saveIds;
			_stringId = CalculateStringId();
		}

		private string CalculateStringId()
		{
			string text = "";
			for (int i = 0; i < GenericTypeIDs.Length; i++)
			{
				if (i != 0)
				{
					text += ",";
				}
				SaveId saveId = GenericTypeIDs[i];
				text += saveId.GetStringId();
			}
			return "G(" + BaseId.GetStringId() + ")-(" + text + ")";
		}

		public override string GetStringId()
		{
			return _stringId;
		}

		public override void WriteTo(IWriter writer)
		{
			writer.WriteByte(1);
			BaseId.WriteTo(writer);
			writer.WriteByte((byte)GenericTypeIDs.Length);
			for (int i = 0; i < GenericTypeIDs.Length; i++)
			{
				GenericTypeIDs[i].WriteTo(writer);
			}
		}

		public static GenericSaveId ReadFrom(IReader reader)
		{
			reader.ReadByte();
			TypeSaveId baseId = TypeSaveId.ReadFrom(reader);
			byte b = reader.ReadByte();
			List<SaveId> list = new List<SaveId>();
			for (int i = 0; i < b; i++)
			{
				SaveId item = null;
				switch (reader.ReadByte())
				{
				case 0:
					item = TypeSaveId.ReadFrom(reader);
					break;
				case 1:
					item = ReadFrom(reader);
					break;
				case 2:
					item = ContainerSaveId.ReadFrom(reader);
					break;
				}
				list.Add(item);
			}
			return new GenericSaveId(baseId, list.ToArray());
		}

		public override int GetSizeInBytes()
		{
			int num = 2 + BaseId.GetSizeInBytes();
			for (int i = 0; i < GenericTypeIDs.Length; i++)
			{
				SaveId saveId = GenericTypeIDs[i];
				num += saveId.GetSizeInBytes();
			}
			return num;
		}
	}
	internal class GenericTypeDefinition : TypeDefinition
	{
		public GenericTypeDefinition(Type type, GenericSaveId saveId)
			: base(type, saveId, null)
		{
		}
	}
	internal class InterfaceDefinition : TypeDefinitionBase
	{
		public InterfaceDefinition(Type type, SaveId saveId)
			: base(type, saveId)
		{
		}

		public InterfaceDefinition(Type type, int saveId)
			: base(type, new TypeSaveId(saveId))
		{
		}
	}
	public abstract class MemberDefinition
	{
		public MemberTypeId Id { get; private set; }

		public MemberInfo MemberInfo { get; private set; }

		protected MemberDefinition(MemberInfo memberInfo, MemberTypeId id)
		{
			MemberInfo = memberInfo;
			Id = id;
		}

		public abstract Type GetMemberType();

		public abstract object GetValue(object target);
	}
	public struct MemberTypeId
	{
		public byte TypeLevel;

		public short LocalSaveId;

		public short SaveId => (short)((short)(TypeLevel << 8) + LocalSaveId);

		public static MemberTypeId Invalid => new MemberTypeId(0, -1);

		public override string ToString()
		{
			return "(" + TypeLevel + "," + LocalSaveId + ")";
		}

		public MemberTypeId(byte typeLevel, short localSaveId)
		{
			TypeLevel = typeLevel;
			LocalSaveId = localSaveId;
		}

		public override bool Equals(object obj)
		{
			if (obj is MemberTypeId memberTypeId)
			{
				if (memberTypeId.TypeLevel == TypeLevel)
				{
					return memberTypeId.LocalSaveId == LocalSaveId;
				}
				return false;
			}
			return false;
		}

		public static bool operator ==(MemberTypeId m1, MemberTypeId m2)
		{
			if ((object)m1 == null)
			{
				return (object)m2 == null;
			}
			return m1.Equals(m2);
		}

		public static bool operator !=(MemberTypeId m1, MemberTypeId m2)
		{
			return !(m1 == m2);
		}

		public override int GetHashCode()
		{
			return (17 * 31 + TypeLevel) * 31 + LocalSaveId;
		}
	}
	public class PropertyDefinition : MemberDefinition
	{
		public PropertyInfo PropertyInfo { get; private set; }

		public SaveablePropertyAttribute SaveablePropertyAttribute { get; private set; }

		public MethodInfo GetMethod { get; private set; }

		public MethodInfo SetMethod { get; private set; }

		public GetPropertyValueDelegate GetPropertyValueMethod { get; private set; }

		public PropertyDefinition(PropertyInfo propertyInfo, MemberTypeId id)
			: base(propertyInfo, id)
		{
			PropertyInfo = propertyInfo;
			SaveablePropertyAttribute = propertyInfo.GetCustomAttribute<SaveablePropertyAttribute>();
			SetMethod = PropertyInfo.GetSetMethod(nonPublic: true);
			if (SetMethod == null && PropertyInfo.DeclaringType != null)
			{
				PropertyInfo property = PropertyInfo.DeclaringType.GetProperty(PropertyInfo.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (property != null)
				{
					SetMethod = property.GetSetMethod(nonPublic: true);
				}
			}
			if (SetMethod == null)
			{
				TaleWorlds.Library.Debug.FailedAssert("Property " + PropertyInfo.Name + " at Type " + PropertyInfo.DeclaringType.FullName + " does not have setter method.", "C:\\BuildAgent\\work\\mb3\\TaleWorlds.Shared\\Source\\Base\\TaleWorlds.SaveSystem\\Definition\\PropertyDefinition.cs", ".ctor", 39);
				throw new Exception("Property " + PropertyInfo.Name + " at Type " + PropertyInfo.DeclaringType.FullName + " does not have setter method.");
			}
			GetMethod = PropertyInfo.GetGetMethod(nonPublic: true);
			if (GetMethod == null && PropertyInfo.DeclaringType != null)
			{
				PropertyInfo property2 = PropertyInfo.DeclaringType.GetProperty(PropertyInfo.Name);
				if (property2 != null)
				{
					GetMethod = property2.GetGetMethod(nonPublic: true);
				}
			}
			if (GetMethod == null)
			{
				throw new Exception("Property " + PropertyInfo.Name + " at Type " + PropertyInfo.DeclaringType.FullName + " does not have getter method.");
			}
		}

		public override Type GetMemberType()
		{
			return PropertyInfo.PropertyType;
		}

		public override object GetValue(object target)
		{
			if (GetPropertyValueMethod != null)
			{
				return GetPropertyValueMethod(target);
			}
			return GetMethod.Invoke(target, new object[0]);
		}

		public void InitializeForAutoGeneration(GetPropertyValueDelegate getPropertyValueMethod)
		{
			GetPropertyValueMethod = getPropertyValueMethod;
		}
	}
	public class SaveCodeGenerationContext
	{
		private Dictionary<Assembly, SaveCodeGenerationContextAssembly> _assemblies;

		private DefinitionContext _definitionContext;

		public SaveCodeGenerationContext(DefinitionContext definitionContext)
		{
			_definitionContext = definitionContext;
			_assemblies = new Dictionary<Assembly, SaveCodeGenerationContextAssembly>();
		}

		public void AddAssembly(Assembly assembly, string defaultNamespace, string location, string fileName)
		{
			SaveCodeGenerationContextAssembly value = new SaveCodeGenerationContextAssembly(_definitionContext, assembly, defaultNamespace, location, fileName);
			_assemblies.Add(assembly, value);
		}

		internal SaveCodeGenerationContextAssembly FindAssemblyInformation(Assembly assembly)
		{
			_assemblies.TryGetValue(assembly, out var value);
			return value;
		}

		internal void FillFiles()
		{
			List<Tuple<string, string>> list = new List<Tuple<string, string>>();
			foreach (SaveCodeGenerationContextAssembly value in _assemblies.Values)
			{
				value.Generate();
				string item = value.GenerateText();
				list.Add(new Tuple<string, string>(value.Location + value.FileName, item));
			}
			foreach (Tuple<string, string> item2 in list)
			{
				File.WriteAllText(item2.Item1, item2.Item2, Encoding.UTF8);
			}
		}
	}
	internal class SaveCodeGenerationContextAssembly
	{
		private List<TypeDefinition> _definitions;

		private List<TypeDefinition> _structDefinitions;

		private List<ContainerDefinition> _containerDefinitions;

		private CodeGenerationContext _codeGenerationContext;

		private DefinitionContext _definitionContext;

		private ClassCode _managerClass;

		private MethodCode _managerMethod;

		private int _delegateCount;

		private int _containerNumber;

		public Assembly Assembly { get; private set; }

		public string Location { get; private set; }

		public string FileName { get; private set; }

		public string DefaultNamespace { get; private set; }

		public SaveCodeGenerationContextAssembly(DefinitionContext definitionContext, Assembly assembly, string defaultNamespace, string location, string fileName)
		{
			Assembly = assembly;
			Location = location;
			FileName = fileName;
			DefaultNamespace = defaultNamespace;
			_definitionContext = definitionContext;
			_definitions = new List<TypeDefinition>();
			_structDefinitions = new List<TypeDefinition>();
			_containerDefinitions = new List<ContainerDefinition>();
			_codeGenerationContext = new CodeGenerationContext();
		}

		public void AddClassDefinition(TypeDefinition classDefinition)
		{
			_definitions.Add(classDefinition);
		}

		public void AddStructDefinition(TypeDefinition classDefinition)
		{
			_structDefinitions.Add(classDefinition);
		}

		public bool CheckIfGotAnyNonPrimitiveMembers(TypeDefinition typeDefinition)
		{
			MemberDefinition[] array = typeDefinition.MemberDefinitions.ToArray();
			for (int i = 0; i < array.Length; i++)
			{
				Type memberType = array[i].GetMemberType();
				if (memberType.IsClass && memberType != typeof(string))
				{
					return true;
				}
				if (!(_definitionContext.GetTypeDefinition(memberType) is BasicTypeDefinition))
				{
					return true;
				}
			}
			return false;
		}

		private string[] GetNestedClasses(string fullClassName)
		{
			return fullClassName.Split(new char[1] { '.' }, StringSplitOptions.None);
		}

		private bool CheckIfBaseTypeDefind(Type type)
		{
			Type baseType = type.BaseType;
			TypeDefinitionBase typeDefinitionBase = null;
			while (baseType != null && baseType != typeof(object))
			{
				Type type2 = baseType;
				if (baseType.IsGenericType && !baseType.IsGenericTypeDefinition)
				{
					type2 = baseType.GetGenericTypeDefinition();
				}
				typeDefinitionBase = _definitionContext.GetTypeDefinition(type2);
				if (typeDefinitionBase != null)
				{
					break;
				}
				baseType = baseType.BaseType;
			}
			bool flag = false;
			if (typeDefinitionBase == null || typeDefinitionBase is BasicTypeDefinition)
			{
				return false;
			}
			return true;
		}

		private bool CheckIfTypeDefined(Type type)
		{
			Type type2 = type;
			if (type.IsGenericType && !type.IsGenericTypeDefinition)
			{
				type2 = type.GetGenericTypeDefinition();
			}
			TypeDefinitionBase typeDefinition = _definitionContext.GetTypeDefinition(type2);
			bool flag = false;
			if (typeDefinition == null || typeDefinition is BasicTypeDefinition)
			{
				return false;
			}
			return true;
		}

		private static bool IsBuitlinTypeByDotNet(Type type)
		{
			if (type.FullName.StartsWith("System."))
			{
				return true;
			}
			return false;
		}

		private bool CheckIfPrimitiveOrPrimiteHolderStruct(Type type)
		{
			bool flag = false;
			TypeDefinitionBase typeDefinition = _definitionContext.GetTypeDefinition(type);
			if (typeDefinition is BasicTypeDefinition)
			{
				flag = true;
			}
			else if (typeDefinition is EnumDefinition)
			{
				flag = true;
			}
			if (!flag && typeDefinition is TypeDefinition)
			{
				TypeDefinition typeDefinition2 = (TypeDefinition)typeDefinition;
				if (!typeDefinition2.IsClassDefinition && !CheckIfGotAnyNonPrimitiveMembers(typeDefinition2))
				{
					flag = true;
				}
			}
			return flag;
		}

		private int GetClassGenericInformation(string className)
		{
			if (className.Length > 2 && className[className.Length - 2] == '`')
			{
				return Convert.ToInt32(className[className.Length - 1].ToString());
			}
			return -1;
		}

		private void GenerateForClassOrStruct(TypeDefinition typeDefinition)
		{
			Type type = typeDefinition.Type;
			bool isClass = type.IsClass;
			bool flag = !isClass;
			bool flag2 = CheckIfBaseTypeDefind(type);
			string text = type.Namespace;
			string text2 = type.FullName.Replace('+', '.');
			string text3 = text2.Substring(text.Length + 1, text2.Length - text.Length - 1);
			text3 = text3.Replace('+', '.');
			string[] nestedClasses = GetNestedClasses(text3);
			NamespaceCode namespaceCode = _codeGenerationContext.FindOrCreateNamespace(text);
			string text4 = nestedClasses[^1];
			ClassCode classCode = null;
			for (int i = 0; i < nestedClasses.Length; i++)
			{
				string text5 = nestedClasses[i];
				ClassCode classCode2 = new ClassCode();
				classCode2.IsPartial = true;
				if (i + 1 == nestedClasses.Length)
				{
					classCode2.IsClass = isClass;
				}
				classCode2.AccessModifier = ClassCodeAccessModifier.DoNotMention;
				int classGenericInformation = GetClassGenericInformation(text5);
				if (classGenericInformation >= 0)
				{
					classCode2.IsGeneric = true;
					classCode2.GenericTypeCount = classGenericInformation;
					text5 = text5.Substring(0, text5.Length - 2);
				}
				classCode2.Name = text5;
				if (classCode != null)
				{
					classCode.AddNestedClass(classCode2);
				}
				else
				{
					namespaceCode.AddClass(classCode2);
				}
				classCode = classCode2;
			}
			TypeSaveId typeSaveId = (TypeSaveId)typeDefinition.SaveId;
			int delegateCount = _delegateCount;
			_delegateCount++;
			_managerMethod.AddLine("var typeDefinition" + delegateCount + " =  (global::TaleWorlds.SaveSystem.Definition.TypeDefinition)definitionContext.TryGetTypeDefinition(new global::TaleWorlds.SaveSystem.Definition.TypeSaveId(" + typeSaveId.Id + "));");
			if (!type.IsGenericTypeDefinition && !type.IsAbstract)
			{
				MethodCode methodCode = new MethodCode();
				methodCode.IsStatic = true;
				methodCode.AccessModifier = ((!flag) ? MethodCodeAccessModifier.Internal : MethodCodeAccessModifier.Public);
				methodCode.Name = "AutoGeneratedStaticCollectObjects" + text4;
				methodCode.MethodSignature = "(object o, global::System.Collections.Generic.List<object> collectedObjects)";
				methodCode.AddLine("var target = (global::" + text2 + ")o;");
				methodCode.AddLine("target.AutoGeneratedInstanceCollectObjects(collectedObjects);");
				classCode.AddMethod(methodCode);
				_managerMethod.AddLine("TaleWorlds.SaveSystem.Definition.CollectObjectsDelegate d" + delegateCount + " = global::" + text + "." + text3 + "." + methodCode.Name + ";");
				_managerMethod.AddLine("typeDefinition" + delegateCount + ".InitializeForAutoGeneration(d" + delegateCount + ");");
			}
			_managerMethod.AddLine("");
			MethodCode methodCode2 = new MethodCode();
			if (flag2)
			{
				methodCode2.PolymorphismInfo = MethodCodePolymorphismInfo.Override;
				methodCode2.AccessModifier = MethodCodeAccessModifier.Protected;
			}
			else if (!type.IsSealed)
			{
				methodCode2.PolymorphismInfo = MethodCodePolymorphismInfo.Virtual;
				methodCode2.AccessModifier = MethodCodeAccessModifier.Protected;
			}
			else
			{
				methodCode2.PolymorphismInfo = MethodCodePolymorphismInfo.None;
				methodCode2.AccessModifier = MethodCodeAccessModifier.Private;
			}
			methodCode2.Name = "AutoGeneratedInstanceCollectObjects";
			methodCode2.MethodSignature = "(global::System.Collections.Generic.List<object> collectedObjects)";
			if (flag2)
			{
				methodCode2.AddLine("base.AutoGeneratedInstanceCollectObjects(collectedObjects);");
				methodCode2.AddLine("");
			}
			foreach (MemberDefinition memberDefinition in typeDefinition.MemberDefinitions)
			{
				if (!(memberDefinition is FieldDefinition))
				{
					continue;
				}
				FieldInfo fieldInfo = (memberDefinition as FieldDefinition).FieldInfo;
				Type fieldType = fieldInfo.FieldType;
				string name = fieldInfo.Name;
				if (fieldType.IsClass || fieldType.IsInterface)
				{
					if (fieldType != typeof(string))
					{
						bool flag3 = false;
						Type declaringType = fieldInfo.DeclaringType;
						if (declaringType != type)
						{
							flag3 = CheckIfTypeDefined(declaringType);
						}
						string text6 = "";
						if (flag3)
						{
							text6 += "//";
						}
						text6 = text6 + "collectedObjects.Add(this." + name + ");";
						methodCode2.AddLine(text6);
					}
				}
				else if (!fieldType.IsClass && _definitionContext.GetStructDefinition(fieldType) != null)
				{
					string text7 = "";
					bool flag4 = false;
					Type declaringType2 = fieldInfo.DeclaringType;
					if (declaringType2 != type)
					{
						flag4 = CheckIfTypeDefined(declaringType2);
					}
					if (flag4)
					{
						text7 += "//";
					}
					string fullTypeName = GetFullTypeName(fieldType);
					string usableTypeName = GetUsableTypeName(fieldType);
					text7 = text7 + "global::" + fullTypeName + ".AutoGeneratedStaticCollectObjects" + usableTypeName + "(this." + name + ", collectedObjects);";
					methodCode2.AddLine(text7);
				}
			}
			methodCode2.AddLine("");
			foreach (MemberDefinition memberDefinition2 in typeDefinition.MemberDefinitions)
			{
				if (!(memberDefinition2 is PropertyDefinition))
				{
					continue;
				}
				PropertyDefinition obj = memberDefinition2 as PropertyDefinition;
				PropertyInfo propertyInfo = obj.PropertyInfo;
				Type propertyType = obj.PropertyInfo.PropertyType;
				string name2 = propertyInfo.Name;
				if (propertyType.IsClass || propertyType.IsInterface)
				{
					if (propertyType != typeof(string))
					{
						bool flag5 = false;
						Type declaringType3 = propertyInfo.DeclaringType;
						if (declaringType3 != type)
						{
							flag5 = CheckIfTypeDefined(declaringType3);
						}
						string text8 = "";
						if (flag5)
						{
							text8 += "//";
						}
						text8 = text8 + "collectedObjects.Add(this." + name2 + ");";
						methodCode2.AddLine(text8);
					}
				}
				else if (!propertyType.IsClass && _definitionContext.GetStructDefinition(propertyType) != null)
				{
					bool flag6 = false;
					Type declaringType4 = propertyInfo.DeclaringType;
					if (declaringType4 != type)
					{
						flag6 = CheckIfTypeDefined(declaringType4);
					}
					string text9 = "";
					if (flag6)
					{
						text9 += "//";
					}
					string fullTypeName2 = GetFullTypeName(propertyType);
					string usableTypeName2 = GetUsableTypeName(propertyType);
					text9 = text9 + "global::" + fullTypeName2 + ".AutoGeneratedStaticCollectObjects" + usableTypeName2 + "(this." + name2 + ", collectedObjects);";
					methodCode2.AddLine(text9);
				}
			}
			classCode.AddMethod(methodCode2);
			foreach (MemberDefinition memberDefinition3 in typeDefinition.MemberDefinitions)
			{
				if (type.IsGenericTypeDefinition)
				{
					continue;
				}
				MethodCode methodCode3 = new MethodCode();
				string text10 = "";
				Type type2 = null;
				if (memberDefinition3 is PropertyDefinition)
				{
					PropertyDefinition obj2 = memberDefinition3 as PropertyDefinition;
					text10 = obj2.PropertyInfo.Name;
					type2 = obj2.PropertyInfo.DeclaringType;
				}
				else if (memberDefinition3 is FieldDefinition)
				{
					FieldDefinition obj3 = memberDefinition3 as FieldDefinition;
					text10 = obj3.FieldInfo.Name;
					type2 = obj3.FieldInfo.DeclaringType;
				}
				bool flag7 = false;
				if (type2 != type)
				{
					flag7 = CheckIfTypeDefined(type2);
				}
				if (!flag7)
				{
					methodCode3.Name = "AutoGeneratedGetMemberValue" + text10;
					methodCode3.MethodSignature = "(object o)";
					methodCode3.IsStatic = true;
					methodCode3.AccessModifier = MethodCodeAccessModifier.Internal;
					methodCode3.PolymorphismInfo = MethodCodePolymorphismInfo.None;
					methodCode3.ReturnParameter = "object";
					methodCode3.AddLine("var target = (global::" + text2 + ")o;");
					methodCode3.AddLine("return (object)target." + text10 + ";");
					classCode.AddMethod(methodCode3);
					string text11 = "GetPropertyDefinitionWithId";
					if (memberDefinition3 is FieldDefinition)
					{
						text11 = "GetFieldDefinitionWithId";
					}
					_managerMethod.AddLine("{");
					_managerMethod.AddLine("var memberDefinition = typeDefinition" + delegateCount + "." + text11 + "(new global::TaleWorlds.SaveSystem.Definition.MemberTypeId(" + memberDefinition3.Id.TypeLevel + "," + memberDefinition3.Id.LocalSaveId + "));");
					string text12 = "global::" + text + "." + text3 + "." + methodCode3.Name;
					_managerMethod.AddLine("memberDefinition.InitializeForAutoGeneration(" + text12 + ");");
					_managerMethod.AddLine("}");
					_managerMethod.AddLine("");
				}
			}
		}

		private static string GetFullTypeName(Type type)
		{
			if (type.IsArray)
			{
				return GetFullTypeName(type.GetElementType()) + "[]";
			}
			if (type.IsGenericType)
			{
				string[] array = new string[type.GenericTypeArguments.Length];
				string text = "<";
				for (int i = 0; i < type.GenericTypeArguments.Length; i++)
				{
					string fullTypeName = GetFullTypeName(type.GenericTypeArguments[i]);
					text += fullTypeName;
					array[i] = fullTypeName;
					if (i + 1 < type.GenericTypeArguments.Length)
					{
						text += ",";
					}
				}
				Type genericTypeDefinition = type.GetGenericTypeDefinition();
				text += ">";
				string text2 = genericTypeDefinition.FullName.Replace('+', '.');
				text2 = text2.Substring(0, text2.Length - 2);
				return text2 + text;
			}
			return type.FullName.Replace('+', '.');
		}

		private static string GetUsableTypeName(Type type)
		{
			return type.Name.Replace('+', '.');
		}

		private void AddCustomCollectionByBuiltinTypes(CodeBlock codeBlock, Type elementType, string variableName)
		{
			codeBlock.AddLine("//custom code here - begins ");
			if (elementType.GetGenericTypeDefinition() == typeof(Tuple<, >))
			{
				Type elementType2 = elementType.GenericTypeArguments[0];
				Type elementType3 = elementType.GenericTypeArguments[1];
				codeBlock.AddLine("//Tuple here");
				codeBlock.AddLine("");
				codeBlock.AddLine("if (" + variableName + " != null)");
				codeBlock.AddLine("{");
				codeBlock.AddLine("collectedObjects.Add(" + variableName + ");");
				codeBlock.AddLine("");
				codeBlock.AddLine("var " + variableName + "_item1 = " + variableName + ".Item1;");
				codeBlock.AddLine("var " + variableName + "_item2 = " + variableName + ".Item2;");
				AddCodeForType(codeBlock, elementType2, variableName + "_item1");
				AddCodeForType(codeBlock, elementType3, variableName + "_item2");
				codeBlock.AddLine("}");
			}
			else if (elementType.GetGenericTypeDefinition() == typeof(KeyValuePair<, >))
			{
				Type elementType4 = elementType.GenericTypeArguments[0];
				Type elementType5 = elementType.GenericTypeArguments[1];
				codeBlock.AddLine("//KeyValuePair here");
				codeBlock.AddLine("");
				codeBlock.AddLine("var " + variableName + "_key = " + variableName + ".Key;");
				codeBlock.AddLine("var " + variableName + "_value = " + variableName + ".Value;");
				AddCodeForType(codeBlock, elementType4, variableName + "_key");
				AddCodeForType(codeBlock, elementType5, variableName + "_value");
			}
		}

		private void AddCodeForType(CodeBlock codeBlock, Type elementType, string elementVariableName)
		{
			bool flag = CheckIfPrimitiveOrPrimiteHolderStruct(elementType);
			TypeDefinition structDefinition = _definitionContext.GetStructDefinition(elementType);
			bool flag2 = IsBuitlinTypeByDotNet(elementType);
			if (elementType != typeof(object) && !flag)
			{
				if (flag2)
				{
					codeBlock.AddLine("//Builtin type in dot net: " + elementType);
					AddCustomCollectionByBuiltinTypes(codeBlock, elementType, elementVariableName);
				}
				else if (structDefinition != null)
				{
					string fullTypeName = GetFullTypeName(elementType);
					string usableTypeName = GetUsableTypeName(elementType);
					codeBlock.AddLine("global::" + fullTypeName + ".AutoGeneratedStaticCollectObjects" + usableTypeName + "(" + elementVariableName + ", collectedObjects);");
				}
				else
				{
					codeBlock.AddLine("collectedObjects.Add(" + elementVariableName + ");");
				}
			}
		}

		private void GenerateForList(ContainerDefinition containerDefinition)
		{
			Type type = containerDefinition.Type;
			Type type2 = type.GetGenericArguments()[0];
			bool flag = CheckIfPrimitiveOrPrimiteHolderStruct(type2);
			if (type2 != typeof(object))
			{
				MethodCode methodCode = new MethodCode();
				methodCode.IsStatic = true;
				methodCode.AccessModifier = MethodCodeAccessModifier.Private;
				methodCode.Comment = "//" + type.FullName;
				methodCode.Name = "AutoGeneratedStaticCollectObjectsForList" + _containerNumber;
				methodCode.MethodSignature = "(object o, global::System.Collections.Generic.List<object> collectedObjects)";
				CodeBlock codeBlock = new CodeBlock();
				AddCodeForType(codeBlock, type2, "element");
				if (flag)
				{
					methodCode.AddLine("//Got no child, type: " + type.FullName);
				}
				else
				{
					string fullTypeName = GetFullTypeName(type2);
					methodCode.AddLine("var target = (global::System.Collections.IList)o;");
					methodCode.AddLine("");
					methodCode.AddLine("for (int i = 0; i < target.Count; i++)");
					methodCode.AddLine("{");
					methodCode.AddLine("var element = (" + fullTypeName + ")target[i];");
					methodCode.AddCodeBlock(codeBlock);
					methodCode.AddLine("}");
				}
				SaveId saveId = containerDefinition.SaveId;
				TaleWorlds.Library.StringWriter stringWriter = new TaleWorlds.Library.StringWriter();
				saveId.WriteTo(stringWriter);
				string text = (flag ? "true" : "false");
				_managerMethod.AddLine("var saveId" + _delegateCount + " = global::TaleWorlds.SaveSystem.Definition.SaveId.ReadSaveIdFrom(new global::TaleWorlds.Library.StringReader(\"" + stringWriter.Data + "\"));");
				_managerMethod.AddLine("var typeDefinition" + _delegateCount + " =  (global::TaleWorlds.SaveSystem.Definition.ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId" + _delegateCount + ");");
				_managerMethod.AddLine("TaleWorlds.SaveSystem.Definition.CollectObjectsDelegate d" + _delegateCount + " = " + methodCode.Name + ";");
				_managerMethod.AddLine("typeDefinition" + _delegateCount + ".InitializeForAutoGeneration(d" + _delegateCount + ", " + text + ");");
				_managerMethod.AddLine("");
				_delegateCount++;
				_managerClass.AddMethod(methodCode);
				_containerNumber++;
			}
		}

		private void GenerateForArray(ContainerDefinition containerDefinition)
		{
			Type type = containerDefinition.Type;
			Type elementType = type.GetElementType();
			bool flag = CheckIfPrimitiveOrPrimiteHolderStruct(elementType);
			CodeBlock codeBlock = new CodeBlock();
			AddCodeForType(codeBlock, elementType, "element");
			if (elementType != typeof(object))
			{
				MethodCode methodCode = new MethodCode();
				methodCode.IsStatic = true;
				methodCode.AccessModifier = MethodCodeAccessModifier.Private;
				methodCode.Comment = "//" + type.FullName;
				methodCode.Name = "AutoGeneratedStaticCollectObjectsForArray" + _containerNumber;
				methodCode.MethodSignature = "(object o, global::System.Collections.Generic.List<object> collectedObjects)";
				if (flag)
				{
					methodCode.AddLine("//Got no child, type: " + type.FullName);
				}
				else
				{
					string fullTypeName = GetFullTypeName(type);
					methodCode.AddLine("//Builtin type in dot net: " + type.FullName);
					methodCode.AddLine("var target = (global::" + fullTypeName + ")o;");
					methodCode.AddLine("");
					methodCode.AddLine("for (int i = 0; i < target.Length; i++)");
					methodCode.AddLine("{");
					methodCode.AddLine("var element = target[i];");
					methodCode.AddLine("");
					methodCode.AddCodeBlock(codeBlock);
					methodCode.AddLine("}");
				}
				SaveId saveId = containerDefinition.SaveId;
				TaleWorlds.Library.StringWriter stringWriter = new TaleWorlds.Library.StringWriter();
				saveId.WriteTo(stringWriter);
				string text = (flag ? "true" : "false");
				_managerMethod.AddLine("var saveId" + _delegateCount + " = global::TaleWorlds.SaveSystem.Definition.SaveId.ReadSaveIdFrom(new global::TaleWorlds.Library.StringReader(\"" + stringWriter.Data + "\"));");
				_managerMethod.AddLine("var typeDefinition" + _delegateCount + " =  (global::TaleWorlds.SaveSystem.Definition.ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId" + _delegateCount + ");");
				_managerMethod.AddLine("TaleWorlds.SaveSystem.Definition.CollectObjectsDelegate d" + _delegateCount + " = " + methodCode.Name + ";");
				_managerMethod.AddLine("typeDefinition" + _delegateCount + ".InitializeForAutoGeneration(d" + _delegateCount + ", " + text + ");");
				_managerMethod.AddLine("");
				_delegateCount++;
				_managerClass.AddMethod(methodCode);
				_containerNumber++;
			}
		}

		private void GenerateForQueue(ContainerDefinition containerDefinition)
		{
			Type type = containerDefinition.Type;
			Type type2 = type.GetGenericArguments()[0];
			if (CheckIfPrimitiveOrPrimiteHolderStruct(type2))
			{
				MethodCode methodCode = new MethodCode();
				methodCode.IsStatic = true;
				methodCode.AccessModifier = MethodCodeAccessModifier.Private;
				methodCode.Comment = "//" + type.FullName;
				methodCode.Name = "AutoGeneratedStaticCollectObjectsForQueue" + _containerNumber;
				methodCode.MethodSignature = "(object o, global::System.Collections.Generic.List<object> collectedObjects)";
				methodCode.AddLine("//Got no child, type: " + type.FullName);
				SaveId saveId = containerDefinition.SaveId;
				TaleWorlds.Library.StringWriter stringWriter = new TaleWorlds.Library.StringWriter();
				saveId.WriteTo(stringWriter);
				_managerMethod.AddLine("var saveId" + _delegateCount + " = global::TaleWorlds.SaveSystem.Definition.SaveId.ReadSaveIdFrom(new global::TaleWorlds.Library.StringReader(\"" + stringWriter.Data + "\"));");
				_managerMethod.AddLine("var typeDefinition" + _delegateCount + " =  (global::TaleWorlds.SaveSystem.Definition.ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId" + _delegateCount + ");");
				_managerMethod.AddLine("TaleWorlds.SaveSystem.Definition.CollectObjectsDelegate d" + _delegateCount + " = " + methodCode.Name + ";");
				_managerMethod.AddLine("typeDefinition" + _delegateCount + ".InitializeForAutoGeneration(d" + _delegateCount + ", true);");
				_managerMethod.AddLine("");
				_delegateCount++;
				_managerClass.AddMethod(methodCode);
				_containerNumber++;
			}
		}

		private void GenerateForDictionary(ContainerDefinition containerDefinition)
		{
			Type type = containerDefinition.Type;
			Type type2 = type.GetGenericArguments()[0];
			Type type3 = type.GetGenericArguments()[1];
			bool num = CheckIfPrimitiveOrPrimiteHolderStruct(type2);
			bool flag = CheckIfPrimitiveOrPrimiteHolderStruct(type3);
			TypeDefinition structDefinition = _definitionContext.GetStructDefinition(type2);
			TypeDefinition structDefinition2 = _definitionContext.GetStructDefinition(type3);
			bool flag2 = num && flag;
			if ((!num && structDefinition == null) || (!flag && structDefinition2 == null) || !(type2 != typeof(object)) || !(type3 != typeof(object)))
			{
				return;
			}
			MethodCode methodCode = new MethodCode();
			methodCode.IsStatic = true;
			methodCode.AccessModifier = MethodCodeAccessModifier.Private;
			methodCode.Comment = "//" + type.FullName;
			methodCode.Name = "AutoGeneratedStaticCollectObjectsForDictionary" + _containerNumber;
			methodCode.MethodSignature = "(object o, global::System.Collections.Generic.List<object> collectedObjects)";
			if (flag2)
			{
				methodCode.AddLine("//Got no child, type: " + type.FullName);
			}
			else
			{
				methodCode.AddLine("var target = (global::System.Collections.IDictionary)o;");
				methodCode.AddLine("");
				if (structDefinition != null)
				{
					string fullTypeName = GetFullTypeName(type2);
					methodCode.AddLine("foreach (var key in target.Keys)");
					methodCode.AddLine("{");
					string usableTypeName = GetUsableTypeName(type2);
					methodCode.AddLine("global::" + fullTypeName + ".AutoGeneratedStaticCollectObjects" + usableTypeName + "(key, collectedObjects);");
					methodCode.AddLine("}");
				}
				methodCode.AddLine("");
				if (structDefinition2 != null)
				{
					string fullTypeName2 = GetFullTypeName(type3);
					methodCode.AddLine("foreach (var value in target.Values)");
					methodCode.AddLine("{");
					string usableTypeName2 = GetUsableTypeName(type3);
					methodCode.AddLine("global::" + fullTypeName2 + ".AutoGeneratedStaticCollectObjects" + usableTypeName2 + "(value, collectedObjects);");
					methodCode.AddLine("}");
				}
			}
			SaveId saveId = containerDefinition.SaveId;
			TaleWorlds.Library.StringWriter stringWriter = new TaleWorlds.Library.StringWriter();
			saveId.WriteTo(stringWriter);
			string text = (flag2 ? "true" : "false");
			_managerMethod.AddLine("var saveId" + _delegateCount + " = global::TaleWorlds.SaveSystem.Definition.SaveId.ReadSaveIdFrom(new global::TaleWorlds.Library.StringReader(\"" + stringWriter.Data + "\"));");
			_managerMethod.AddLine("var typeDefinition" + _delegateCount + " =  (global::TaleWorlds.SaveSystem.Definition.ContainerDefinition)definitionContext.TryGetTypeDefinition(saveId" + _delegateCount + ");");
			_managerMethod.AddLine("TaleWorlds.SaveSystem.Definition.CollectObjectsDelegate d" + _delegateCount + " = " + methodCode.Name + ";");
			_managerMethod.AddLine("typeDefinition" + _delegateCount + ".InitializeForAutoGeneration(d" + _delegateCount + ", " + text + ");");
			_managerMethod.AddLine("");
			_delegateCount++;
			_managerClass.AddMethod(methodCode);
			_containerNumber++;
		}

		public void Generate()
		{
			NamespaceCode namespaceCode = _codeGenerationContext.FindOrCreateNamespace(DefaultNamespace);
			ClassCode classCode = new ClassCode();
			classCode.AccessModifier = ClassCodeAccessModifier.Internal;
			classCode.Name = "AutoGeneratedSaveManager";
			classCode.AddInterface("global::TaleWorlds.SaveSystem.Definition.IAutoGeneratedSaveManager");
			MethodCode methodCode = new MethodCode
			{
				IsStatic = false,
				AccessModifier = MethodCodeAccessModifier.Public,
				Name = "Initialize",
				MethodSignature = "(global::TaleWorlds.SaveSystem.Definition.DefinitionContext definitionContext)"
			};
			classCode.AddMethod(methodCode);
			_managerMethod = methodCode;
			_managerClass = classCode;
			namespaceCode.AddClass(classCode);
			foreach (TypeDefinition definition in _definitions)
			{
				GenerateForClassOrStruct(definition);
			}
			foreach (TypeDefinition structDefinition in _structDefinitions)
			{
				GenerateForClassOrStruct(structDefinition);
			}
			foreach (ContainerDefinition containerDefinition in _containerDefinitions)
			{
				if (containerDefinition.Type.IsContainer(out var containerType))
				{
					switch (containerType)
					{
					case ContainerType.List:
					case ContainerType.CustomList:
					case ContainerType.CustomReadOnlyList:
						GenerateForList(containerDefinition);
						break;
					case ContainerType.Dictionary:
						GenerateForDictionary(containerDefinition);
						break;
					case ContainerType.Array:
						GenerateForArray(containerDefinition);
						break;
					case ContainerType.Queue:
						GenerateForQueue(containerDefinition);
						break;
					}
				}
			}
		}

		public string GenerateText()
		{
			CodeGenerationFile codeGenerationFile = new CodeGenerationFile();
			_codeGenerationContext.GenerateInto(codeGenerationFile);
			return codeGenerationFile.GenerateText();
		}

		internal void AddContainerDefinition(ContainerDefinition containerDefinition)
		{
			_containerDefinitions.Add(containerDefinition);
		}
	}
	public abstract class SaveId
	{
		public abstract string GetStringId();

		public override int GetHashCode()
		{
			return GetStringId().GetHashCode();
		}

		public override bool Equals(object obj)
		{
			if (obj == null)
			{
				return false;
			}
			if (obj.GetType() != GetType())
			{
				return false;
			}
			return GetStringId() == ((SaveId)obj).GetStringId();
		}

		public abstract void WriteTo(IWriter writer);

		public static SaveId ReadSaveIdFrom(IReader reader)
		{
			byte b = reader.ReadByte();
			SaveId result = null;
			switch (b)
			{
			case 0:
				result = TypeSaveId.ReadFrom(reader);
				break;
			case 1:
				result = GenericSaveId.ReadFrom(reader);
				break;
			case 2:
				result = ContainerSaveId.ReadFrom(reader);
				break;
			}
			return result;
		}

		public abstract int GetSizeInBytes();
	}
	internal class StructDefinition : TypeDefinition
	{
		public StructDefinition(Type type, int saveId)
			: this(type, saveId, null)
		{
		}

		public StructDefinition(Type type, int saveId, IObjectResolver objectResolver)
			: base(type, saveId, objectResolver)
		{
		}
	}
	public class TypeDefinition : TypeDefinitionBase
	{
		private Dictionary<MemberTypeId, PropertyDefinition> _properties;

		private Dictionary<MemberTypeId, FieldDefinition> _fields;

		private List<string> _errors;

		private List<MethodInfo> _initializationCallbacks;

		private List<MethodInfo> _lateInitializationCallbacks;

		private bool _isClass;

		private readonly IObjectResolver _objectResolver;

		public List<MemberDefinition> MemberDefinitions { get; private set; }

		public IEnumerable<MethodInfo> InitializationCallbacks => _initializationCallbacks;

		public IEnumerable<MethodInfo> LateInitializationCallbacks => _lateInitializationCallbacks;

		public IEnumerable<string> Errors => _errors.AsReadOnly();

		public bool IsClassDefinition => _isClass;

		public List<CustomField> CustomFields { get; private set; }

		public CollectObjectsDelegate CollectObjectsMethod { get; private set; }

		public Dictionary<MemberTypeId, PropertyDefinition>.ValueCollection PropertyDefinitions => _properties.Values;

		public Dictionary<MemberTypeId, FieldDefinition>.ValueCollection FieldDefinitions => _fields.Values;

		public TypeDefinition(Type type, SaveId saveId, IObjectResolver objectResolver)
			: base(type, saveId)
		{
			_isClass = base.Type.IsClass;
			_errors = new List<string>();
			_properties = new Dictionary<MemberTypeId, PropertyDefinition>();
			_fields = new Dictionary<MemberTypeId, FieldDefinition>();
			MemberDefinitions = new List<MemberDefinition>();
			CustomFields = new List<CustomField>();
			_initializationCallbacks = new List<MethodInfo>();
			_lateInitializationCallbacks = new List<MethodInfo>();
			_objectResolver = objectResolver;
		}

		public TypeDefinition(Type type, int saveId, IObjectResolver objectResolver)
			: this(type, new TypeSaveId(saveId), objectResolver)
		{
		}

		public bool CheckIfRequiresAdvancedResolving(object originalObject)
		{
			if (_objectResolver != null)
			{
				return _objectResolver.CheckIfRequiresAdvancedResolving(originalObject);
			}
			return false;
		}

		public object ResolveObject(object originalObject)
		{
			if (_objectResolver != null)
			{
				return _objectResolver.ResolveObject(originalObject);
			}
			return originalObject;
		}

		public object AdvancedResolveObject(object originalObject, MetaData metaData, ObjectLoadData objectLoadData)
		{
			if (_objectResolver != null)
			{
				return _objectResolver.AdvancedResolveObject(originalObject, metaData, objectLoadData);
			}
			return originalObject;
		}

		public void CollectInitializationCallbacks()
		{
			Type type = base.Type;
			while (type != typeof(object))
			{
				MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo in methods)
				{
					if (methodInfo.DeclaringType == type)
					{
						if (methodInfo.GetCustomAttributesSafe(typeof(LoadInitializationCallback)).ToArray().Length != 0 && !_initializationCallbacks.Contains(methodInfo))
						{
							_initializationCallbacks.Insert(0, methodInfo);
						}
						if (methodInfo.GetCustomAttributesSafe(typeof(LateLoadInitializationCallback)).ToArray().Length != 0 && !_lateInitializationCallbacks.Contains(methodInfo))
						{
							_lateInitializationCallbacks.Insert(0, methodInfo);
						}
					}
				}
				type = type.BaseType;
			}
		}

		public void CollectProperties()
		{
			PropertyInfo[] properties = base.Type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (PropertyInfo propertyInfo in properties)
			{
				Attribute[] array = propertyInfo.GetCustomAttributesSafe(typeof(SaveablePropertyAttribute)).ToArray();
				if (array.Length != 0)
				{
					SaveablePropertyAttribute saveablePropertyAttribute = (SaveablePropertyAttribute)array[0];
					byte classLevel = TypeDefinitionBase.GetClassLevel(propertyInfo.DeclaringType);
					MemberTypeId memberTypeId = new MemberTypeId(classLevel, saveablePropertyAttribute.LocalSaveId);
					PropertyDefinition propertyDefinition = new PropertyDefinition(propertyInfo, memberTypeId);
					if (_properties.ContainsKey(memberTypeId))
					{
						_errors.Add(string.Concat("SaveId ", memberTypeId, " of property ", propertyDefinition.PropertyInfo.Name, " is already defined in type ", base.Type.FullName));
					}
					else
					{
						_properties.Add(memberTypeId, propertyDefinition);
						MemberDefinitions.Add(propertyDefinition);
					}
				}
			}
		}

		private static IEnumerable<FieldInfo> GetFieldsOfType(Type type)
		{
			FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo[] array = fields;
			foreach (FieldInfo fieldInfo in array)
			{
				if (!fieldInfo.IsPrivate)
				{
					yield return fieldInfo;
				}
			}
			Type typeToCheck = type;
			while (typeToCheck != typeof(object))
			{
				FieldInfo[] fields2 = typeToCheck.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
				array = fields2;
				foreach (FieldInfo fieldInfo2 in array)
				{
					if (fieldInfo2.IsPrivate)
					{
						yield return fieldInfo2;
					}
				}
				typeToCheck = typeToCheck.BaseType;
			}
		}

		public void CollectFields()
		{
			FieldInfo[] array = GetFieldsOfType(base.Type).ToArray();
			foreach (FieldInfo fieldInfo in array)
			{
				Attribute[] array2 = fieldInfo.GetCustomAttributesSafe(typeof(SaveableFieldAttribute)).ToArray();
				if (array2.Length != 0)
				{
					SaveableFieldAttribute saveableFieldAttribute = (SaveableFieldAttribute)array2[0];
					byte classLevel = TypeDefinitionBase.GetClassLevel(fieldInfo.DeclaringType);
					MemberTypeId memberTypeId = new MemberTypeId(classLevel, saveableFieldAttribute.LocalSaveId);
					FieldDefinition fieldDefinition = new FieldDefinition(fieldInfo, memberTypeId);
					if (_fields.ContainsKey(memberTypeId))
					{
						_errors.Add(string.Concat("SaveId ", memberTypeId, " of field ", fieldDefinition.FieldInfo, " is already defined in type ", base.Type.FullName));
					}
					else
					{
						_fields.Add(memberTypeId, fieldDefinition);
						MemberDefinitions.Add(fieldDefinition);
					}
				}
			}
			foreach (CustomField customField in CustomFields)
			{
				string name = customField.Name;
				short saveId = customField.SaveId;
				FieldInfo? field = base.Type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				byte classLevel2 = TypeDefinitionBase.GetClassLevel(field.DeclaringType);
				MemberTypeId memberTypeId2 = new MemberTypeId(classLevel2, saveId);
				FieldDefinition fieldDefinition2 = new FieldDefinition(field, memberTypeId2);
				if (_fields.ContainsKey(memberTypeId2))
				{
					_errors.Add(string.Concat("SaveId ", memberTypeId2, " of field ", fieldDefinition2.FieldInfo, " is already defined in type ", base.Type.FullName));
				}
				else
				{
					_fields.Add(memberTypeId2, fieldDefinition2);
					MemberDefinitions.Add(fieldDefinition2);
				}
			}
		}

		public void AddCustomField(string fieldName, short saveId)
		{
			CustomFields.Add(new CustomField(fieldName, saveId));
		}

		public PropertyDefinition GetPropertyDefinitionWithId(MemberTypeId id)
		{
			_properties.TryGetValue(id, out var value);
			return value;
		}

		public FieldDefinition GetFieldDefinitionWithId(MemberTypeId id)
		{
			_fields.TryGetValue(id, out var value);
			return value;
		}

		public void InitializeForAutoGeneration(CollectObjectsDelegate collectObjectsDelegate)
		{
			CollectObjectsMethod = collectObjectsDelegate;
		}
	}
	public class CustomField
	{
		public string Name { get; private set; }

		public short SaveId { get; private set; }

		public CustomField(string name, short saveId)
		{
			Name = name;
			SaveId = saveId;
		}
	}
	public class TypeDefinitionBase
	{
		public SaveId SaveId { get; private set; }

		public Type Type { get; private set; }

		public byte TypeLevel { get; private set; }

		protected TypeDefinitionBase(Type type, SaveId saveId)
		{
			Type = type;
			SaveId = saveId;
			TypeLevel = GetClassLevel(type);
		}

		public static byte GetClassLevel(Type type)
		{
			byte b = 1;
			if (type.IsClass)
			{
				Type type2 = type;
				while (type2 != typeof(object))
				{
					b++;
					type2 = type2.BaseType;
				}
			}
			return b;
		}
	}
	public class TypeSaveId : SaveId
	{
		private readonly string _stringId;

		public int Id { get; private set; }

		public TypeSaveId(int id)
		{
			Id = id;
			_stringId = Id.ToString();
		}

		public override string GetStringId()
		{
			return _stringId;
		}

		public override void WriteTo(IWriter writer)
		{
			writer.WriteByte(0);
			writer.WriteInt(Id);
		}

		public static TypeSaveId ReadFrom(IReader reader)
		{
			return new TypeSaveId(reader.ReadInt());
		}

		public override int GetSizeInBytes()
		{
			return 5;
		}
	}
}
