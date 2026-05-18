using System;
using TaleWorlds.Library;

namespace Coop.Game.Persistence
{
	// Token: 0x0200007D RID: 125
	public class Compare
	{
		// Token: 0x06000243 RID: 579 RVA: 0x00009280 File Offset: 0x00007480
		public static bool CoordinatesEqual(float a, float b)
		{
			return Math.Abs(a - b) < 0.001f;
		}

		// Token: 0x06000244 RID: 580 RVA: 0x000092A4 File Offset: 0x000074A4
		public static bool CoordinatesEqual(Vec2 a, Vec2 b)
		{
			return Compare.CoordinatesEqual(a.X, b.X) && Compare.CoordinatesEqual(a.Y, b.Y);
		}

		// Token: 0x06000245 RID: 581 RVA: 0x000092E4 File Offset: 0x000074E4
		public static bool Equals(Type t, object a, object b)
		{
			bool flag = t == typeof(Vec2);
			bool flag2;
			if (flag)
			{
				flag2 = Compare.CoordinatesEqual((Vec2)a, (Vec2)b);
			}
			else
			{
				flag2 = a.Equals(b);
			}
			return flag2;
		}

		// Token: 0x0400013A RID: 314
		public const float COORDINATE_PRECISION = 0.001f;
	}
}
