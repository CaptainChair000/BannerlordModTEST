using System;
using System.Collections.Generic;
using System.Threading;
using Coop.Common;

namespace Coop.Game
{
	internal class GameLoopRunner : IUpdateable
	{
		private GameLoopRunner()
		{
		}

		public static GameLoopRunner Instance
		{
			get
			{
				return GameLoopRunner.instance.Value;
			}
		}

		public void Update(TimeSpan frameTime)
		{
			bool flag = Thread.CurrentThread.ManagedThreadId != GameLoopRunner.Instance.gameLoopThreadId;
			if (flag)
			{
				throw new ArgumentException("Wrong thread!");
			}
			List<ValueTuple<Action, EventWaitHandle>> list = new List<ValueTuple<Action, EventWaitHandle>>();
			lock (this.queueLock)
			{
				list.AddRange(this.queue);
				this.queue.Clear();
			}
			foreach (ValueTuple<Action, EventWaitHandle> valueTuple in list)
			{
				valueTuple.Item1();
				EventWaitHandle item = valueTuple.Item2;
				if (item != null)
				{
					item.Set();
				}
			}
		}

		public static void RunOnMainThread(Action action, bool bBlocking = true)
		{
			bool flag = Thread.CurrentThread.ManagedThreadId == GameLoopRunner.Instance.gameLoopThreadId;
			if (flag)
			{
				action();
			}
			else
			{
				EventWaitHandle eventWaitHandle = (bBlocking ? new EventWaitHandle(false, EventResetMode.ManualReset) : null);
				object queueLock = Instance.queueLock;
				lock (queueLock)
				{
					Instance.queue.Add((action, eventWaitHandle));
				}
				if (eventWaitHandle != null)
				{
					eventWaitHandle.WaitOne();
				}
			}
		}

		public void SetGameLoopThread()
		{
			this.gameLoopThreadId = Thread.CurrentThread.ManagedThreadId;
		}

		private static readonly Lazy<GameLoopRunner> instance = new Lazy<GameLoopRunner>(() => new GameLoopRunner());

		private readonly List<ValueTuple<Action, EventWaitHandle>> queue = new List<ValueTuple<Action, EventWaitHandle>>();

		private readonly object queueLock = new object();

		private int gameLoopThreadId;
	}
}
