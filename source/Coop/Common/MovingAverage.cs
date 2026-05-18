using System;

namespace Coop.Common
{
	public class MovingAverage
	{
		public MovingAverage(int iSize)
		{
			this.size = iSize;
			this.values = new long[iSize];
			this.count = 0;
			this.front = 0;
			this.back = 0;
			this.Average = 0.0;
		}

		public double Average { get; private set; }

		public double Push(long value)
		{
			bool flag = this.count == this.size;
			if (flag)
			{
				this.Average = (this.Average * (double)this.size - (double)this.values[this.back] + (double)value) / (double)this.size;
				this.values[this.back] = value;
				this.front = this.NextIndex(this.front);
				this.back = this.NextIndex(this.back);
			}
			else
			{
				double num = this.Average * (double)this.count + (double)value;
				int num2 = this.count + 1;
				this.count = num2;
				this.Average = num / (double)num2;
				this.values[this.back] = value;
				this.back = this.NextIndex(this.back);
			}
			return this.Average;
		}

		private int NextIndex(int index)
		{
			return (index + 1) % this.size;
		}

		private readonly int size;

		private readonly long[] values;

		private int back;

		private int count;

		private int front;
	}
}
