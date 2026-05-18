using System;
using System.IO;

namespace Coop.Network
{
	public class PacketReader
	{
		public bool Done { get; private set; }

		public static Protocol.EPacket DecodePacketType(byte header)
		{
			return (Protocol.EPacket)(header & 63);
		}

		public Packet Read(ByteReader reader)
		{
			byte b = reader.Binary.ReadByte();
			Protocol.EPacket epacket = PacketReader.DecodePacketType(b);
			int num = reader.Binary.ReadInt32();
			bool flag = (b & 64) > 0;
			Packet packet;
			if (flag)
			{
				bool flag2 = this.fragmentedBuffer == null;
				if (flag2)
				{
					this.fragmentedStream = new MemoryStream();
					this.fragmentedBuffer = new BinaryWriter(this.fragmentedStream);
				}
				this.fragmentedBuffer.Write(reader.Binary.ReadBytes(num));
				packet = null;
			}
			else
			{
				bool flag3 = (b & 128) > 0;
				if (flag3)
				{
					bool flag4 = this.fragmentedBuffer == null;
					if (flag4)
					{
						throw new PacketSerializingException(string.Format("Package ({0}) was flagged as END of a fragmented packet: got no START.", epacket));
					}
					this.fragmentedBuffer.Write(reader.Binary.ReadBytes(num));
					this.Done = true;
					packet = new Packet(epacket, this.fragmentedStream);
				}
				else
				{
					this.Done = true;
					packet = new Packet(epacket, reader.Binary.ReadBytes(num));
				}
			}
			return packet;
		}

		private BinaryWriter fragmentedBuffer;

		private MemoryStream fragmentedStream;
	}
}
