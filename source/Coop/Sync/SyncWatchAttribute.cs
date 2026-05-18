using System;
using System.Reflection;
using Coop.Reflection;
using HarmonyLib;
using NLog;

namespace Coop.Sync
{
	[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
	public class SyncWatchAttribute : Attribute
	{
		public SyncWatchAttribute(Type targetType, string method, MethodType type = MethodType.Normal)
		{
			this.type = targetType;
			this.methodName = method;
			this.eType = type;
		}

		public MethodBase Method
		{
			get
			{
				bool flag = this.method != null;
				MethodBase methodBase;
				if (flag)
				{
					methodBase = this.method;
				}
				else
				{
					this.method = Util.GetOriginalMethod(this.HarmonyMethod);
					bool flag2 = this.method == null;
					if (flag2)
					{
						Logger.Warn("[COOP] SyncWatchAttribute: Couldn't find method {0} in type {1} — skipping patch (game version mismatch?).", this.methodName, this.type);
						return null;
					}
					methodBase = this.method;
				}
				return methodBase;
			}
		}

		public HarmonyMethod HarmonyMethod
		{
			get
			{
				return new HarmonyMethod
				{
					declaringType = this.type,
					methodName = this.methodName,
					methodType = new MethodType?(this.eType)
				};
			}
		}

		private readonly MethodType eType;

		private readonly string methodName;

		private readonly Type type;

		private MethodBase method;

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
	}
}
