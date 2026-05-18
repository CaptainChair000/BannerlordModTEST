using System;
using System.Collections.Generic;
using System.Reflection;
using Coop.Game;
using Coop.Reflection;
using HarmonyLib;
using NLog;

namespace Coop.Sync
{
	public static class FieldWatcher
	{
		public static Dictionary<ISyncable, Dictionary<object, BufferedData>> BufferedChanges { get; } = new Dictionary<ISyncable, Dictionary<object, BufferedData>>();

		[ThreadStatic]
		private static int applyingDepth;

		private static void Prefix()
		{
			try
			{
				if (applyingDepth > 0) return;
				FieldWatcher.ActiveFields.Push(null);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] FieldWatcher.Prefix: exception, skipping.");
			}
		}

		public static void Watch(this ISyncable syncable, object target)
		{
			BufferedData bufferedData = null;
			bool flag = FieldWatcher.BufferedChanges.ContainsKey(syncable) && FieldWatcher.BufferedChanges[syncable].TryGetValue(target, out bufferedData);
			object obj;
			if (flag)
			{
				obj = bufferedData.ToSend;
				applyingDepth++;
				try { syncable.Set(target, obj); }
				finally { applyingDepth--; }
			}
			else
			{
				obj = syncable.Get(target);
			}
			FieldWatcher.ActiveFields.Push(new SyncableData(syncable, target, obj));
		}

		private static void Postfix()
		{
			try
			{
				if (applyingDepth > 0) return;
				while (FieldWatcher.ActiveFields.Count > 0)
				{
					SyncableData syncableData = FieldWatcher.ActiveFields.Pop();
					bool flag = syncableData == null;
					if (flag)
					{
						break;
					}
					ISyncable syncable = syncableData.Syncable;
					object obj = syncableData.Syncable.Get(syncableData.Target);
					bool flag2 = !object.Equals(obj, syncableData.Value);
					Dictionary<object, BufferedData> dictionary = FieldWatcher.BufferedChanges.Assert(syncable);
					BufferedData bufferedData;
					bool flag3 = dictionary.TryGetValue(syncableData.Target, out bufferedData);
					if (flag3)
					{
						bool flag4 = flag2 && bufferedData.Sent;
						if (flag4)
						{
							bufferedData.Sent = false;
						}
						bufferedData.ToSend = obj;
						applyingDepth++;
						try { syncable.Set(syncableData.Target, bufferedData.Actual); }
						finally { applyingDepth--; }
					}
					else
					{
						bool flag5 = !flag2;
						if (!flag5)
						{
							dictionary[syncableData.Target] = new BufferedData
							{
								Actual = syncableData.Value,
								ToSend = obj
							};
							applyingDepth++;
							try { syncable.Set(syncableData.Target, syncableData.Value); }
							finally { applyingDepth--; }
						}
					}
				}
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] FieldWatcher.Postfix: exception, clearing stack.");
				// Stack'i temizle — sonraki frame'de tutarsız state kalmasın
				while (FieldWatcher.ActiveFields.Count > 0) FieldWatcher.ActiveFields.Pop();
			}
		}

		public static void ApplyFieldWatcherPatches(Harmony harmony, Type type)
		{
			HarmonyMethod harmonyMethod = new HarmonyMethod(AccessTools.Method(typeof(FieldWatcher), "Prefix", null, null))
			{
				priority = 801
			};
			HarmonyMethod harmonyMethod2 = new HarmonyMethod(AccessTools.Method(typeof(FieldWatcher), "Postfix", null, null))
			{
				priority = -2
			};
			foreach (MethodInfo methodInfo in AccessTools.GetDeclaredMethods(type))
			{
				HarmonyMethod harmonyMethod3 = new HarmonyMethod(methodInfo);
				foreach (SyncWatchAttribute syncWatchAttribute in methodInfo.GetCustomAttributes<SyncWatchAttribute>())
				{
					try
					{
						MethodBase target = syncWatchAttribute.Method;
						if (target == null)
						{
							Logger.Warn("[COOP] FieldWatcher: target method not found for {0} — skipping patch.", methodInfo.Name);
							continue;
						}
						harmony.Patch(target, harmonyMethod3, null, null, null);
						harmony.Patch(target, harmonyMethod, harmonyMethod2, null, null);
					}
					catch (Exception ex)
					{
						Logger.Warn(ex, "[COOP] FieldWatcher: failed to patch {0}.{1} — skipping.", type.Name, methodInfo.Name);
					}
				}
			}
		}

		private static readonly Stack<SyncableData> ActiveFields = new Stack<SyncableData>();

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
