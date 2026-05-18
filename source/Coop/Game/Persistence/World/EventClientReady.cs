using System;
using System.Text;
using JetBrains.Annotations;
using NLog;
using RailgunNet.Logic;

namespace Coop.Game.Persistence.World
{
	public class EventClientReady : RailEvent
	{
		[EventData]
		public string HeroStringId { get; set; }

		[EventData]
		public string HeroNameBase64 { get; set; }

		[EventData]
		public string CultureStringId { get; set; }

		[EventData]
		public bool IsFemale { get; set; }

		public EventClientReady([NotNull] IEnvironmentServer environment)
		{
			this.environment = environment;
		}

		public EventClientReady()
		{
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			if (this.environment == null)
			{
				return;
			}
			string heroName = DecodeName(this.HeroNameBase64);
			Logger.Info("[COOP] Client ready event received for hero '{id}' ({name}).", this.HeroStringId, heroName);
			this.environment.OnClientReady(sender, this.HeroStringId, heroName, this.CultureStringId, this.IsFemale);
		}

		private static string DecodeName(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return "Coop Player";
			}
			try
			{
				return Encoding.UTF8.GetString(Convert.FromBase64String(value));
			}
			catch
			{
				return "Coop Player";
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		[CanBeNull]
		private readonly IEnvironmentServer environment;
	}
}
