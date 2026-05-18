using System;
using System.IO;

namespace Coop.Network
{
	public class ByteReader
	{
		public ByteReader(ArraySegment<byte> buffer)
		{
			this.stream = new MemoryStreamSegment(buffer);
			this.Binary = new BinaryReader(this.stream);
		}

		public ByteReader(MemoryStream stream)
		{
			this.stream = stream;
			this.Binary = new BinaryReader(this.stream);
		}

		public long RemainingBytes
		{
			get
			{
				return this.stream.Length - this.stream.Position;
			}
		}

		public byte[] ToArray()
		{
			return this.stream.ToArray();
		}

		public byte PeekByte()
		{
			byte b = Convert.ToByte(this.stream.ReadByte());
			this.stream.Position -= 1L;
			return b;
		}

		public readonly BinaryReader Binary;

		private readonly MemoryStream stream;
	}
}
