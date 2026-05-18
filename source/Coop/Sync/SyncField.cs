using System;
using System.Reflection;
using Coop.Reflection;

namespace Coop.Sync
{
	public class SyncField<TTarget, TValue> : SyncField
	{
		public SyncField(FieldInfo memberInfo)
			: base(memberInfo)
		{
			if (memberInfo == null) return; // base already handled null — IsValid = false
			Type fieldType = memberInfo.GetUnderlyingType();
			bool typeMismatch = fieldType != typeof(TValue);
			if (typeMismatch && fieldType.IsEnum)
			{
				// enum'un underlying int tipi TValue ile uyumluysa kabul et (örn. internal StanceType → int)
				typeMismatch = Enum.GetUnderlyingType(fieldType) != typeof(TValue);
			}
			if (typeMismatch)
			{
				throw new ArgumentException("Unexpected underlying type.", "memberInfo");
			}
		}

		public TValue GetTyped(TTarget target)
		{
			return (TValue)((object)base.Get(target));
		}

		public void SetTyped(TTarget target, TValue value)
		{
			base.Set(target, value);
		}
	}
}
