using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using Coop.Common;
using Coop.Game.Behaviour;
using Coop.Game.Chat;
using Coop.Game.Persistence;
using Coop.Game.Persistence.World;
using Coop.Game.SaveTransfer;
using Coop.Multiplayer;
using Coop.Multiplayer.Network;
using Coop.Network;
using JetBrains.Annotations;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.SaveSystem;

namespace Coop.Game
{
	public class CoopClient : IUpdateable
	{
		private static TaleWorlds.CampaignSystem.Campaign CreateCampaignInstance()
		{
			Type campaignGameModeType = AppDomain.CurrentDomain.GetAssemblies()
				.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
				.FirstOrDefault(t => t.FullName == "TaleWorlds.CampaignSystem.CampaignGameMode");
			
			Type campaignType = AppDomain.CurrentDomain.GetAssemblies()
				.SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
				.FirstOrDefault(t => t.FullName == "TaleWorlds.CampaignSystem.Campaign");
			
			if (campaignGameModeType != null && campaignType != null)
			{
				object campaignGameMode = Enum.GetValues(campaignGameModeType).GetValue(1);
				var ctor = campaignType.GetConstructor(new[] { campaignGameModeType });
				if (ctor != null)
				{
					return ctor.Invoke(new[] { campaignGameMode }) as TaleWorlds.CampaignSystem.Campaign;
				}
			}
			return null;
		}

		private CoopClient()
		{
			this.session = new GameSession(new SaveData());
			this.netManager = new LiteNetManagerClient(this.session);
			this.GameState = new CoopGameState();
			this.Events = new CoopEvents();
			this.Events.OnSaveReceived.AddNonSerializedListener(this, new Action<string>(this.OnSaveReceived));
			// OnConnectionCreated'i hemen register et — kampanya yüklü olmadan önce de bağlantı gelebilir
			this.session.OnConnectionCreated += this.ConnectionCreated;
		}

		public static CoopClient Instance
		{
			get
			{
				return CoopClient.instance.Value;
			}
		}

		public CoopGameState GameState { get; }

		public CoopEvents Events { get; }

		public bool Connected
		{
			get
			{
				return this.netManager.Connected;
			}
		}

		/// <summary>Bu process save transfer ile bağlanan client rolündeyse true — host (coop.start_local_server) ise false.</summary>
		public bool IsClientRole { get; private set; }

		public bool ClientGameplayReady { get; private set; }

		// NEW: expose whether a pending load path exists (set by OnSaveReceived)
		public bool HasPendingLoadPath
		{
			get
			{
				// Access private field via existing mechanism (m_PendingSaveLoadPath is defined below)
				return pendingSaveLoadPath != null;
			}
		}

		/// <summary>Pending load state'i temizle — watchdog timeout veya başarılı yüklemeden sonra çağrılır.</summary>
		public void ResetLoadState()
		{
			pendingSaveLoadPath = null;
			saveLoadInProgress = false;
			saveLoadWatchdog = null;
			CoopClient.Logger.Info("[COOP] Load state reset.");
		}

		public void Update(TimeSpan frameTime)
		{
			this.netManager.Update(frameTime);
			PersistenceClient persistence = this.persistence;
			if (persistence != null && this.persistenceConnected)
			{
				persistence.Update(frameTime);
			}

			CoopRuntimeGuards.Update(frameTime);

			// Tick-poll: load'u temiz frame başında çalıştır (GameLoopRunner.Update()'ten ÖNCE)
			if (pendingSaveLoadPath != null && !saveLoadInProgress)
			{
				string path = pendingSaveLoadPath;
				pendingSaveLoadPath = null;
				saveLoadInProgress = true;
				CoopClient.Logger.Info("[COOP] Update: LoadSaveFile çağrılıyor '{path}'.", path);
				TaleWorlds.Library.InformationManager.DisplayMessage(
					new TaleWorlds.Library.InformationMessage("[COOP] Campaign save yükleniyor..."));
				CoopClient.LoadSaveFile(path);
			}
			else if (saveLoadInProgress && saveLoadWatchdog != null
				 && saveLoadWatchdog.Elapsed.TotalSeconds > 60
		         && TaleWorlds.CampaignSystem.Campaign.Current == null)
			{
				CoopClient.Logger.Error("[COOP] Load watchdog: 60s geçti, Campaign yüklenemedi.");
				TaleWorlds.Library.InformationManager.DisplayMessage(
					new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: Load timeout. 'coop.load_save' ile tekrar dene.",
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
				saveLoadInProgress = false;
				saveLoadWatchdog = null;
			}

			// Bağlantı watchdog: Bağlantı çok uzun sürerse veya başarısız olursa uyarı göster
			if (connectionWatchdog != null)
			{
				double elapsedSeconds = connectionWatchdog.Elapsed.TotalSeconds;
				
				// Bağlantı başarılı olduysa watchdog'u durdur
				if (this.Connected)
				{
					if (elapsedSeconds > 1.0) // En az 1 saniye geçtiyse logla
					{
						CoopClient.Logger.Info("[COOP] Connection established after {s:F1} seconds.", elapsedSeconds);
					}
					connectionWatchdog = null;
					connectionWarningShown = false;
				}
				// 10 saniye geçti ve hâlâ bağlanmadıysa uyarı göster (bir kere)
				else if (elapsedSeconds > CONNECTION_WARNING_SECONDS && !connectionWarningShown)
				{
					connectionWarningShown = true;
					CoopClient.Logger.Warn("[COOP] Connection taking longer than expected (> {s}s). Host may be unreachable or firewall may be blocking UDP 4201.", CONNECTION_WARNING_SECONDS);
					TaleWorlds.Library.InformationManager.DisplayMessage(
						new TaleWorlds.Library.InformationMessage(
							string.Format("[COOP] UYARI: {0}s geçti, hâlâ bağlanamadı. Host'un çalıştığını ve firewall'un açık olduğunu kontrol et.", CONNECTION_WARNING_SECONDS),
							TaleWorlds.Library.Color.FromUint(0xFF8800u)));
				}
				// 30 saniye geçti ve hâlâ bağlanmadıysa hata göster
				else if (elapsedSeconds > CONNECTION_TIMEOUT_SECONDS)
				{
					CoopClient.Logger.Error("[COOP] Connection timeout after {s}s. Giving up.", CONNECTION_TIMEOUT_SECONDS);
					TaleWorlds.Library.InformationManager.DisplayMessage(
						new TaleWorlds.Library.InformationMessage(
							"[COOP] HATA: Bağlantı zaman aşımı. Host'u kontrol et: 'coop.start_local_server' çalışıyor mu?",
							TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					connectionWatchdog = null;
					
					// Bağlantıyı temizle
					try
					{
						this.netManager.Disconnect(EDisconnectReason.ClientLeft);
					}
					catch { }
				}
			}
		}

		public void Connect(IPAddress ip, int iPort)
		{
			CoopClient.Logger.Info("[COOP] CoopClient.Connect() başlatıldı → {ip}:{port}", ip, iPort);
			
			// Önceki bağlantı watchdog'ını sıfırla
			connectionWatchdog = null;
			connectionWarningShown = false;
			this.ClientGameplayReady = false;
			
			// Mod versiyonu kontrolü
			int clientVersion = Protocol.Version;
			CoopClient.Logger.Info("[COOP] Client mod version: {version}", clientVersion);
			
			this.serverIp = ip;
			this.netManager.Connect(ip, iPort);
			
			// Bağlantı watchdog'ını başlat
			connectionWatchdog = System.Diagnostics.Stopwatch.StartNew();
			CoopClient.Logger.Info("[COOP] CoopClient.Connect() — LiteNetManagerClient.Connect() çağrısı tamamlandı, LiteNetLib bağlantı kuyruğa alındı. Connection watchdog başlatıldı.");
			
			TaleWorlds.Library.InformationManager.DisplayMessage(
				new TaleWorlds.Library.InformationMessage(
					string.Format("[COOP] Sunucuya bağlanılıyor: {0}:{1}...", ip, iPort)));
		}

		private void OnSaveReceived(string savePath)
		{
			// Bu metod ana thread'de çalışır (GameLoopRunner.Update() içinde).
			// StartNewGame'i buradan doğrudan çağırmak YASAK — frame stack'i içinde oluruz.
			// Sadece flag set ediyoruz; Update() tick'i temiz frame başında tüketir.
			CoopClient.Logger.Info("[COOP] OnSaveReceived: path='{path}' — queuing load for next tick.", savePath);
			
			this.IsClientRole = true;
			this.ClientGameplayReady = false;
			pendingSaveLoadPath = savePath;
			saveLoadWatchdog = System.Diagnostics.Stopwatch.StartNew();
			TaleWorlds.Library.InformationManager.DisplayMessage(
				new TaleWorlds.Library.InformationMessage("[COOP] Save alındı — sonraki frame'de yükleniyor..."));
		}

		private static void LoadSaveFile(string savePath)
		{
			try
			{
				// Bazı sistemlerde path çift tırnak içinde gelebilir (deploy.ps1 / MSBuild kaynakları) — temizle
				savePath = savePath.Trim('"');
				CoopClient.Logger.Info("[COOP] LoadSaveFile: savePath='{path}'", savePath);

				// 1. Dosyanın var olduğunu doğrula
				if (!System.IO.File.Exists(savePath))
				{
					CoopClient.Logger.Error("[COOP] LoadSaveFile: dosya bulunamadı: '{path}'", savePath);
					TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: Save dosyası bulunamadı: " + savePath,
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					return;
				}

				// 2. Gerçek API: SaveManager.Load(string saveName, ISaveDriver driver)
				// FileDriver Bannerlord'un save klasörünü baz alır — saveName = uzantısız dosya adı
				string saveName = System.IO.Path.GetFileNameWithoutExtension(savePath);
				CoopClient.Logger.Info("[COOP] LoadSaveFile: saveName='{n}', FileDriver oluşturuluyor...", saveName);

				// FileDriver'ı reflection ile oluştur (public constructor var)
				Type fileDriverType = AppDomain.CurrentDomain.GetAssemblies()
					.SelectMany(a => { try { return a.GetTypes(); } catch { return System.Type.EmptyTypes; } })
					.FirstOrDefault(t => t.FullName == "TaleWorlds.SaveSystem.FileDriver");

				if (fileDriverType == null)
				{
					CoopClient.Logger.Error("[COOP] LoadSaveFile: TaleWorlds.SaveSystem.FileDriver tipi bulunamadı.");
					TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: FileDriver bulunamadı — log'a bakın.",
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					return;
				}

				// FileDriver'ın yapıcısını bul — v1.3.x için SavePath property'sini ayarla
				ISaveDriver fileDriver = null;
				string saveDir = System.IO.Path.GetDirectoryName(savePath);
				var ctors = fileDriverType.GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
				CoopClient.Logger.Info("[COOP] LoadSaveFile: FileDriver ctors: {c}", string.Join(" | ", ctors.Select(c => "(" + string.Join(",", c.GetParameters().Select(p => p.ParameterType.Name)) + ")")));

				// Önce string(path) alan ctor dene — en güvenilir yöntem
				foreach (var ctor in ctors)
				{
					var parms = ctor.GetParameters();
					if (parms.Length == 1 && parms[0].ParameterType == typeof(string))
					{
						fileDriver = (ISaveDriver)ctor.Invoke(new object[] { saveDir });
						CoopClient.Logger.Info("[COOP] LoadSaveFile: FileDriver('{d}') oluşturuldu.", saveDir);
						break;
					}
				}
				// Fallback: parametresiz ctor + SavePath ayarla
				if (fileDriver == null)
				{
					foreach (var ctor in ctors)
					{
						var parms = ctor.GetParameters();
						if (parms.Length == 0)
						{
							fileDriver = (ISaveDriver)ctor.Invoke(null);
							CoopClient.Logger.Info("[COOP] LoadSaveFile: FileDriver() oluşturuldu (parametresiz).");
							break;
						}
					}
				}
				if (fileDriver == null)
				{
					CoopClient.Logger.Error("[COOP] LoadSaveFile: FileDriver oluşturulamadı — ctor listesi log'a bakın.");
					TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: FileDriver oluşturulamadı.",
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					return;
				}

				// v1.3.x: FileDriver'ın SavePath property'sini reflection ile ayarla (gerekirse)
				try
				{
					var savePathProp = fileDriverType.GetProperty("SavePath", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
					if (savePathProp != null && savePathProp.CanWrite)
					{
						// PlatformDirectoryPath tipinde — constructor ile oluştur
						var platformPathType = savePathProp.PropertyType;
						var pathCtor = platformPathType.GetConstructor(new[] { typeof(string) });
						if (pathCtor != null)
						{
							var platformPath = pathCtor.Invoke(new object[] { saveDir });
							savePathProp.SetValue(fileDriver, platformPath);
							CoopClient.Logger.Info("[COOP] LoadSaveFile: FileDriver.SavePath = '{d}' ayarlandı.", saveDir);
						}
					}
					else
					{
						CoopClient.Logger.Debug("[COOP] LoadSaveFile: FileDriver.SavePath property yazılabilir değil veya bulunamadı.");
					}
				}
				catch (Exception ex)
				{
					CoopClient.Logger.Warn(ex, "[COOP] LoadSaveFile: FileDriver.SavePath ayarlanamadı (gerekirse log incele).");
				}

				// 3. SaveLoad.LoadSaveGameData(saveName, fileDriver) → LoadResult
				CoopClient.Logger.Info("[COOP] LoadSaveFile: SaveLoad.LoadSaveGameData('{n}', FileDriver) çağrılıyor...", saveName);
				LoadGameResult result = SaveLoad.LoadSaveGameData(saveName, fileDriver);
				if (result == null)
				{
					CoopClient.Logger.Error("[COOP] LoadSaveFile: LoadSaveGameData null döndürdü.");
					TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: Save verisi okunamadı — log'a bakın.",
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					return;
				}

				CoopClient.Logger.Info("[COOP] LoadSaveFile: LoadSaveGameData başarılı. Successful={s}", result.LoadResult?.Successful);

				if (result.LoadResult == null || !result.LoadResult.Successful)
				{
					// Detaylı hata bilgisi için LoadResult içeriğini incele
					string errorDetail = "null";
					if (result.LoadResult != null)
					{
						// Errors array'ini kontrol et (LoadError[] tipinde)
						var errorsProp = result.LoadResult.GetType().GetProperty("Errors");
						if (errorsProp != null)
						{
							var errorsArray = errorsProp.GetValue(result.LoadResult) as Array;
							if (errorsArray != null && errorsArray.Length > 0)
							{
								var errorMessages = new System.Collections.Generic.List<string>();
								foreach (var err in errorsArray)
								{
									var msgProp = err.GetType().GetProperty("Message");
									if (msgProp != null)
									{
										var msg = msgProp.GetValue(err)?.ToString();
										if (!string.IsNullOrEmpty(msg))
											errorMessages.Add(msg);
									}
								}
								errorDetail = $"Errors=[{string.Join("; ", errorMessages)}]";
							}
							else
							{
								errorDetail = "Errors array empty";
							}
						}
						else
						{
							var metaData = result.LoadResult.GetType().GetProperty("MetaData")?.GetValue(result.LoadResult);
							errorDetail = $"MetaData={metaData}, Successful={result.LoadResult.Successful}";
						}
					}
					CoopClient.Logger.Error("[COOP] LoadSaveFile: LoadResult başarısız — {detail}", errorDetail);
					TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
						"[COOP] HATA: Save yüklenemedi. Log'a bakın.",
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
					return;
				}

				// 4. SandBoxGameManager ile save loading yap - Chat UI devre dışı bırakıldı
				CoopClient.Logger.Info("[COOP] LoadSaveFile: Calling SaveLoad.LoadGame with SandBoxGameManager...");
				TaleWorlds.Library.InformationManager.DisplayMessage(
					new TaleWorlds.Library.InformationMessage("[COOP] Campaign save yükleniyor..."));
				SaveLoad.LoadGame(result.LoadResult);
				CoopClient.Logger.Info("[COOP] LoadSaveFile: SaveLoad.LoadGame completed; waiting for native GameLoadingState to finish.");
				
				// External clients must finish their local character/party setup before entity sync starts.
				try
				{
					if (Instance.IsClientRole && !Coop.IsServer)
					{
						CoopClient.Logger.Info("[COOP] LoadSaveFile: persistence connection deferred until client character is ready.");
					}
					else
					{
						CoopClient.Logger.Info("[COOP] LoadSaveFile: Initializing persistence connection...");
						Instance.InitPersistenceConnection();
						CoopClient.Logger.Info("[COOP] LoadSaveFile: Persistence connection initialized.");
					}
				}
				catch (Exception ex2)
				{
					CoopClient.Logger.Warn(ex2, "[COOP] LoadSaveFile: InitPersistenceConnection failed.");
				}
				
				CoopClient.Logger.Info("[COOP] LoadSaveFile: Save loaded, waiting for GameLoadedBehaviour to setup client party.");
			}
			catch (Exception ex)
			{
				CoopClient.Logger.Error(ex, "[COOP] LoadSaveFile failed — critical exception during save loading.");
				TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
					"[COOP] CRITICAL ERROR: Save loading failed — see logs for details.",
					TaleWorlds.Library.Color.FromUint(0xFF4444u)));
				
				// Her durumda load state'i sıfırla — aksi halde tekrar denenemez
				try
				{
					Instance.ResetLoadState();
					CoopClient.Logger.Info("[COOP] Load state reset after exception — you can retry with coop.load_save.");
				}
				catch (Exception resetEx)
				{
					CoopClient.Logger.Error(resetEx, "[COOP] CRITICAL: ResetLoadState also failed — manual restart may be needed.");
				}
				
				// Stack trace'i logla
				CoopClient.Logger.Error("[COOP] Stack trace: {trace}", ex.StackTrace);
			}
		}

		private void Init()
		{
			this.session.OnConnectionCreated += this.ConnectionCreated;
			bool flag = this.session.Connection != null;
			if (flag)
			{
				this.ConnectionCreated(this.session.Connection);
			}
		}

		[CanBeNull]
		public IEnvironmentClient ClientEnvironment
		{
			get
			{
				return this.clientEnv;
			}
		}

		private void TryInitPersistence(ConnectionClient con)
		{
			if (con == null) return;
			if (con.State != EConnectionState.ClientConnected)
			{
				Logger.Info("[COOP] TryInitPersistence: state={s} — ClientConnected değil, atlanıyor.", con.State);
				return;
			}
			if (persistence == null)
			{
				clientEnv = new GameEnvironmentClient();
				persistence = new PersistenceClient(clientEnv);
				Logger.Info("[COOP] TryInitPersistence: PersistenceClient oluşturuldu.");
			}
			// Host ise campaign zaten yüklü — hemen bağla
			if (CoopServer.Instance.Current != null)
			{
				persistence.SetConnection(con);
				persistenceConnected = true;
				Logger.Info("[COOP] TryInitPersistence: host — persistence hemen bağlandı.");
			}
			else
			{
				// Client: campaign yüklenene kadar bekle
				pendingConnection = con;
				Logger.Info("[COOP] TryInitPersistence: client — pendingConnection set edildi, persistence={p}.",
					persistence != null ? "OK" : "NULL");
			}
		}

		/// <summary>Campaign tamamen yüklendikten sonra çağrılır — entity sync'i başlatır.</summary>
		public void InitPersistenceConnection()
		{
			Logger.Info("[COOP] InitPersistenceConnection: pending={p}, persistence={ps}, connected={c}.",
				pendingConnection != null ? "OK" : "NULL",
				persistence != null ? "OK" : "NULL",
				persistenceConnected);

			if (persistenceConnected)
			{
				this.FlushPendingClientReady();
				return;
			}

			// Fallback: TryInitPersistence state guard'ı geçemediyse burada oluştur
			if (pendingConnection != null && persistence == null)
			{
				Logger.Warn("[COOP] InitPersistenceConnection: persistence null — geç oluşturuluyor.");
				clientEnv = new GameEnvironmentClient();
				persistence = new PersistenceClient(clientEnv);
			}

			if (pendingConnection != null && persistence != null)
			{
				Logger.Info("[COOP] InitPersistenceConnection: SetConnection çağrılıyor.");
				persistence.SetConnection(pendingConnection);
				pendingConnection = null;
				persistenceConnected = true;
			}
			else
			{
				Logger.Info("[COOP] InitPersistenceConnection: pending connection yok — entity sync henüz başlatılmadı.");
			}
			this.FlushPendingClientReady();
		}

		private void ConnectionCreated(ConnectionClient con)
		{
			bool flag = con == null;
			if (flag)
			{
				throw new ArgumentNullException("con");
			}
			this.TryInitPersistence(con);
			con.OnClientJoined += this.OnJoined;
			con.OnDisconnect += this.Disconnect;
		}

		private void OnJoined(ConnectionClient con)
		{
			this.TryInitPersistence(con);
			
			// Log dosyasını client olarak rename et
			try
			{
				Common.Logging.RenameLogBasedOnRole(isClient: true);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] Failed to rename log file for client role");
			}
			
			// Bu client aynı zamanda host ise save indirme — zaten kampanya yüklü
			if (CoopServer.Instance.Current != null)
			{
				Logger.Info("[COOP] OnJoined: bu istemci aynı zamanda host, save transfer atlanıyor.");
				this.Events.OnClientConnectedToServer.Invoke();
				return;
			}

			this.IsClientRole = true;
			this.ClientGameplayReady = false;
			this.Events.OnClientConnectedToServer.Invoke();
			
			// Client: save transfer başlat
			Logger.Info("[COOP] OnJoined: Save transfer başlatılıyor...");
			SaveTransferClient saveTransferClient = new SaveTransferClient();
			saveTransferClient.OnStatusMessage = (msg) => 
			{
				Logger.Info("[COOP-ST] {msg}", msg);
				TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(msg));
			};
			saveTransferClient.BeginReceive(this.serverIp, this.Events);
			
			// Client: karakter seçimi save yüklendikten sonra CoopHeroSelectBehavior tarafından açılacak
			Logger.Info("[COOP] OnJoined: Bağlantı kuruldu. Save yüklendikten sonra karakter seçimi açılacak.");
			TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
				"[COOP] Bağlantı kuruldu! Save yükleniyor...",
				TaleWorlds.Library.Color.FromUint(0x00FF88u)));
		}

		public void NotifyClientReady(Hero hero)
		{
			if (hero == null)
			{
				Logger.Warn("[COOP] NotifyClientReady: hero is null.");
				return;
			}
			this.pendingClientReady = ClientReadyPayload.FromHero(hero);
			if (this.IsClientRole && !Coop.IsServer && !this.persistenceConnected)
			{
				Logger.Info("[COOP] NotifyClientReady: client character is ready; starting persistence connection.");
				this.InitPersistenceConnection();
			}
			this.FlushPendingClientReady();
		}

		private void FlushPendingClientReady()
		{
			if (this.pendingClientReady == null || this.persistence == null || !this.persistenceConnected)
			{
				return;
			}
			try
			{
				this.persistence.SendClientReady(
					this.pendingClientReady.HeroStringId,
					this.pendingClientReady.HeroNameBase64,
					this.pendingClientReady.CultureStringId,
					this.pendingClientReady.IsFemale,
					this.pendingClientReady.HeroData);
				Logger.Info("[COOP] Client ready sent for hero '{id}'.", this.pendingClientReady.HeroStringId);
				this.ClientGameplayReady = true;
				this.pendingClientReady = null;
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "[COOP] FlushPendingClientReady failed; will retry on next persistence init.");
			}
		}

		public void Disconnect()
		{
			PersistenceClient persistence = this.persistence;
			if (persistence != null)
			{
				persistence.SetConnection(null);
			}
			this.persistenceConnected = false;
			this.pendingConnection = null;
			this.pendingClientReady = null;
			this.ClientGameplayReady = false;
		}

		public override string ToString()
		{
			bool flag = this.session.Connection == null;
			string text;
			if (flag)
			{
				text = "Client not connected.";
			}
			else
			{
				text = string.Format("{0}", this.session.Connection);
			}
			return text;
		}

		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		private static readonly Lazy<CoopClient> instance = new Lazy<CoopClient>(() => new CoopClient());

		[CanBeNull]
		private IPAddress serverIp;

		[CanBeNull]
		private ConnectionClient pendingConnection;

		// Pending save load — set by OnSaveReceived (main thread), consumed by Update() tick (clean frame)
		[CanBeNull]
		private volatile string pendingSaveLoadPath;
		private volatile bool saveLoadInProgress;
		private System.Diagnostics.Stopwatch saveLoadWatchdog;

		// Connection watchdog — tracks connection attempt and warns if it takes too long
		private System.Diagnostics.Stopwatch connectionWatchdog;
		private bool connectionWarningShown;
		private const int CONNECTION_WARNING_SECONDS = 10;
		private const int CONNECTION_TIMEOUT_SECONDS = 30;

		[NotNull]
		private readonly LiteNetManagerClient netManager;

		[NotNull]
		private readonly GameSession session;

		[CanBeNull]
		private PersistenceClient persistence;

		[CanBeNull]
		private GameEnvironmentClient clientEnv;

		[CanBeNull]
		private ClientReadyPayload pendingClientReady;

		private bool persistenceConnected;

		private sealed class ClientReadyPayload
		{
			public string HeroStringId { get; private set; }
			public string HeroNameBase64 { get; private set; }
			public string CultureStringId { get; private set; }
			public bool IsFemale { get; private set; }
			public string HeroData { get; private set; }

			public static ClientReadyPayload FromHero(Hero hero)
			{
				string heroName = hero.Name != null ? hero.Name.ToString() : hero.StringId;
				if (string.IsNullOrEmpty(heroName))
				{
					heroName = "Coop Player";
				}
				string encodedName = Convert.ToBase64String(Encoding.UTF8.GetBytes(heroName));
				while (encodedName.Length > 63 && heroName.Length > 1)
				{
					heroName = heroName.Substring(0, heroName.Length - 1);
					encodedName = Convert.ToBase64String(Encoding.UTF8.GetBytes(heroName));
				}
				return new ClientReadyPayload
				{
					HeroStringId = hero.StringId ?? string.Empty,
					HeroNameBase64 = encodedName,
					CultureStringId = (hero.Culture != null) ? hero.Culture.StringId : string.Empty,
					IsFemale = hero.IsFemale,
					HeroData = ClientHeroData.CaptureFromHero(hero)
				};
			}
		}
	}
}
