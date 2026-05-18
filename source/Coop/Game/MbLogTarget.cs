using System;
using System.Collections.Generic;
using NLog;
using NLog.Targets;
using TaleWorlds.Library;

namespace Coop.Game
{
	[Target("MbLog")]
	public class MbLogTarget : TargetWithLayout
	{
		private const double ThrottleWindowSeconds = 5.0;

		// in-game throttle: mesaj → (pencere başlangıcı, penceredeki tekrar sayısı)
		private readonly Dictionary<string, (DateTime time, int count)> throttle
			= new Dictionary<string, (DateTime, int)>();

		protected override void Write(LogEventInfo logEvent)
		{
			string message = this.Layout.Render(logEvent);
			DateTime now = DateTime.UtcNow;

			Color color;
			if (logEvent.Level == LogLevel.Warn)
				color = Color.FromUint(0xFFFF00u);
			else if (logEvent.Level >= LogLevel.Error)
				color = Color.FromUint(0xFF4444u);
			else
				color = Color.White;

			if (throttle.TryGetValue(message, out var entry))
			{
				double elapsed = (now - entry.time).TotalSeconds;
				if (elapsed < ThrottleWindowSeconds)
				{
					// Pencere içinde — sayacı artır, in-game gösterme
					throttle[message] = (entry.time, entry.count + 1);
					return;
				}
				// Pencere doldu — özet göster
				string display = entry.count > 1
					? string.Format("[x{0}] {1}", entry.count, message)
					: message;
				InformationManager.DisplayMessage(new InformationMessage(display, color));
				throttle[message] = (now, 1);
			}
			else
			{
				// İlk kez
				InformationManager.DisplayMessage(new InformationMessage(message, color));
				throttle[message] = (now, 1);
			}
		}
	}
}
