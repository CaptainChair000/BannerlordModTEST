using System;
using System.Collections.Generic;
using System.Reflection;
using Coop.Reflection;
using JetBrains.Annotations;
using NLog;

namespace Coop.Sync
{
	public abstract class SyncField : ISyncable
	{
		public bool IsValid { get; private set; }

		protected SyncField(FieldInfo memberInfo)
		{
			if (memberInfo == null)
			{
				Logger.Warn("[COOP] SyncField: memberInfo is null — sync for this field is disabled (game version mismatch?).");
				this.IsValid = false;
				this.memberInfo = null;
				this.getterLocal = _ => null;
				this.setter = (_, __) => { };
				return;
			}
			this.IsValid = true;
			this.memberInfo = memberInfo;
			this.getterLocal = InvokableFactory.CreateUntypedGetter<object>(memberInfo);
			this.setter = InvokableFactory.CreateUntypedSetter<object>(memberInfo);
		}

		public void SetSyncHandler([NotNull] object syncableInstance, Action<object> action)
		{
			bool flag = this.syncHandlers.ContainsKey(syncableInstance);
			if (flag)
			{
				Logger.Warn("[COOP] Replacing existing sync handler for {field}.", this);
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
			return this.getterLocal(target);
		}

		public void Set(object target, object value)
		{
			if (!this.IsValid) return;
			bool flag = target == null;
			if (!flag)
			{
				this.setter(target, value);
			}
		}

		public override string ToString()
		{
			if (this.memberInfo == null) return "<invalid SyncField>";
			Type declaringType = this.memberInfo.DeclaringType;
			return ((declaringType != null) ? declaringType.Name : null) + "." + this.memberInfo.Name;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private readonly Func<object, object> getterLocal;

		private readonly FieldInfo memberInfo;

		private readonly Action<object, object> setter;

		private readonly Dictionary<object, Action<object>> syncHandlers = new Dictionary<object, Action<object>>();
	}
}
