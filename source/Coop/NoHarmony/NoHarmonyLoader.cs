using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace NoHarmony
{
	public abstract class NoHarmonyLoader : MBSubModuleBase
	{
		public abstract void NoHarmonyInit();

		public abstract void NoHarmonyLoad();

		protected override void OnSubModuleLoad()
		{
			base.OnSubModuleLoad();
			this.NoHarmonyInit();
			bool useConfFile = this.UseConfFile;
			if (useConfFile)
			{
				this.LoadConf();
			}
			this.Log(NoHarmonyLoader.LogLvl.Info, "NoHarmony initilized successfully.");
			this.NoHarmonyLoad();
			this.Log(NoHarmonyLoader.LogLvl.Info, string.Concat(new string[]
			{
				"Pending tasks : ",
				this.ModelDelegates.Count.ToString(),
				" models, ",
				this.BehaviorDelegates.Count.ToString(),
				" behaviors."
			}));
		}

		protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
		{
			base.OnGameStart(game, gameStarterObject);
			bool flag = !(game.GameType is Campaign);
			if (flag)
			{
				this.Log(NoHarmonyLoader.LogLvl.Error, "Game is not a campaign.");
			}
			else
			{
				bool flag2 = this.ModelDelegates.Count != this.ModelModes.Count;
				if (flag2)
				{
					this.Log(NoHarmonyLoader.LogLvl.Error, "Task lost during preprocessing, skiping all models modification.");
				}
				else
				{
					for (int i = 0; i < this.ModelDelegates.Count; i++)
					{
						NoHarmonyLoader.TaskStatus taskStatus = this.ModelDelegates[i](gameStarterObject, this.ModelModes[i]);
						this.TSModels.Add(taskStatus);
					}
				}
			}
		}

		public override void OnGameInitializationFinished(Game game)
		{
			base.OnGameInitializationFinished(game);
			Campaign campaign = game.GameType as Campaign;
			bool flag = campaign == null;
			if (flag)
			{
				this.Log(NoHarmonyLoader.LogLvl.Error, "Game is not a campaign.");
			}
			else
			{
				bool flag2 = this.BehaviorDelegates.Count != this.BehaviorModes.Count;
				if (flag2)
				{
					this.Log(NoHarmonyLoader.LogLvl.Error, "Task lost during preprocessing, skiping all behaviors modification.");
				}
				else
				{
					for (int i = 0; i < this.BehaviorDelegates.Count; i++)
					{
						NoHarmonyLoader.TaskStatus taskStatus = this.BehaviorDelegates[i](campaign, this.BehaviorModes[i]);
						this.TSBehaviors.Add(taskStatus);
					}
				}
			}
		}

		public void AddModel<AddType>() where AddType : GameModel, new()
		{
			this.ModelDelegates.Add(new NoHarmonyLoader.ModelDelegate(this.NHLModel<AddType, GameModel>));
			this.ModelModes.Add(NoHarmonyLoader.TaskMode.Add);
		}

		public void ReplaceModel<AddType, RemoveType>(NoHarmonyLoader.TaskMode m = NoHarmonyLoader.TaskMode.Replace) where AddType : GameModel, new() where RemoveType : GameModel
		{
			bool flag = m == NoHarmonyLoader.TaskMode.Add || m == NoHarmonyLoader.TaskMode.Remove;
			if (!flag)
			{
				this.ModelDelegates.Add(new NoHarmonyLoader.ModelDelegate(this.NHLModel<AddType, RemoveType>));
				this.ModelModes.Add(m);
			}
		}

		public void RemoveModel<RemoveType>() where RemoveType : GameModel
		{
			this.ModelDelegates.Add(new NoHarmonyLoader.ModelDelegate(this.NHLModel<DummyModel, RemoveType>));
			this.ModelModes.Add(NoHarmonyLoader.TaskMode.Remove);
		}

		public void AddBehavior<AddType>() where AddType : CampaignBehaviorBase, new()
		{
			this.BehaviorDelegates.Add(new NoHarmonyLoader.BehaviorDelegate(this.NHLBehavior<AddType, CampaignBehaviorBase>));
			this.BehaviorModes.Add(NoHarmonyLoader.TaskMode.Add);
		}

		public void ReplaceBehavior<AddType, RemoveType>(NoHarmonyLoader.TaskMode m = NoHarmonyLoader.TaskMode.Replace) where AddType : CampaignBehaviorBase, new() where RemoveType : CampaignBehaviorBase
		{
			this.BehaviorDelegates.Add(new NoHarmonyLoader.BehaviorDelegate(this.NHLBehavior<AddType, RemoveType>));
			this.BehaviorModes.Add(m);
		}

		private NoHarmonyLoader.TaskStatus NHLModel<AddType, RemoveType>(IGameStarter gameI, NoHarmonyLoader.TaskMode mode) where AddType : GameModel, new() where RemoveType : GameModel
		{
			IList<GameModel> list = gameI.Models as IList<GameModel>;
			bool flag = list == null;
			NoHarmonyLoader.TaskStatus taskStatus;
			if (flag)
			{
				this.Log(NoHarmonyLoader.LogLvl.Warning, string.Concat(new string[]
				{
					"[COOP] NHLModel: gameI.Models could not be cast to IList<GameModel> — skipping model registration for ",
					typeof(AddType).Name,
					"/",
					typeof(RemoveType).Name,
					"."
				}));
				taskStatus = NoHarmonyLoader.TaskStatus.Error;
			}
			else
			{
				NoHarmonyLoader.TaskStatus taskStatus2 = NoHarmonyLoader.TaskStatus.Pending;
				int num = 0;
				for (int i = 0; i < list.Count; i++)
				{
					bool flag2 = mode != NoHarmonyLoader.TaskMode.Remove && list[i] is AddType;
					if (flag2)
					{
						NoHarmonyLoader.LogLvl logLvl = NoHarmonyLoader.LogLvl.Warning;
						Type typeFromHandle = typeof(AddType);
						this.Log(logLvl, ((typeFromHandle != null) ? typeFromHandle.ToString() : null) + " already installed, skipping.");
						bool flag3 = mode == NoHarmonyLoader.TaskMode.RemoveAndAdd;
						if (!flag3)
						{
							return NoHarmonyLoader.TaskStatus.Warning;
						}
						taskStatus2 = NoHarmonyLoader.TaskStatus.Warning;
					}
					bool flag4 = list[i] is RemoveType;
					if (flag4)
					{
						bool flag5 = mode == NoHarmonyLoader.TaskMode.Replace || mode == NoHarmonyLoader.TaskMode.ReplaceOrAdd;
						if (flag5)
						{
							list[i] = new AddType();
							NoHarmonyLoader.LogLvl logLvl2 = NoHarmonyLoader.LogLvl.Info;
							Type typeFromHandle2 = typeof(RemoveType);
							string text = ((typeFromHandle2 != null) ? typeFromHandle2.ToString() : null);
							string text2 = " found and replaced with ";
							Type typeFromHandle3 = typeof(AddType);
							this.Log(logLvl2, text + text2 + ((typeFromHandle3 != null) ? typeFromHandle3.ToString() : null) + ".");
							return NoHarmonyLoader.TaskStatus.Completed;
						}
						bool flag6 = mode == NoHarmonyLoader.TaskMode.Remove || mode == NoHarmonyLoader.TaskMode.RemoveAndAdd;
						if (flag6)
						{
							list.RemoveAt(i);
							num++;
							i--;
						}
					}
				}
				bool flag7 = mode != NoHarmonyLoader.TaskMode.Replace && mode != NoHarmonyLoader.TaskMode.Remove && taskStatus2 == NoHarmonyLoader.TaskStatus.Pending;
				if (flag7)
				{
					gameI.AddModel(new AddType());
					NoHarmonyLoader.LogLvl logLvl3 = NoHarmonyLoader.LogLvl.Info;
					Type typeFromHandle4 = typeof(AddType);
					this.Log(logLvl3, ((typeFromHandle4 != null) ? typeFromHandle4.ToString() : null) + " added.");
				}
				bool flag8 = mode == NoHarmonyLoader.TaskMode.RemoveAndAdd;
				if (flag8)
				{
					bool flag9 = num == 0;
					if (flag9)
					{
						NoHarmonyLoader.LogLvl logLvl4 = NoHarmonyLoader.LogLvl.Warning;
						Type typeFromHandle5 = typeof(RemoveType);
						this.Log(logLvl4, ((typeFromHandle5 != null) ? typeFromHandle5.ToString() : null) + " not found.");
						taskStatus2 = NoHarmonyLoader.TaskStatus.Warning;
					}
					bool flag10 = taskStatus2 == NoHarmonyLoader.TaskStatus.Pending;
					if (flag10)
					{
						taskStatus2 = NoHarmonyLoader.TaskStatus.Completed;
					}
					taskStatus = taskStatus2;
				}
				else
				{
					bool flag11 = mode == NoHarmonyLoader.TaskMode.Remove && num == 0;
					if (flag11)
					{
						NoHarmonyLoader.LogLvl logLvl5 = NoHarmonyLoader.LogLvl.Warning;
						Type typeFromHandle6 = typeof(RemoveType);
						this.Log(logLvl5, ((typeFromHandle6 != null) ? typeFromHandle6.ToString() : null) + " not found.");
						taskStatus = NoHarmonyLoader.TaskStatus.Warning;
					}
					else
					{
						taskStatus = NoHarmonyLoader.TaskStatus.Completed;
					}
				}
			}
			return taskStatus;
		}

		private NoHarmonyLoader.TaskStatus NHLBehavior<AddType, RemoveType>(Campaign campaign, NoHarmonyLoader.TaskMode mode) where AddType : CampaignBehaviorBase, new() where RemoveType : CampaignBehaviorBase
		{
			try
			{
				CampaignBehaviorManager campaignBehaviorManager = (CampaignBehaviorManager)campaign.CampaignBehaviorManager;
				bool flag = mode > NoHarmonyLoader.TaskMode.Add;
				if (flag)
				{
					RemoveType campaignBehavior = campaign.GetCampaignBehavior<RemoveType>();
					CampaignEventDispatcher.Instance.RemoveListeners(campaignBehavior);
					campaignBehaviorManager.RemoveBehavior<RemoveType>();
				}
				bool flag2 = mode != NoHarmonyLoader.TaskMode.Remove;
				if (flag2)
				{
					campaignBehaviorManager.AddBehavior(new AddType());
				}
				return NoHarmonyLoader.TaskStatus.Completed;
			}
			catch (Exception ex)
			{
				this.Log(LogLvl.Error, "NHLBehavior<" + typeof(AddType).Name + "> failed: " + ex.ToString());
				return NoHarmonyLoader.TaskStatus.Error;
			}
		}

		public void Log(NoHarmonyLoader.LogLvl mLvl, string message)
		{
			bool flag = mLvl.CompareTo(this.MinLogLvl) < 0 || !this.Logging;
			if (!flag)
			{
				switch (mLvl)
				{
				case NoHarmonyLoader.LogLvl.Tracking:
					message = "[Track] " + message;
					break;
				case NoHarmonyLoader.LogLvl.Info:
					message = "[Info] " + message;
					break;
				case NoHarmonyLoader.LogLvl.Warning:
					message = "![Warn] " + message;
					break;
				case NoHarmonyLoader.LogLvl.Error:
					message = "!![Error] " + message + " !!";
					break;
				}
				using (StreamWriter streamWriter = new StreamWriter(this.LogFile, true))
				{
					streamWriter.WriteLine(DateTime.Now.ToString(this.LogDateFormat) + " > " + message);
				}
			}
		}

		public void LoadConf()
		{
		}

		private readonly List<NoHarmonyLoader.BehaviorDelegate> BehaviorDelegates = new List<NoHarmonyLoader.BehaviorDelegate>();

		private readonly List<NoHarmonyLoader.TaskMode> BehaviorModes = new List<NoHarmonyLoader.TaskMode>();

		private readonly List<NoHarmonyLoader.ModelDelegate> ModelDelegates = new List<NoHarmonyLoader.ModelDelegate>();

		private readonly List<NoHarmonyLoader.TaskMode> ModelModes = new List<NoHarmonyLoader.TaskMode>();

		private readonly List<NoHarmonyLoader.TaskStatus> TSBehaviors = new List<NoHarmonyLoader.TaskStatus>();

		private readonly List<NoHarmonyLoader.TaskStatus> TSModels = new List<NoHarmonyLoader.TaskStatus>();

		public string LogDateFormat = "dd/MM/yy HH:mm:ss.fff";

		public string LogFile = "NoHarmony.txt";

		public bool Logging = true;

		public NoHarmonyLoader.LogLvl MinLogLvl = NoHarmonyLoader.LogLvl.Info;

		public NoHarmonyLoader.TypeLog ObjectsToLog = NoHarmonyLoader.TypeLog.None;

		public bool UseConfFile = false;

		public enum LogLvl
		{
			Tracking,
			Info,
			Warning,
			Error
		}

		public enum TaskMode
		{
			Add,
			Replace,
			ReplaceOrAdd,
			RemoveAndAdd,
			Remove
		}

		public enum TaskStatus
		{
			Pending,
			Completed,
			Warning,
			Error
		}

		public enum TypeLog
		{
			None,
			Models,
			Behaviors,
			All
		}

		private delegate NoHarmonyLoader.TaskStatus ModelDelegate(IGameStarter gameStarter, NoHarmonyLoader.TaskMode mode);

		private delegate NoHarmonyLoader.TaskStatus BehaviorDelegate(Campaign campaign, NoHarmonyLoader.TaskMode mode);
	}
}
