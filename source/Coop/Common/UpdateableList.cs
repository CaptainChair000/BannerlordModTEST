using System;
using System.Collections.Generic;

namespace Coop.Common
{
	public class UpdateableList
	{
		public UpdateableList()
		{
			this.updateables = new List<IUpdateable>();
		}

		public void UpdateAll(TimeSpan frameTime)
		{
			object @lock = this.lockObj;
			lock (@lock)
			{
				this.updateables.ForEach(delegate(IUpdateable updateable)
				{
					updateable.Update(frameTime);
				});
			}
		}

		public void Add(IUpdateable updateable)
		{
			object @lock = this.lockObj;
			lock (@lock)
			{
				bool flag2 = this.updateables.Contains(updateable);
				if (flag2)
				{
					throw new ArgumentException(string.Format("duplicate entry for {0}.", updateable));
				}
				this.updateables.Add(updateable);
			}
		}

		public void Remove(IUpdateable updateable)
		{
			object @lock = this.lockObj;
			lock (@lock)
			{
				this.updateables.Remove(updateable);
			}
		}

		private readonly object lockObj = new object();

		private readonly List<IUpdateable> updateables;
	}
}
