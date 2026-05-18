using System;
using System.IO;

namespace Coop.Network
{
	public class ByteWriter
	{
		public ByteWriter()
		{
			this.stream = new MemoryStream();
			this.Binary = new BinaryWriter(this.stream);
		}

		public byte[] ToArray()
		{
			return this.stream.ToArray();
		}

		public readonly BinaryWriter Binary;

		private readonly MemoryStream stream;
	}
}
