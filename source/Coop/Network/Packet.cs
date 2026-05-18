using System;
using System.IO;

namespace Coop.Network
{
	public class Packet
	{
		private Packet(Protocol.EPacket eType, ArraySegment<byte> payload)
		{
			this.Type = eType;
			this.Payload = payload;
		}

		public Packet(Protocol.EPacket eType, byte[] payload)
			: this(eType, new ArraySegment<byte>(payload))
		{
		}

		public Packet(Protocol.EPacket eType, MemoryStream stream)
			: this(eType, stream.ToArray())
		{
		}

		public Protocol.EPacket Type { get; }

		public int Length
		{
			get
			{
				return 5 + this.Payload.Count;
			}
		}

		public const int MetaDataLength = 5;

		public const byte BitMaskType = 63;

		public const byte BitMaskFragment_None = 0;

		public const byte BitMaskFragment_More = 64;

		public const byte BitMaskFragment_End = 128;

		public ArraySegment<byte> Payload;
	}
}
