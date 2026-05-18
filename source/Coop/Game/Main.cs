using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Coop.Common;
using Coop.Game.Behaviour;
using Coop.Game.CLI;
using Coop.Game.Patch;
using Coop.Sync;
using HarmonyLib;
using NLog;
using NLog.Layouts;
using NLog.Targets;
using NoHarmony;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;

namespace Coop.Game
{
	internal class Main : NoHarmonyLoader
	{
		public Main()
		{
			Main.Instance = this;
			AppDomain.CurrentDomain.UnhandledException += Main.OnUnhandledException;
			this.Updateables.Add(CoopClient.Instance);
			this.Updateables.Add(GameLoopRunner.Instance);
		}

		public static Main Instance { get; private set; }

		public UpdateableList Updateables { get; } = new UpdateableList();

		public override void NoHarmonyInit()
		{
			this.initLogger();
		}

		public override void NoHarmonyLoad()
		{
			try
			{
				base.Log(NoHarmonyLoader.LogLvl.Info, "NoHarmonyLoad START");
				base.AddBehavior<InitServerBehaviour>();
				base.AddBehavior<GameLoadedBehaviour>();
				base.AddBehavior<CoopBattleMenuBehavior>();
				base.AddBehavior<CoopHeroSelectBehavior>();
				base.AddBehavior<CoopCharacterCreationBehavior>();
				base.AddBehavior<CoopSettlementBehavior>();
				base.AddBehavior<CoopWorldNotificationBehavior>();
				base.Log(NoHarmonyLoader.LogLvl.Info, "Behaviours added");
				Harmony harmony = new Harmony("com.TaleWorlds.MountAndBlade.Bannerlord");
				base.Log(NoHarmonyLoader.LogLvl.Info, "Harmony created");
				IEnumerable<Type> enumerable;
				try
				{
					enumerable = (from t in Assembly.GetExecutingAssembly().GetTypes()
						where t.IsDefined(typeof(PatchAttribute))
						select t).ToList<Type>();
					base.Log(NoHarmonyLoader.LogLvl.Info, "Patch types collected: " + string.Join(", ", enumerable.Select((Type t) => t.Name)));
				}
				catch (Exception ex)
				{
					NoHarmonyLoader.LogLvl logLvl = NoHarmonyLoader.LogLvl.Warning;
					string text = "WARNING: GetTypes() failed: ";
					Exception ex2 = ex;
					base.Log(logLvl, text + ((ex2 != null) ? ex2.ToString() : null));
					enumerable = new List<Type>(); // skip all patches gracefully
				}
				foreach (Type type in enumerable)
				{
					try
					{
						base.Log(NoHarmonyLoader.LogLvl.Info, "FieldWatcher patch: " + type.Name);
						FieldWatcher.ApplyFieldWatcherPatches(harmony, type);
					}
					catch (Exception ex3)
					{
						NoHarmonyLoader.LogLvl logLvl2 = NoHarmonyLoader.LogLvl.Warning;
						string text2 = "WARNING: FieldWatcher failed on ";
						string name = type.Name;
						string text3 = ": ";
						Exception ex4 = ex3;
						base.Log(logLvl2, text2 + name + text3 + ((ex4 != null) ? ex4.ToString() : null));
						// Do NOT rethrow — skip this patch class and continue
					}
				}
				base.Log(NoHarmonyLoader.LogLvl.Info, "PatchAll START");
				harmony.PatchAll();
				base.Log(NoHarmonyLoader.LogLvl.Info, "PatchAll DONE");
				MPChatVMPatch.Apply(harmony);
				base.Log(NoHarmonyLoader.LogLvl.Info, "MPChatVMPatch applied");
				CharacterCreationUiTickPatch.Apply(harmony);
				base.Log(NoHarmonyLoader.LogLvl.Info, "CharacterCreationUiTickPatch applied");
			}
			catch (Exception ex5)
			{
				NoHarmonyLoader.LogLvl logLvl3 = NoHarmonyLoader.LogLvl.Error;
				string text4 = "ERROR NoHarmonyLoad: ";
				Exception ex6 = ex5;
				base.Log(logLvl3, text4 + ((ex6 != null) ? ex6.ToString() : null) + " — mod partially loaded, some sync may be inactive.");
				// Do NOT rethrow — let game continue to main menu
			}
		}

		protected override void OnGameStart(TaleWorlds.Core.Game game, IGameStarter gameStarterObject)
		{
			base.OnGameStart(game, gameStarterObject);
			string typeName = game?.GameType?.GetType().Name ?? "";
			Main.Logger.Info("[COOP] OnGameStart: GameType={t}", typeName);
			if (typeName == "CustomGame")
			{
				try
				{
					Main.Logger.Info("[COOP] CustomBattle/Sandbox algılandı — server başlatılıyor.");
					string text = CoopServer.Instance.StartServerSandbox();
					Main.Logger.Info("[COOP] StartServerSandbox sonuç: {r}", text);
				}
				catch (Exception ex)
				{
					Main.Logger.Error(ex, "[COOP] StartServerSandbox başarısız.");
				}
			}
		}

		protected override void OnSubModuleUnloaded()
		{
			CoopServer.Instance.ShutDownServer();
			base.OnSubModuleUnloaded();
		}

		protected override void OnApplicationTick(float dt)
		{
			bool isFirstTick = this.isFirstTick;
			if (isFirstTick)
			{
				GameLoopRunner.Instance.SetGameLoopThread();
				this.isFirstTick = false;
			}
			base.OnApplicationTick(dt);
			bool flag = Input.DebugInput.IsControlDown() && Input.DebugInput.IsKeyDown((InputKey)41);
			if (flag)
			{
				DebugConsole.Toggle();
			}
			this.Updateables.UpdateAll(TimeSpan.FromSeconds((double)dt));
		}

		private void initLogger()
		{
			this.Logging = true;
			Target.Register<MbLogTarget>("MbLog");
			global::Coop.Common.Logging.Init(new Target[]
			{
				new MbLogTarget
				{
					Layout = Layout.FromString("[${level:uppercase=true}] ${message}")
				}
			});
		}

		private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
		{
			Exception ex = (Exception)e.ExceptionObject;
			Main.Logger.Fatal(ex, "Unhandled exception");
		}

		private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

		private bool isFirstTick = true;
	}
}
