using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Coop.Reflection
{
	public class Util
	{
		public static MethodBase GetOriginalMethod(HarmonyMethod attr)
		{
			bool flag = attr.declaringType == null;
			MethodBase methodBase;
			if (flag)
			{
				methodBase = null;
			}
			else
			{
				bool flag2 = attr.methodType == null;
				if (flag2)
				{
					attr.methodType = new MethodType?(MethodType.Normal);
				}
				MethodType? methodType = attr.methodType;
				MethodType? methodType2 = methodType;
				if (methodType2 != null)
				{
					switch (methodType2.GetValueOrDefault())
					{
					case MethodType.Normal:
					{
						bool flag3 = attr.methodName == null;
						if (flag3)
						{
							return null;
						}
						return AccessTools.DeclaredMethod(attr.declaringType, attr.methodName, attr.argumentTypes, null);
					}
					case MethodType.Getter:
					{
						bool flag4 = attr.methodName == null;
						if (flag4)
						{
							return null;
						}
						return AccessTools.DeclaredProperty(attr.declaringType, attr.methodName).GetGetMethod(true);
					}
					case MethodType.Setter:
					{
						bool flag5 = attr.methodName == null;
						if (flag5)
						{
							return null;
						}
						return AccessTools.DeclaredProperty(attr.declaringType, attr.methodName).GetSetMethod(true);
					}
					case MethodType.Constructor:
						return AccessTools.DeclaredConstructor(attr.declaringType, attr.argumentTypes, false);
					case MethodType.StaticConstructor:
						return AccessTools.GetDeclaredConstructors(attr.declaringType, null).FirstOrDefault((ConstructorInfo c) => c.IsStatic);
					}
				}
				methodBase = null;
			}
			return methodBase;
		}
	}
}
