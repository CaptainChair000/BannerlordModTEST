using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Coop.Reflection;
using NLog;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Load;
using TaleWorlds.SaveSystem.Save;

namespace Coop.Game
{
	public static class SaveLoad
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		public static SaveOutput SaveGame(TaleWorlds.Core.Game game, ISaveDriver driver)
		{
			try
			{
				Type saveManagerType = ReflectionCache.SaveManagerType;
				Type metaDataType = ReflectionCache.MetaDataType;
				MethodInfo saveMethod = ReflectionCache.SaveManagerSaveMethod;

				if (saveMethod != null && metaDataType != null)
				{
					object metaData = Activator.CreateInstance(metaDataType);
					Logger.Info("[COOP] SaveGame: invoking SaveManager.Save");
					return (SaveOutput)saveMethod.Invoke(null, new object[] { game, metaData, "coop_transfer", driver });
				}
				Logger.Warn("[COOP] SaveGame: SaveManager.Save not found — returning null.");
				return null;
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] SaveGame reflection failed.");
				return null;
			}
		}

		public static void LoadGame(LoadResult loadResult)
		{
			try
			{
				Logger.Info("[COOP] LoadGame: Starting save load process with GameManager approach...");

				Type gameType = ReflectionCache.GameType;

				if (gameType == null)
				{
					Logger.Error("[COOP] LoadGame: TaleWorlds.Core.Game type not found.");
					return;
				}

				// Game.Current kontrol et
				var gameCurrentProp = ReflectionCache.GameCurrentProperty;
				var currentGame = gameCurrentProp?.GetValue(null);
				Logger.Info("[COOP] LoadGame: Game.Current = {val}", currentGame?.GetType().Name ?? "null");

				// Client save load için HER ZAMAN SandBoxGameManager kullan
				// Game.Current varsa bile, çünkü workaround'tan dolayı Game zaten oluşturulmuş olabilir
				Logger.Info("[COOP] LoadGame: Starting SandBoxGameManager for client save load...");
				CreateGameOnly(loadResult);
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] LoadGame failed.");
			}
		}

		private static void CreateGameOnly(LoadResult loadResult)
		{
			try
			{
				Logger.Info("[COOP] CreateGameOnly: Starting with SandBoxGameManager approach...");

				Type sandBoxGameMgrType = ReflectionCache.SandBoxGameMgrType;

				if (sandBoxGameMgrType == null)
				{
					Logger.Error("[COOP] CreateGameOnly: SandBoxGameManager type not found!");
					return;
				}

				Logger.Info("[COOP] CreateGameOnly: Found SandBoxGameManager");

				// CHAT UI DEVRE DIŞI BIRAK - Karakter oluşturma sırasında crash olmasın
				bool originalChatBoxSetting = TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox;
				TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox = false;
				Logger.Info("[COOP] CreateGameOnly: Chat UI disabled for save loading (original={orig})", originalChatBoxSetting);

				try
				{
					// SandBoxGameManager(LoadResult) constructor'ını bul
					var sandBoxMgrCtors = sandBoxGameMgrType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
					var loadResultCtor = sandBoxMgrCtors.FirstOrDefault(c =>
					{
						var parms = c.GetParameters();
						return parms.Length == 1 && parms[0].ParameterType.Name.Contains("LoadResult");
					});

					if (loadResultCtor == null)
					{
						Logger.Error("[COOP] CreateGameOnly: SandBoxGameManager(LoadResult) constructor not found!");
						// Constructor'ları logla
						foreach (var ctor in sandBoxMgrCtors)
						{
							var parms = ctor.GetParameters();
							Logger.Info("[COOP]   Found ctor: ({0})", string.Join(", ", parms.Select(p => p.ParameterType.Name)));
						}
						return;
					}

					// SandBoxGameManager instance oluştur (LoadResult ile)
					var sandBoxGameMgr = loadResultCtor.Invoke(new object[] { loadResult });
					Logger.Info("[COOP] CreateGameOnly: SandBoxGameManager created with LoadResult");

					// LoadingSavedGame = true olarak kalmalı (SandBoxGameManager(LoadResult) ctor zaten true set eder).
					// Eski kod bunu false yapıyordu — bu _campaignCreator null olduğunda crash'e neden oluyordu.
					// CharacterCreation akışı CoopCharacterCreationBehavior.OnGameLoaded'da ayrıca tetikleniyor.
					Logger.Info("[COOP] CreateGameOnly: LoadingSavedGame=true (save load mode — CharacterCreation OnGameLoaded'da push edilecek)");

					// MBGameManager.StartNewGame(MBGameManager) çağır
					Type mbGameMgrType = ReflectionCache.MBGameMgrType;
					var startNewGameMethod = ReflectionCache.MBGameMgrStartNewGameMethod;

					if (mbGameMgrType == null)
					{
						Logger.Error("[COOP] CreateGameOnly: MBGameManager type not found!");
						return;
					}

					if (startNewGameMethod == null)
					{
						Logger.Error("[COOP] CreateGameOnly: MBGameManager.StartNewGame not found!");
						return;
					}

					Logger.Info("[COOP] CreateGameOnly: Calling MBGameManager.StartNewGame(SandBoxGameManager)...");
					startNewGameMethod.Invoke(null, new object[] { sandBoxGameMgr });
					Logger.Info("[COOP] CreateGameOnly: StartNewGame called successfully!");
				}
				finally
				{
					// CHAT UI YENİDEN ETKİNLEŞTİR
					TaleWorlds.MountAndBlade.BannerlordConfig.EnableMultiplayerChatBox = originalChatBoxSetting;
					Logger.Info("[COOP] CreateGameOnly: Chat UI re-enabled (original={orig})", originalChatBoxSetting);
				}
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] CreateGameOnly failed.");
			}
		}

		private static void TryLoadViaGameManager(LoadResult loadResult)
		{
			try
			{
				// Tüm assembly'leri tara ve CampaignGameManager tipini bul
				var allTypes = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
					.Where(t => t.Name.Contains("GameManager") || t.FullName.Contains("Campaign"))
					.ToList();
				
				Logger.Info("[COOP] TryLoadViaGameManager: Found {n} potential GameManager types", allTypes.Count);
				foreach (var t in allTypes.Take(5))
				{
					Logger.Info("[COOP]   - {full}", t.FullName);
				}
				
				// Önce tam adıyla CampaignGameManager ara
				Type cgmType = allTypes.FirstOrDefault(t => t.FullName == "TaleWorlds.CampaignSystem.CampaignGameManager" || t.Name == "CampaignGameManager");
				
				if (cgmType == null) 
				{ 
					// Alternatif: SandboxGameManager dene
					cgmType = allTypes.FirstOrDefault(t => t.FullName.Contains("SandboxGameManager") || t.Name == "SandboxGameManager");
					if (cgmType != null) Logger.Info("[COOP] Found SandboxGameManager: {full}", cgmType.FullName);
				}
				
				// Hâlâ bulunamadıysa MBGameManager dene (base class olabilir)
				if (cgmType == null)
				{
					cgmType = allTypes.FirstOrDefault(t => t.Name == "MBGameManager");
					if (cgmType != null) Logger.Info("[COOP] Using MBGameManager as fallback: {full}", cgmType.FullName);
				}
				
				if (cgmType == null) { Logger.Warn("[COOP] CampaignGameManager/SandboxGameManager/MBGameManager type not found."); return; }
				
				Logger.Info("[COOP] Found game manager type: {full}", cgmType.FullName);
				
				PropertyInfo currentProp = cgmType.GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (currentProp == null) { Logger.Warn("[COOP] {0}.Current not found.", cgmType.Name); return; }
				
				object current = currentProp.GetValue(null);
				if (current == null) { Logger.Warn("[COOP] {0}.Current is null.", cgmType.Name); return; }
				
				Logger.Info("[COOP] {0}.Current = {1}", cgmType.Name, current.GetType().Name);
				
				MethodInfo loadMethod = cgmType.GetMethod("LoadGame", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (loadMethod == null) { Logger.Warn("[COOP] {0}.LoadGame not found.", cgmType.Name); return; }
				
				Logger.Info("[COOP] Invoking {0}.LoadGame...", cgmType.Name);
				loadMethod.Invoke(current, new object[] { loadResult });
				Logger.Info("[COOP] LoadGame via {0} succeeded.", cgmType.Name);
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] TryLoadViaGameManager failed.");
			}
		}

		/// <summary>
		/// Workaround for v1.3.x "Not implemented" error: Load save directly using FileDriver's internal loading
		/// </summary>
		private static LoadGameResult TryLoadViaFileDriverWorkaround(string saveName, ISaveDriver driver)
		{
			try
			{
				Logger.Info("[COOP] TryLoadViaFileDriverWorkaround: saveName='{n}'", saveName);

				// FileDriver tipini bul
				Type fileDriverType = driver?.GetType();
				if (fileDriverType == null || fileDriverType.Name != "FileDriver")
				{
					Logger.Warn("[COOP] Workaround: driver is not FileDriver, skipping workaround.");
					return null;
				}

				// FileDriver.LoadMetaData çağrısı - bu metod direkt çalışır
				MethodInfo loadMetaMethod = fileDriverType.GetMethod("LoadMetaData", BindingFlags.Public | BindingFlags.Instance);
				if (loadMetaMethod != null)
				{
					var metaData = loadMetaMethod.Invoke(driver, new object[] { saveName });
					Logger.Info("[COOP] Workaround: MetaData loaded: {m}", metaData != null ? "OK" : "null");
				}

				// FileDriver.Load çağrısı - direkt LoadData döndürür
				MethodInfo loadMethod = fileDriverType.GetMethod("Load", BindingFlags.Public | BindingFlags.Instance);
				if (loadMethod != null)
				{
					var loadData = loadMethod.Invoke(driver, new object[] { saveName });
					Logger.Info("[COOP] Workaround: LoadData returned: {t}", loadData?.GetType().Name ?? "null");

					if (loadData != null)
					{
						// LoadData'dan LoadResult oluştur
						// LoadResult parametresiz constructor + property set
						Type loadResultType = typeof(LoadResult);

						// Tüm constructor'ları bul (public + non-public)
						var allCtors = loadResultType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
						Logger.Info("[COOP] Workaround: Found {n} LoadResult constructors", allCtors.Length);

						// Parametresiz constructor'ı bul
						var ctor = allCtors.FirstOrDefault(c => c.GetParameters().Length == 0);

						if (ctor != null)
						{
							Logger.Info("[COOP] Workaround: Invoking parameterless constructor...");
							var loadResult = (LoadResult)ctor.Invoke(null);

							// LoadData property'lerinden LoadResult property'lerini doldur
							Type loadDataType = loadData.GetType();
							var metaData = loadDataType.GetProperty("MetaData")?.GetValue(loadData);
							var gameData = loadDataType.GetProperty("GameData")?.GetValue(loadData);

							Logger.Info("[COOP] Workaround: Setting LoadResult properties... MetaData={m}, GameData={g}",
								metaData != null ? "OK" : "null", gameData != null ? "OK" : "null");

							// MetaData içeriğini logla - Sandbox/Campaign mod tipini anlamak için
							if (metaData != null)
							{
								try
								{
									var keysProp = metaData.GetType().GetProperty("Keys");
									var keys = keysProp?.GetValue(metaData) as System.Collections.Generic.ICollection<string>;
									if (keys != null)
									{
										Logger.Info("[COOP] Workaround: MetaData keys count = {n}", keys.Count);
										foreach (var key in keys.Take(10)) // İlk 10 key'i logla
										{
											var itemProp = metaData.GetType().GetProperty("Item");
											var value = itemProp?.GetValue(metaData, new object[] { key });
											Logger.Info("[COOP] Workaround:   MetaData['{k}'] = '{v}'", key, value);
										}
									}
								}
								catch (Exception ex)
								{
									Logger.Warn("[COOP] Workaround: Failed to log MetaData: {e}", ex.Message);
								}
							}

							// Önce bir Game oluştur - Game.LoadSaveGame LoadResult.Root'u Game'e cast ediyor
							Logger.Info("[COOP] Workaround: Creating Game for Root property...");

							Type gameType = ReflectionCache.GameType;
							Type campaignType = ReflectionCache.CampaignType;
							Type campaignGameModeType = ReflectionCache.CampaignGameModeType;
							Type mbGameMgrType = AppDomain.CurrentDomain.GetAssemblies()
								.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
								.FirstOrDefault(t => t.FullName == "TaleWorlds.MountAndBlade.EditorGameManager");

							object game = null;
							if (campaignType != null && campaignGameModeType != null && gameType != null && mbGameMgrType != null)
							{
								try
								{
									// CampaignGameMode.Campaign değerini al (1)
									var campaignMode = Enum.Parse(campaignGameModeType, "Campaign");

									// new Campaign(CampaignGameMode.Campaign)
									var campaign = Activator.CreateInstance(campaignType, new object[] { campaignMode });
									Logger.Info("[COOP] Workaround: Campaign created");

									// EditorGameManager oluştur
									var mgrCtors = mbGameMgrType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
									var mgrCtor = mgrCtors.FirstOrDefault(c => c.GetParameters().Length == 0);
									var gameManager = mgrCtor?.Invoke(null);
									Logger.Info("[COOP] Workaround: EditorGameManager created");

									// Game.CreateGame(GameType, GameManagerBase) çağır
									var createGameMethod = gameType.GetMethod("CreateGame", new Type[] { campaignType, typeof(TaleWorlds.Core.GameManagerBase) });
									if (createGameMethod != null)
									{
										game = createGameMethod.Invoke(null, new object[] { campaign, gameManager });
										Logger.Info("[COOP] Workaround: Game.CreateGame returned {t}", game?.GetType().Name ?? "null");

										// LIFECYCLE METODLARINI ÇAĞIRMAYIN!
										// OnGameLoaded, DoLoading vb. metodlar oyun tamamen hazır olmadan çağrılamaz
										// Chat UI crash'i lifecycle metodları nedeniyle oluyor
										Logger.Info("[COOP] Workaround: Skipping lifecycle methods (game state not ready)");
									}
									else
									{
										Logger.Warn("[COOP] Workaround: Game.CreateGame method not found");
									}
								}
								catch (Exception ex)
								{
									Logger.Error(ex, "[COOP] Workaround: Failed to create Game");
								}
							}
							else
							{
								Logger.Warn("[COOP] Workaround: Could not find required types (Campaign, CampaignGameMode, Game, EditorGameManager)");
							}

							// LoadResult property'lerini ayarla - Root'a Game koy (GameData değil!)
							// Game.LoadSaveGame LoadResult.Root'u Game'e cast ediyor
							loadResultType.GetProperty("MetaData")?.SetValue(loadResult, metaData);
							loadResultType.GetProperty("Root")?.SetValue(loadResult, game); // GameData yerine Game!
							loadResultType.GetProperty("Successful")?.SetValue(loadResult, true);
							loadResultType.GetProperty("Errors")?.SetValue(loadResult, null);

							Logger.Info("[COOP] Workaround: LoadResult created with Successful={s}, Root={r}, MetaData={m}",
								loadResult.Successful, game?.GetType().Name ?? "null", metaData?.GetType().Name ?? "null");
							return new LoadGameResult(loadResult, null);
						}
						else
						{
							Logger.Error("[COOP] Workaround: No parameterless constructor found in LoadResult!");
						}
					}
				}

				Logger.Warn("[COOP] Workaround: Could not create LoadResult from FileDriver.Load");
				return null;
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] TryLoadViaFileDriverWorkaround failed.");
				return null;
			}
		}

		public static LoadGameResult LoadSaveGameData(string saveName, ISaveDriver driver)
		{
			saveName = saveName?.Trim('"').Trim('\'');
			if (string.IsNullOrWhiteSpace(saveName))
			{
				Logger.Error("[COOP] LoadSaveGameData: saveName boş.");
				return null;
			}
			try
			{
				Type saveManagerType = ReflectionCache.SaveManagerType;

				if (saveManagerType == null)
				{
					Logger.Error("[COOP] LoadSaveGameData: TaleWorlds.SaveSystem.SaveManager tipi bulunamadı.");
					return null;
				}

				Logger.Info("[COOP] LoadSaveGameData: driverType='{d}', saveName='{n}'", driver?.GetType().Name ?? "null", saveName);

				// Load(string, ISaveDriver, bool) — loadAsLateInitialize=true ile çağır.
				// Bu zorunludur: false (veya 2-param overload) kullanılırsa LoadCallbackInitializator
				// oluşturulmaz ve Game.LoadSaveGame içindeki loadResult.InitializeObjects() NullReferenceException fırlatır.
				MethodInfo loadMethod = ReflectionCache.SaveManagerLoadMethod3Param;

				LoadResult loadResult;

				if (loadMethod != null)
				{
					Logger.Info("[COOP] LoadSaveGameData: Load(string,ISaveDriver,bool) bulundu — loadAsLateInitialize=true.");
					loadResult = (LoadResult)loadMethod.Invoke(null, new object[] { saveName, driver, true });
				}
				else
				{
					// 3-param overload yoksa 2-param fallback (loadAsLateInitialize kontrol edilemez)
					Logger.Warn("[COOP] LoadSaveGameData: Load(string,ISaveDriver,bool) bulunamadı — 2-param fallback deneniyor.");
					MethodInfo loadMethod2 = ReflectionCache.SaveManagerLoadMethod2Param;
					if (loadMethod2 == null)
					{
						Logger.Error("[COOP] LoadSaveGameData: Hiçbir Load overload bulunamadı.");
						foreach (var m in saveManagerType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
							if (m.Name == "Load")
								Logger.Warn("[COOP]   SaveManager.Load overload: ({0})", string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name)));
						return null;
					}
					loadResult = (LoadResult)loadMethod2.Invoke(null, new object[] { saveName, driver });
				}

				if (loadResult == null)
				{
					Logger.Error("[COOP] LoadSaveGameData: SaveManager.Load null döndürdü.");
					return null;
				}

				// Sonuç analizi
				bool successful = loadResult.Successful;
				string errorInfo = "";
				string errorMessage = "";
				try
				{
					var errorsProp = loadResult.GetType().GetProperty("Errors");
					if (errorsProp != null)
					{
						var errorsArray = errorsProp.GetValue(loadResult) as Array;
						if (errorsArray != null && errorsArray.Length > 0)
						{
							var errorMessages = new List<string>();
							foreach (var err in errorsArray)
							{
								var msgProp = err.GetType().GetProperty("Message");
								if (msgProp != null)
								{
									var msg = msgProp.GetValue(err)?.ToString();
									if (!string.IsNullOrEmpty(msg))
									{
										errorMessages.Add(msg);
										if (string.IsNullOrEmpty(errorMessage))
											errorMessage = msg;
									}
								}
							}
							errorInfo = $", Errors=[{string.Join("; ", errorMessages)}]";
						}
					}
				}
				catch { }
				Logger.Info("[COOP] LoadSaveGameData: Successful={s}{e}", successful, errorInfo);

				// "Not implemented" hatası alırsak AsyncFileSaveDriver ile dene
				if (!successful && errorMessage.Contains("Not implemented"))
				{
					Logger.Warn("[COOP] LoadSaveGameData: 'Not implemented' hatası - AsyncFileSaveDriver deneniyor...");

					Type asyncDriverType = ReflectionCache.AsyncFileSaveDriverType;

					if (asyncDriverType != null)
					{
						var asyncDriver = Activator.CreateInstance(asyncDriverType);
						Logger.Info("[COOP] LoadSaveGameData: AsyncFileSaveDriver deneniyor...");
						MethodInfo boolLoad = ReflectionCache.SaveManagerLoadMethod3Param;
						LoadResult asyncResult = boolLoad != null
							? (LoadResult)boolLoad.Invoke(null, new object[] { saveName, asyncDriver, true })
							: null;

						if (asyncResult != null && asyncResult.Successful)
						{
							Logger.Info("[COOP] LoadSaveGameData: AsyncFileSaveDriver SUCCESS!");
							return new LoadGameResult(asyncResult, null);
						}
						Logger.Warn("[COOP] LoadSaveGameData: AsyncFileSaveDriver da başarısız.");
					}
					else
					{
						Logger.Error("[COOP] LoadSaveGameData: AsyncFileSaveDriver tipi bulunamadı.");
					}

					Logger.Warn("[COOP] LoadSaveGameData: FileDriver workaround'a düşülüyor...");
					return TryLoadViaFileDriverWorkaround(saveName, driver);
				}

				return new LoadGameResult(loadResult, null);
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] LoadSaveGameData reflection failed.");
				return null;
			}
		}

		/// <summary>Eski ISaveDriver imzası — InMemDriver akışı için, SaveData.cs'den çağrılır.</summary>
		public static LoadGameResult LoadSaveGameData(ISaveDriver driver)
		{
			try
			{
				// SaveManager.Load(ISaveDriver) — eski/network akışı için
				Type saveManagerType = ReflectionCache.SaveManagerType;
				MethodInfo m = ReflectionCache.SaveManagerLoadMethod1Param;

				if (saveManagerType != null && m != null)
				{
					Logger.Info("[COOP] LoadSaveGameData(ISaveDriver): SaveManager.Load(ISaveDriver) çağrılıyor.");
					LoadResult lr = (LoadResult)m.Invoke(null, new object[] { driver });
					return lr != null ? new LoadGameResult(lr, null) : null;
				}
				Logger.Warn("[COOP] LoadSaveGameData(ISaveDriver): SaveManager.Load(ISaveDriver) bulunamadı — returning null.");
				return null;
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP] LoadSaveGameData(ISaveDriver) reflection failed.");
				return null;
			}
		}
	}
}
