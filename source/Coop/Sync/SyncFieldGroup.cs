using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JetBrains.Annotations;
using NLog;

namespace Coop.Sync
{
	public class SyncFieldGroup<TTarget, TGroup> : ISyncable where TGroup : IEnumerable<object>
	{
		public SyncFieldGroup(IEnumerable<SyncField> fields)
		{
			this.fields = fields;
			this.constructor = typeof(TGroup).GetConstructor(new Type[] { typeof(IEnumerable<object>) });
			bool flag = this.constructor == null;
			if (flag)
			{
				throw new ArgumentException(string.Format("{0} has no matching constructor.", typeof(TGroup)));
			}
		}

		public void SetSyncHandler([NotNull] object syncableInstance, Action<object> action)
		{
			bool flag = this.syncHandlers.ContainsKey(syncableInstance);
			if (flag)
			{
				Logger.Warn("[COOP] Replacing existing sync handler for {group}.", this);
				this.syncHandlers[syncableInstance] = action;
				return;
			}
			this.syncHandlers.Add(syncableInstance, action);
		}

		public void RemoveSyncHandler([NotNull] object syncableInstance)
		{
			this.syncHandlers.Remove(syncableInstance);
		}

		[CanBeNull]
		public Action<object> GetSyncHandler([NotNull] object syncableInstance)
		{
			Action<object> action;
			return this.syncHandlers.TryGetValue(syncableInstance, out action) ? action : null;
		}

		public object Get(object target)
		{
			return this.GetTyped(target);
		}

		public void Set(object target, object value)
		{
			this.SetTyped((TTarget)((object)target), (TGroup)((object)value));
		}

		public TGroup GetTyped(object target)
		{
			return (TGroup)((object)this.constructor.Invoke(new object[] { this.fields.Select((SyncField i) => i.Get(target)) }));
		}

		public void SetTyped(TTarget target, TGroup group)
		{
			var enumerable = this.fields.Zip(group, (SyncField field, object value) => new
			{
				Field = field,
				Value = value
			});
			foreach (var item in enumerable)
			{
				item.Field.Set(target, item.Value);
			}
		}

		private readonly ConstructorInfo constructor;

		private readonly IEnumerable<SyncField> fields;

		private readonly Dictionary<object, Action<object>> syncHandlers = new Dictionary<object, Action<object>>();

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
