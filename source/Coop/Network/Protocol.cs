using System;

namespace Coop.Network
{
	public static class Protocol
	{
		public const int Version = 0;

		public enum EPacket : byte
		{
			Client_Hello,
			Client_Info,
			Client_RequestWorldData,
			Client_Joined,
			Server_RequestClientInfo,
			Server_JoinRequestAccepted,
			Server_WorldData,
			Sync,
			KeepAlive,
			Persistence,
			Chat_Message
		}

		public class KeepAlive
		{
			public KeepAlive(int iKeepAliveID)
			{
				this.keepAliveId = iKeepAliveID;
			}

			public byte[] Serialize()
			{
				ByteWriter byteWriter = new ByteWriter();
				byteWriter.Binary.Write(this.keepAliveId);
				return byteWriter.ToArray();
			}

			public static Protocol.KeepAlive Deserialize(ByteReader reader)
			{
				return new Protocol.KeepAlive(reader.Binary.ReadInt32());
			}

			public readonly int keepAliveId;
		}

		public class Client_Hello
		{
			public Client_Hello(int version)
			{
				this.version = version;
			}

			public byte[] Serialize()
			{
				ByteWriter byteWriter = new ByteWriter();
				byteWriter.Binary.Write(this.version);
				return byteWriter.ToArray();
			}

			public static Protocol.Client_Hello Deserialize(ByteReader reader)
			{
				return new Protocol.Client_Hello(reader.Binary.ReadInt32());
			}

			public readonly int version;
		}

		public class Client_Info
		{
			public Client_Info(Player player)
			{
				this.player = player;
			}

			public byte[] Serialize()
			{
				ByteWriter byteWriter = new ByteWriter();
				byteWriter.Binary.Write(this.player.Name);
				return byteWriter.ToArray();
			}

			public static Protocol.Client_Info Deserialize(ByteReader reader)
			{
				return new Protocol.Client_Info(new Player(reader.Binary.ReadString()));
			}

			public readonly Player player;
		}

		public class Client_RequestWorldData
		{
			public byte[] Serialize()
			{
				return new byte[0];
			}

			public static Protocol.Client_RequestWorldData Deserialize(ByteReader reader)
			{
				return new Protocol.Client_RequestWorldData();
			}
		}

		public class Client_Joined
		{
			public byte[] Serialize()
			{
				return new byte[0];
			}

			public static Protocol.Client_Joined Deserialize(ByteReader reader)
			{
				return new Protocol.Client_Joined();
			}
		}

		public class Server_RequestClientInfo
		{
			public byte[] Serialize()
			{
				return new byte[0];
			}

			public static Protocol.Server_RequestClientInfo Deserialize(ByteReader reader)
			{
				return new Protocol.Server_RequestClientInfo();
			}
		}

		public class Server_JoinRequestAccepted
		{
			public byte[] Serialize()
			{
				return new byte[0];
			}

			public static Protocol.Server_JoinRequestAccepted Deserialize(ByteReader reader)
			{
				return new Protocol.Server_JoinRequestAccepted();
			}
		}

		public class Chat_Message
		{
			public Chat_Message(string sender, string message)
			{
				this.sender = sender;
				this.message = message;
				this.timestamp = DateTime.UtcNow.Ticks;
			}

			public byte[] Serialize()
			{
				ByteWriter byteWriter = new ByteWriter();
				byteWriter.Binary.Write(this.sender);
				byteWriter.Binary.Write(this.message);
				byteWriter.Binary.Write(this.timestamp);
				return byteWriter.ToArray();
			}

			public static Protocol.Chat_Message Deserialize(ByteReader reader)
			{
				string sender = reader.Binary.ReadString();
				string message = reader.Binary.ReadString();
				long timestamp = reader.Binary.ReadInt64();
				return new Protocol.Chat_Message(sender, message);
			}

			public readonly string sender;
			public readonly string message;
			public readonly long timestamp;
		}
	}
}
