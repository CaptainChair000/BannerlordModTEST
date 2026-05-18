using System;
using System.Linq;
using System.Reflection;
using NLog;
using TaleWorlds.SaveSystem;

namespace Coop.Reflection
{
	/// <summary>
	/// Caches reflection lookups to improve performance when accessing game internals.
	/// </summary>
	public static class ReflectionCache
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private static Type _saveManagerType;
		private static Type _metaDataType;
		private static Type _gameType;
		private static Type _campaignType;
		private static Type _campaignGameModeType;
		private static Type _mbGameMgrType;
		private static Type _sandBoxGameMgrType;
		private static Type _asyncFileSaveDriverType;

		private static MethodInfo _saveManagerSaveMethod;
		private static MethodInfo _saveManagerLoadMethod;
		private static MethodInfo _saveManagerLoadMethod3Param;
		private static MethodInfo _saveManagerLoadMethod2Param;
		private static MethodInfo _mbGameMgrStartNewGameMethod;
		private static PropertyInfo _gameCurrentProperty;

		private static readonly object _lock = new object();

		public static Type SaveManagerType
		{
			get
			{
				if (_saveManagerType == null)
				{
					lock (_lock)
					{
						if (_saveManagerType == null)
						{
							_saveManagerType = FindType("TaleWorlds.SaveSystem.SaveManager");
						}
					}
				}
				return _saveManagerType;
			}
		}

		public static Type MetaDataType
		{
			get
			{
				if (_metaDataType == null)
				{
					lock (_lock)
					{
						if (_metaDataType == null)
						{
							_metaDataType = FindType("TaleWorlds.SaveSystem.MetaData");
						}
					}
				}
				return _metaDataType;
			}
		}

		public static Type GameType
		{
			get
			{
				if (_gameType == null)
				{
					lock (_lock)
					{
						if (_gameType == null)
						{
							_gameType = FindType("TaleWorlds.Core.Game");
						}
					}
				}
				return _gameType;
			}
		}

		public static Type CampaignType
		{
			get
			{
				if (_campaignType == null)
				{
					lock (_lock)
					{
						if (_campaignType == null)
						{
							_campaignType = FindType("TaleWorlds.CampaignSystem.Campaign");
						}
					}
				}
				return _campaignType;
			}
		}

		public static Type CampaignGameModeType
		{
			get
			{
				if (_campaignGameModeType == null)
				{
					lock (_lock)
					{
						if (_campaignGameModeType == null)
						{
							_campaignGameModeType = FindType("TaleWorlds.CampaignSystem.CampaignGameMode");
						}
					}
				}
				return _campaignGameModeType;
			}
		}

		public static Type MBGameMgrType
		{
			get
			{
				if (_mbGameMgrType == null)
				{
					lock (_lock)
					{
						if (_mbGameMgrType == null)
						{
							_mbGameMgrType = FindType("TaleWorlds.MountAndBlade.MBGameManager");
						}
					}
				}
				return _mbGameMgrType;
			}
		}

		public static Type SandBoxGameMgrType
		{
			get
			{
				if (_sandBoxGameMgrType == null)
				{
					lock (_lock)
					{
						if (_sandBoxGameMgrType == null)
						{
							var assembly = AppDomain.CurrentDomain.GetAssemblies()
								.FirstOrDefault(a => a.GetName().Name == "SandBox");
							if (assembly != null)
							{
								_sandBoxGameMgrType = assembly.GetTypes()
									.FirstOrDefault(t => t.Name == "SandBoxGameManager");
							}
						}
					}
				}
				return _sandBoxGameMgrType;
			}
		}

		public static Type AsyncFileSaveDriverType
		{
			get
			{
				if (_asyncFileSaveDriverType == null)
				{
					lock (_lock)
					{
						if (_asyncFileSaveDriverType == null)
						{
							_asyncFileSaveDriverType = FindType("TaleWorlds.SaveSystem.AsyncFileSaveDriver");
						}
					}
				}
				return _asyncFileSaveDriverType;
			}
		}

		public static MethodInfo SaveManagerSaveMethod
		{
			get
			{
				if (_saveManagerSaveMethod == null && SaveManagerType != null && MetaDataType != null)
				{
					lock (_lock)
					{
						if (_saveManagerSaveMethod == null && SaveManagerType != null && MetaDataType != null)
						{
							_saveManagerSaveMethod = SaveManagerType.GetMethod("Save",
								BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
								null,
								new Type[] { typeof(object), MetaDataType, typeof(string), typeof(ISaveDriver) },
								null);
						}
					}
				}
				return _saveManagerSaveMethod;
			}
		}

		public static MethodInfo SaveManagerLoadMethod3Param
		{
			get
			{
				if (_saveManagerLoadMethod3Param == null && SaveManagerType != null)
				{
					lock (_lock)
					{
						if (_saveManagerLoadMethod3Param == null && SaveManagerType != null)
						{
							_saveManagerLoadMethod3Param = SaveManagerType.GetMethod(
								"Load",
								BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
								null,
								new Type[] { typeof(string), typeof(ISaveDriver), typeof(bool) },
								null);
						}
					}
				}
				return _saveManagerLoadMethod3Param;
			}
		}

		public static MethodInfo SaveManagerLoadMethod2Param
		{
			get
			{
				if (_saveManagerLoadMethod2Param == null && SaveManagerType != null)
				{
					lock (_lock)
					{
						if (_saveManagerLoadMethod2Param == null && SaveManagerType != null)
						{
							_saveManagerLoadMethod2Param = SaveManagerType.GetMethod(
								"Load",
								BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
								null,
								new Type[] { typeof(string), typeof(ISaveDriver) },
								null);
						}
					}
				}
				return _saveManagerLoadMethod2Param;
			}
		}

		public static MethodInfo SaveManagerLoadMethod1Param
		{
			get
			{
				if (_saveManagerLoadMethod == null && SaveManagerType != null)
				{
					lock (_lock)
					{
						if (_saveManagerLoadMethod == null && SaveManagerType != null)
						{
							_saveManagerLoadMethod = SaveManagerType.GetMethod(
								"Load",
								BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
								null,
								new Type[] { typeof(ISaveDriver) },
								null);
						}
					}
				}
				return _saveManagerLoadMethod;
			}
		}

		public static MethodInfo MBGameMgrStartNewGameMethod
		{
			get
			{
				if (_mbGameMgrStartNewGameMethod == null && MBGameMgrType != null)
				{
					lock (_lock)
					{
						if (_mbGameMgrStartNewGameMethod == null && MBGameMgrType != null)
						{
							_mbGameMgrStartNewGameMethod = MBGameMgrType.GetMethod("StartNewGame", BindingFlags.Static | BindingFlags.Public);
						}
					}
				}
				return _mbGameMgrStartNewGameMethod;
			}
		}

		public static PropertyInfo GameCurrentProperty
		{
			get
			{
				if (_gameCurrentProperty == null && GameType != null)
				{
					lock (_lock)
					{
						if (_gameCurrentProperty == null && GameType != null)
						{
							_gameCurrentProperty = GameType.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
						}
					}
				}
				return _gameCurrentProperty;
			}
		}

		private static Type FindType(string fullName)
		{
			try
			{
				return AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == fullName);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[ReflectionCache] Failed to find type: {type}", fullName);
				return null;
			}
		}

		public static void ClearCache()
		{
			lock (_lock)
			{
				_saveManagerType = null;
				_metaDataType = null;
				_gameType = null;
				_campaignType = null;
				_campaignGameModeType = null;
				_mbGameMgrType = null;
				_sandBoxGameMgrType = null;
				_asyncFileSaveDriverType = null;
				_saveManagerSaveMethod = null;
				_saveManagerLoadMethod = null;
				_saveManagerLoadMethod3Param = null;
				_saveManagerLoadMethod2Param = null;
				_mbGameMgrStartNewGameMethod = null;
				_gameCurrentProperty = null;
			}
		}
	}
}
