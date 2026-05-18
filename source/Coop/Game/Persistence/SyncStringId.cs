using System;

namespace Coop.Game.Persistence
{
	internal static class SyncStringId
	{
		public static bool IsPending(string value)
		{
			return string.IsNullOrEmpty(value);
		}

		public static bool IsValid(string value)
		{
			string normalized = Normalize(value);
			if (string.IsNullOrWhiteSpace(normalized))
			{
				return false;
			}
			return !string.Equals(normalized, "NULL", StringComparison.OrdinalIgnoreCase);
		}

		public static string LogValue(string value)
		{
			return value ?? "<pending>";
		}

		private static string Normalize(string value)
		{
			return value == null ? null : value.Trim().Trim('"', '\'').Trim();
		}
	}
}
