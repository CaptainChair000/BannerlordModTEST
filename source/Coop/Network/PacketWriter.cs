using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Coop.Network
{
	public class PacketWriter
	{
		public PacketWriter(Packet packet)
		{
			this.packet = packet;
		}

		public bool Done { get; private set; }

		private byte HeaderByte
		{
			get
			{
				return PacketWriter.EncodePacketType(this.packet.Type);
			}
		}

		public static byte EncodePacketType(Protocol.EPacket eType)
		{
			return (byte)(Convert.ToByte(eType) & 63);
		}

		public void Write(BinaryWriter writer)
		{
			this.Write(writer, this.packet.Length);
		}

		public void Write(BinaryWriter writer, int iNumberOfBytes)
		{
			int num = 5 + Math.Min(this.packet.Payload.Count, 1);
			bool flag = iNumberOfBytes < num;
			if (flag)
			{
				throw new PacketSerializingException(string.Format("Requested fragment size of {0} is too small to fit meta data & payload.", iNumberOfBytes));
			}
			bool done = this.Done;
			if (done)
			{
				throw new PacketSerializingException("Package was already completely serialized to a writer.");
			}
			Type type = typeof(PacketWriter);
			foreach (MethodInfo methodInfo in AccessTools.GetDeclaredMethods(type))
			{
				// do nothing
			}
			bool flag2 = this.numberOfWrittenPayloadBytes == 0;
			byte b;
			int num2;
			if (flag2)
			{
				bool flag3 = this.packet.Length <= iNumberOfBytes;
				if (flag3)
				{
					b = this.HeaderByte;
					num2 = this.packet.Payload.Count;
				}
				else
				{
					b = (byte)(this.HeaderByte | 64);
					num2 = iNumberOfBytes - 5;
				}
			}
			else
			{
				num2 = Math.Min(iNumberOfBytes - 5, this.packet.Payload.Count - this.numberOfWrittenPayloadBytes);
				bool flag4 = num2 + this.numberOfWrittenPayloadBytes >= this.packet.Payload.Count;
				b = (byte)(this.HeaderByte | (flag4 ? 128 : 64));
			}
			writer.Write(b);
			writer.Write(num2);
			writer.Write(this.packet.Payload.ToArray<byte>(), this.numberOfWrittenPayloadBytes, num2);
			this.numberOfWrittenPayloadBytes += num2;
			this.Done = this.numberOfWrittenPayloadBytes >= this.packet.Payload.Count;
		}

		private readonly Packet packet;

		private int numberOfWrittenPayloadBytes;
	}
}
