using System;
using System.Diagnostics;
using System.Threading;

namespace Coop.Common
{
	public class FrameLimiter
	{
		public FrameLimiter(TimeSpan targetFrameTime)
		{
			this.targetTicksPerFrame = targetFrameTime.Ticks;
			this.timer = Stopwatch.StartNew();
			bool flag = targetFrameTime == TimeSpan.Zero;
			if (flag)
			{
				this.waitUntilTick = delegate(long tick)
				{
				};
			}
			else
			{
				bool flag2 = targetFrameTime > TimeSpan.FromMilliseconds(1.0);
				if (flag2)
				{
					this.waitUntilTick = delegate(long tick)
					{
						TimeSpan timeSpan = TimeSpan.FromTicks(tick) - this.timer.Elapsed;
						bool flag3 = timeSpan > TimeSpan.Zero;
						if (flag3)
						{
							Thread.Sleep(timeSpan);
						}
					};
				}
				else
				{
					this.waitUntilTick = delegate(long tick)
					{
						SpinWait.SpinUntil(() => this.timer.ElapsedTicks >= tick);
					};
				}
			}
			this.avg = new MovingAverage(32);
		}

		public void Throttle()
		{
			long ticks = this.timer.Elapsed.Ticks;
			double num = this.avg.Push(ticks);
			bool flag = num < (double)this.targetTicksPerFrame;
			if (flag)
			{
				this.waitUntilTick(ticks + (this.targetTicksPerFrame - (long)num));
			}
			this.LastFrameTime = this.timer.Elapsed;
			this.timer.Restart();
		}

		private readonly MovingAverage avg;

		private readonly long targetTicksPerFrame;

		private readonly Stopwatch timer;

		private readonly Action<long> waitUntilTick;

		public TimeSpan LastFrameTime;
	}
}
