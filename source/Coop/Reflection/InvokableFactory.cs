using System;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Coop.Reflection
{
	public static class InvokableFactory
	{
		public static Func<TDeclaring, object> CreateUntypedGetter<TDeclaring>(MemberInfo memberInfo)
		{
			Type declaringType = memberInfo.DeclaringType;
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "arg0");
			bool flag = declaringType == typeof(TDeclaring);
			MemberExpression memberExpression;
			if (flag)
			{
				memberExpression = Expression.MakeMemberAccess(parameterExpression, memberInfo);
			}
			else
			{
				UnaryExpression unaryExpression = Expression.Convert(parameterExpression, declaringType);
				memberExpression = Expression.MakeMemberAccess(unaryExpression, memberInfo);
			}
			UnaryExpression unaryExpression2 = Expression.Convert(memberExpression, typeof(object));
			Expression<Func<TDeclaring, object>> expression = Expression.Lambda<Func<TDeclaring, object>>(unaryExpression2, new ParameterExpression[] { parameterExpression });
			return expression.Compile();
		}

		public static Action<TDeclaring, object> CreateUntypedSetter<TDeclaring>(MemberInfo memberInfo)
		{
			Type declaringType = memberInfo.DeclaringType;
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "arg0");
			bool flag = declaringType == typeof(TDeclaring);
			MemberExpression memberExpression;
			if (flag)
			{
				memberExpression = Expression.MakeMemberAccess(parameterExpression, memberInfo);
			}
			else
			{
				UnaryExpression unaryExpression = Expression.Convert(parameterExpression, declaringType);
				memberExpression = Expression.MakeMemberAccess(unaryExpression, memberInfo);
			}
			ParameterExpression parameterExpression2 = Expression.Parameter(typeof(object), "arg1");
			Type targetType = memberInfo.GetUnderlyingType();
			UnaryExpression unaryExpression2;
			if (targetType.IsEnum)
			{
				// object → underlying int type → enum (handles internal enums)
				Type enumUnderlying = Enum.GetUnderlyingType(targetType);
				UnaryExpression unboxed = Expression.Convert(parameterExpression2, enumUnderlying);
				unaryExpression2 = Expression.Convert(unboxed, targetType);
			}
			else
			{
				unaryExpression2 = Expression.Convert(parameterExpression2, targetType);
			}
			BinaryExpression binaryExpression = Expression.Assign(memberExpression, unaryExpression2);
			Expression<Action<TDeclaring, object>> expression = Expression.Lambda<Action<TDeclaring, object>>(binaryExpression, new ParameterExpression[] { parameterExpression, parameterExpression2 });
			return expression.Compile();
		}

		public static Func<TDeclaring, object> CreateCallWithReturn<TDeclaring>(MethodInfo method)
		{
			Type declaringType = method.DeclaringType;
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "arg0");
			bool flag = declaringType == typeof(TDeclaring);
			MethodCallExpression methodCallExpression;
			if (flag)
			{
				methodCallExpression = Expression.Call(parameterExpression, method);
			}
			else
			{
				bool flag2 = method.IsDefined(typeof(ExtensionAttribute), false);
				if (flag2)
				{
					methodCallExpression = Expression.Call(null, method, new Expression[] { parameterExpression });
				}
				else
				{
					UnaryExpression unaryExpression = Expression.Convert(parameterExpression, declaringType);
					methodCallExpression = Expression.Call(unaryExpression, method);
				}
			}
			UnaryExpression unaryExpression2 = Expression.Convert(methodCallExpression, typeof(object));
			Expression<Func<TDeclaring, object>> expression = Expression.Lambda<Func<TDeclaring, object>>(unaryExpression2, new ParameterExpression[] { parameterExpression });
			return expression.Compile();
		}

		public static Action<TDeclaring, object> CreateCall<TDeclaring>(MethodInfo method)
		{
			Type declaringType = method.DeclaringType;
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "arg0");
			ParameterExpression parameterExpression2 = Expression.Parameter(typeof(object), "arg1");
			UnaryExpression unaryExpression = Expression.Convert(parameterExpression2, method.GetParameters()[0].ParameterType);
			bool flag = declaringType == typeof(TDeclaring);
			MethodCallExpression methodCallExpression;
			if (flag)
			{
				methodCallExpression = Expression.Call(parameterExpression, method, new Expression[] { unaryExpression });
			}
			else
			{
				bool flag2 = method.IsDefined(typeof(ExtensionAttribute), false);
				if (flag2)
				{
					UnaryExpression unaryExpression2 = Expression.Convert(parameterExpression2, method.GetParameters()[1].ParameterType);
					methodCallExpression = Expression.Call(null, method, parameterExpression, unaryExpression2);
				}
				else
				{
					UnaryExpression unaryExpression3 = Expression.Convert(parameterExpression, declaringType);
					methodCallExpression = Expression.Call(unaryExpression3, method, new Expression[] { unaryExpression });
				}
			}
			Expression<Action<TDeclaring, object>> expression = Expression.Lambda<Action<TDeclaring, object>>(methodCallExpression, new ParameterExpression[] { parameterExpression, parameterExpression2 });
			return expression.Compile();
		}

		public static Func<TDeclaring, object> CreateCallWithReturn<TDeclaring>(MethodInfo method, object instance)
		{
			ConstantExpression constantExpression = Expression.Constant(instance);
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "buffer");
			MethodCallExpression methodCallExpression = Expression.Call(constantExpression, method, new Expression[] { parameterExpression });
			UnaryExpression unaryExpression = Expression.Convert(methodCallExpression, typeof(object));
			Expression<Func<TDeclaring, object>> expression = Expression.Lambda<Func<TDeclaring, object>>(unaryExpression, new ParameterExpression[] { parameterExpression });
			return expression.Compile();
		}

		public static Action<TDeclaring, object> CreateCall<TDeclaring>(MethodInfo method, object instance)
		{
			ConstantExpression constantExpression = Expression.Constant(instance);
			ParameterExpression parameterExpression = Expression.Parameter(typeof(TDeclaring), "buffer");
			ParameterExpression parameterExpression2 = Expression.Parameter(typeof(object), "p1");
			UnaryExpression unaryExpression = Expression.Convert(parameterExpression2, method.GetParameters()[1].ParameterType);
			MethodCallExpression methodCallExpression = Expression.Call(constantExpression, method, parameterExpression, unaryExpression);
			Expression<Action<TDeclaring, object>> expression = Expression.Lambda<Action<TDeclaring, object>>(methodCallExpression, new ParameterExpression[] { parameterExpression, parameterExpression2 });
			return expression.Compile();
		}

		public static Func<TValue> CreateGetter<TValue>(MemberInfo memberInfo, object instance)
		{
			Type declaringType = memberInfo.DeclaringType;
			ConstantExpression constantExpression = Expression.Constant(instance);
			MemberExpression memberExpression = Expression.MakeMemberAccess(constantExpression, memberInfo);
			UnaryExpression unaryExpression = Expression.Convert(memberExpression, typeof(TValue));
			return Expression.Lambda<Func<TValue>>(unaryExpression, Array.Empty<ParameterExpression>()).Compile();
		}
	}
}
