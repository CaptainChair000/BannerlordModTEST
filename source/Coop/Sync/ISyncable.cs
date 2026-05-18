using System;
using JetBrains.Annotations;

namespace Coop.Sync
{
	public interface ISyncable
	{
		void SetSyncHandler([NotNull] object syncableInstance, Action<object> action);

		void RemoveSyncHandler([NotNull] object syncableInstance);

		[CanBeNull]
		Action<object> GetSyncHandler([NotNull] object syncableInstance);

		object Get(object target);

		void Set(object target, object value);
	}
}
