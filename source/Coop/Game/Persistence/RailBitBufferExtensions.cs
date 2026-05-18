using System;
using RailgunNet.System.Encoding;
using TaleWorlds.CampaignSystem;

namespace Coop.Game.Persistence
{
	// Token: 0x02000099 RID: 153
	public static class RailBitBufferExtensions
	{
		// Token: 0x060002C0 RID: 704 RVA: 0x0000ADEA File Offset: 0x00008FEA
		[Encoder]
		public static void Encode(this RailBitBuffer buffer, CampaignTimeControlMode mode)
		{
			buffer.WriteByte((byte)mode);
		}

		// Token: 0x060002C1 RID: 705 RVA: 0x0000ADF8 File Offset: 0x00008FF8
		[Decoder]
		public static CampaignTimeControlMode DecodeTimeControlMode(this RailBitBuffer buffer)
		{
			return (CampaignTimeControlMode)buffer.ReadByte();
		}

		// Token: 0x060002C2 RID: 706 RVA: 0x0000AE10 File Offset: 0x00009010
		[Encoder]
		public static void EncodeString(this RailBitBuffer buffer, string value)
		{
			uint num = (uint)((value != null) ? value.Length : 0);
			buffer.WriteUInt(num);
			bool flag = value != null;
			if (flag)
			{
				foreach (char c in value)
				{
					buffer.WriteUInt((uint)c);
				}
			}
		}

		// Token: 0x060002C3 RID: 707 RVA: 0x0000AE64 File Offset: 0x00009064
		[Decoder]
		public static string DecodeString(this RailBitBuffer buffer)
		{
			uint num = buffer.ReadUInt();
			char[] array = new char[num];
			for (uint num2 = 0U; num2 < num; num2 += 1U)
			{
				array[(int)num2] = (char)buffer.ReadUInt();
			}
			return new string(array);
		}
	}
}
