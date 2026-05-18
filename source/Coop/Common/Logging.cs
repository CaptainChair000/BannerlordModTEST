using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using NLog;
using NLog.Config;
using NLog.Filters;
using NLog.Targets;

namespace Coop.Common
{
	// Token: 0x020000F9 RID: 249
	public static class Logging
	{
		private static string version = null;

		public static string Version
		{
			get
			{
				if (version == null)
				{
					version = ReadVersionFromSubModule();
				}
				return version;
			}
		}

		private static string ReadVersionFromSubModule()
		{
			try
			{
				string moduleDir = Path.GetDirectoryName(Assembly.GetEntryAssembly().Location);
				// Try multiple paths - DLL bin/Win64_Shipping_Client içinde
				string[] possiblePaths = new string[]
				{
					// DLL ile aynı klasör (bin/Win64_Shipping_Client)
					Path.Combine(moduleDir, "SubModule.xml"),
					// Bir üst (bin)
					Path.Combine(moduleDir, "..", "SubModule.xml"),
					// İki üst (Coop klasörü) - BURADA OLMALI
					Path.Combine(moduleDir, "..", "..", "SubModule.xml"),
					// Üç üst (Modules)
					Path.Combine(moduleDir, "..", "..", "..", "SubModule.xml"),
					// Dört üst (Mount and Blade II Bannerlord)
					Path.Combine(moduleDir, "..", "..", "..", "..", "SubModule.xml"),
					// Deploy klasörü (development)
					Path.Combine(moduleDir, "..", "..", "..", "..", "..", "deploy", "SubModule.xml"),
				};

				foreach (string path in possiblePaths)
				{
					string fullPath = Path.GetFullPath(path);
					if (File.Exists(fullPath))
					{
						string content = File.ReadAllText(fullPath);
						int versionIndex = content.IndexOf("Version value=\"");
						if (versionIndex >= 0)
						{
							int start = versionIndex + "Version value=\"".Length;
							int end = content.IndexOf("\"", start);
							if (end > start)
							{
								return content.Substring(start, end - start);
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				// Return error message for debugging
				return $"error:{ex.Message}";
			}
			return "unknown";
		}

		// Token: 0x06000512 RID: 1298 RVA: 0x00012000 File Offset: 0x00010200
		/// <summary>
		/// appSpecificTargets: in-game hedefler. Sadece WARN+ gösterecek şekilde kurallanır.
		/// Dosyaya tüm loglar gider.
		/// </summary>
		public static void Init(Target[] appSpecificTargets)
		{
			LoggingConfiguration loggingConfiguration = new LoggingConfiguration();

			// Dosya hedefi — DEBUG ve üstü (geliştirme için), rotasyonlu
			string logPath = Logging.GetLogFileName();
			currentLogPath = logPath;
			
			// Write version header first
			try
			{
				File.AppendAllText(logPath, $"=== Coop Mod Version: {Version} ==={Environment.NewLine}");
				File.AppendAllText(logPath, $"=== Started at: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ==={Environment.NewLine}");
				File.AppendAllText(logPath, $"=== Process ID: {Process.GetCurrentProcess().Id} ==={Environment.NewLine}{Environment.NewLine}");
			}
			catch { }
			
			FileTarget fileTarget = new FileTarget("logFile")
			{
				FileName = logPath,
				Layout = "${longdate}|${level:uppercase=true}|${logger}|${message}${onexception:inner=${newline}${exception:format=tostring}}",
				Header = "",
				// Log rotasyon: 10MB'da yeniden başla, max 3 arşiv
				ArchiveAboveSize = 10 * 1024 * 1024,
				ArchiveNumbering = ArchiveNumberingMode.Rolling,
				MaxArchiveFiles = 3,
				ArchiveFileName = logPath + ".{#####}.archive"
			};
			// DEBUG ve üstü logla — geliştirme sırasında detay gerekli
			loggingConfiguration.AddRule(LogLevel.Debug, LogLevel.Fatal, fileTarget, "*");

			// Debugger hedefi - DEBUG ve üstü
			DebuggerTarget debuggerTarget = new DebuggerTarget("debugOutput");
			loggingConfiguration.AddRule(LogLevel.Debug, LogLevel.Fatal, debuggerTarget, "*");

			// In-game hedefler — sadece WARN ve üstü (UI spam önleme)
			foreach (Target target in appSpecificTargets)
			{
				loggingConfiguration.AddRule(LogLevel.Warn, LogLevel.Fatal, target, "*");
			}

			LogManager.Configuration = loggingConfiguration;
			
			// Log version after NLog is configured
			LogManager.GetLogger("Coop.Common.Logging").Info($"[COOP] Coop Mod initialized - Version: {Version}");
		}

		// Token: 0x06000513 RID: 1299 RVA: 0x000120A8 File Offset: 0x000102A8
		private static string GetLogFileName()
		{
			// Oyunun bin dizinini bul (Bannerlord.exe'nin olduğu yer)
			string gameBinDir = Path.GetDirectoryName(Assembly.GetEntryAssembly().Location);
			
			// PID-based unique identifier - race condition proof
			// Her process kendi unique log dosyasını alır
			// PID başta durur, böylece iki Bannerlord instance'ı kolayca ayrıştırılabilir
			int pid = Process.GetCurrentProcess().Id;
			string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
			
			// Başlangıçta "unknown" - role belirlendiğinde rename edilecek
			// PID başta durarak iki instance'ı kolayca ayırt etmeyi sağlar
			string fileName = string.Format("Coop_PID{0}_{1}_unknown.txt", pid, timestamp);
			
			return Path.Combine(gameBinDir, fileName);
		}

		private static string currentLogPath = null;

		public static void RenameLogBasedOnRole(bool isClient)
		{
			if (currentLogPath == null || !File.Exists(currentLogPath))
				return;

			string role = isClient ? "client" : "host";
			string gameBinDir = Path.GetDirectoryName(currentLogPath);
			string oldFileName = Path.GetFileName(currentLogPath);
			
			// Dosya adını değiştir: Coop_PIDxxx_timestamp_unknown.txt -> Coop_PIDxxx_timestamp_role.txt
			string newFileName = oldFileName.Replace("_unknown.txt", $"_{role}.txt");
			string newPath = Path.Combine(gameBinDir, newFileName);
			
			try
			{
				File.Move(currentLogPath, newPath);
				currentLogPath = newPath;
				
				// NLog logger'ı güncelle
				var fileTarget = LogManager.Configuration.FindTargetByName<FileTarget>("logFile");
				if (fileTarget != null)
				{
					fileTarget.FileName = newPath;
					LogManager.ReconfigExistingLoggers();
				}
			}
			catch (Exception ex)
			{
				// Rename başarısız olursa log'a yazmaya devam et (eski dosyada)
			}
		}
	}
}
