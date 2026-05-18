using System;
using System.Reflection;
using HarmonyLib;
using NLog;

namespace Coop.Game.Patch
{
	// Token: 0x020000DB RID: 219
	public static class Utils
	{
		// Token: 0x0600047D RID: 1149 RVA: 0x0000E6DC File Offset: 0x0000C8DC
		public static void InvokePrivateMethod(Type type, string name, object instance, object[] parameters = null)
		{
			MethodInfo methodInfo = AccessTools.Method(type, name, null, null);
			bool flag = methodInfo == null;
			if (flag)
			{
				throw new MethodNotFoundException(string.Format("Couldn't find method {0}::{1}. New game version?", type, name));
			}
			methodInfo.Invoke(instance, parameters);
		}

		// Token: 0x0600047E RID: 1150 RVA: 0x0000E71C File Offset: 0x0000C91C
		public static T InvokePrivateMethod<T>(Type type, string name, object instance, object[] parameters = null)
		{
			MethodInfo methodInfo = AccessTools.Method(type, name, null, null);
			bool flag = methodInfo == null;
			if (flag)
			{
				throw new MethodNotFoundException(string.Format("Couldn't find method {0}::{1}. New game version?", type, name));
			}
			object obj = methodInfo.Invoke(instance, parameters);
			bool flag2 = obj == null;
			if (flag2)
			{
				throw new MethodNotFoundException(string.Format("Couldn't call {0}::{1}. New game version?", type, name));
			}
			bool flag3 = !(obj is T);
			if (flag3)
			{
				throw new MethodNotFoundException(string.Format("Unexpected return type of {0}::{1}.", type, name));
			}
			return (T)((object)obj);
		}

		// Token: 0x0600047F RID: 1151 RVA: 0x0000E7A8 File Offset: 0x0000C9A8
		public static T GetPrivateField<T>(Type type, string name, object instance) where T : class
		{
			FieldInfo fieldInfo = AccessTools.Field(type, name);
			bool flag = fieldInfo == null;
			if (flag)
			{
				throw new FieldNotFoundException(string.Format("Couldn't find field {0}::{1}. New game version?", type, name));
			}
			T t = fieldInfo.GetValue(instance) as T;
			bool flag2 = t == null;
			if (flag2)
			{
				throw new FieldNotFoundException(string.Format("Couldn't access field {0}::{1}. New game version?", type, name));
			}
			return t;
		}

		// Token: 0x06000480 RID: 1152 RVA: 0x0000E818 File Offset: 0x0000CA18
		public static void SetPrivateField(Type type, string name, object instance, object value)
		{
			FieldInfo fieldInfo = AccessTools.Field(type, name);
			bool flag = fieldInfo == null;
			if (flag)
			{
				throw new FieldNotFoundException(string.Format("Couldn't find field {0}::{1}. Did the DLL change?", type, name));
			}
			fieldInfo.SetValue(instance, value);
		}

		/// <summary>
		/// Tries multiple field name candidates. Returns the first found FieldInfo, or null if none exist.
		/// Logs a warning for each miss. Does NOT throw.
		/// </summary>
		public static FieldInfo TryField(Type type, params string[] fieldNames)
		{
			foreach (string name in fieldNames)
			{
				FieldInfo fi = AccessTools.Field(type, name);
				if (fi != null) return fi;
				Logger.Warn("[COOP] TryField: {0}::{1} not found (game version mismatch?).", type.Name, name);
			}
			return null;
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
