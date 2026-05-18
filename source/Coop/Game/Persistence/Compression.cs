using System;
using RailgunNet.System.Encoding;
using RailgunNet.System.Encoding.Compressors;
using TaleWorlds.Library;

namespace Coop.Game.Persistence
{
	public class Compression
	{
		public class Coordinate2d
		{
			public Coordinate2d()
			{
				this.compressor = new RailFloatCompressor(0f, 1500f, 0.000100000005f);
			}

			[Encoder]
			public void Write(RailBitBuffer buffer, Vec2 coord)
			{
				buffer.WriteFloat(this.compressor, coord.X);
				buffer.WriteFloat(this.compressor, coord.Y);
			}

			[Decoder]
			public Vec2 Read(RailBitBuffer buffer)
			{
				return new Vec2(buffer.ReadFloat(this.compressor), buffer.ReadFloat(this.compressor));
			}

			private readonly RailFloatCompressor compressor;
		}
	}
}
