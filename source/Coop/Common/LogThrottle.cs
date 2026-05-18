using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Coop.Common
{
	/// <summary>
	/// Aynı hata mesajının log'u spam yapmasını önler.
	/// windowSec içinde aynı key max kez loglanır; sonrasında özet mesaj verilir.
	/// </summary>
	public static class LogThrottle
	{
		private struct Entry
		{
			public int Count;
			public Stopwatch Window;
		}

		private static readonly Dictionary<string, Entry> _state = new Dictionary<string, Entry>();

		/// <summary>
		/// True dönerse bu çağrıyı logla. False dönerse bastır.
		/// max+1. çağrıda da true döner — çağıran "X kez tekrarlandı, bastırılıyor" yazabilir.
		/// </summary>
		public static bool Allow(string key, int max = 3, double windowSec = 30.0)
		{
			lock (_state)
			{
				if (!_state.TryGetValue(key, out Entry e))
				{
					e = new Entry { Count = 0, Window = Stopwatch.StartNew() };
				}

				if (e.Window.Elapsed.TotalSeconds > windowSec)
				{
					e.Count = 0;
					e.Window.Restart();
				}

				e.Count++;
				_state[key] = e;

				// max+1 → özet mesaj için true döner, sonrası bastırılır
				return e.Count <= max + 1;
			}
		}

		/// <summary>Bu key için penceredeki çağrı sayısını döner (log kararı vermek için).</summary>
		public static int GetCount(string key)
		{
			lock (_state)
			{
				return _state.TryGetValue(key, out Entry e) ? e.Count : 0;
			}
		}

		/// <summary>Key'i sıfırla (bağlantı başarılı olduğunda hata sayacını temizlemek için).</summary>
		public static void Reset(string key)
		{
			lock (_state)
			{
				_state.Remove(key);
			}
		}
	}
}
