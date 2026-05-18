using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using JetBrains.Annotations;
using RailgunNet.Logic;
using RailgunNet.System.Types;

namespace Coop.Game.Persistence.Battle
{
	public class EventArmyState : RailEvent
	{
		[EventData]
		public EntityId BattleEntityId { get; set; }

		public List<EventArmyState.ArmyAgentData> Agents { get; } = new List<EventArmyState.ArmyAgentData>();

		public EventArmyState()
		{
		}

		public EventArmyState([CanBeNull] IEnvironmentClient clientEnv)
		{
			this.clientEnv = clientEnv;
		}

		protected override void Execute(RailRoom room, RailController sender)
		{
			this.Unpack();
			bool flag = this.clientEnv == null;
			if (flag)
			{
				BattleEntityServer battleEntityServer;
				bool flag2 = base.TryFind<BattleEntityServer>(this.BattleEntityId, out battleEntityServer, null);
				if (flag2)
				{
					battleEntityServer.BroadcastArmyState(this);
				}
			}
			else
			{
				this.clientEnv.OnRemoteArmyStateReceived(this.Agents);
			}
		}

		[EventData]
		public string PackedPayload { get; set; }

		public void Pack()
		{
			bool flag = this.Agents.Count == 0;
			if (flag)
			{
				this.PackedPayload = string.Empty;
			}
			else
			{
				StringBuilder stringBuilder = new StringBuilder();
				foreach (EventArmyState.ArmyAgentData armyAgentData in this.Agents)
				{
					StringBuilder stringBuilder2 = stringBuilder.Append(armyAgentData.AgentIndex).Append('|');
					float num = armyAgentData.PosX;
					StringBuilder stringBuilder3 = stringBuilder2.Append(num.ToString("F2")).Append('|');
					num = armyAgentData.PosY;
					StringBuilder stringBuilder4 = stringBuilder3.Append(num.ToString("F2")).Append('|');
					num = armyAgentData.PosZ;
					StringBuilder stringBuilder5 = stringBuilder4.Append(num.ToString("F2")).Append('|');
					num = armyAgentData.DirX;
					StringBuilder stringBuilder6 = stringBuilder5.Append(num.ToString("F3")).Append('|');
					num = armyAgentData.DirY;
					StringBuilder stringBuilder7 = stringBuilder6.Append(num.ToString("F3")).Append('|');
					num = armyAgentData.Health;
					stringBuilder7.Append(num.ToString("F1")).Append('|').Append(armyAgentData.IsAlive ? '1' : '0')
						.Append('|')
						.Append(armyAgentData.ActionName ?? string.Empty)
						.Append(';');
				}
				this.PackedPayload = stringBuilder.ToString();
			}
		}

		public void Unpack()
		{
			this.Agents.Clear();
			bool flag = string.IsNullOrEmpty(this.PackedPayload);
			if (!flag)
			{
				string[] array = this.PackedPayload.Split(new char[] { ';' });
				foreach (string text in array)
				{
					bool flag2 = string.IsNullOrEmpty(text);
					if (!flag2)
					{
						string[] array3 = text.Split(new char[] { '|' });
						bool flag3 = array3.Length < 8;
						if (!flag3)
						{
							EventArmyState.ArmyAgentData armyAgentData = new EventArmyState.ArmyAgentData
							{
								AgentIndex = int.Parse(array3[0]),
								PosX = float.Parse(array3[1], CultureInfo.InvariantCulture),
								PosY = float.Parse(array3[2], CultureInfo.InvariantCulture),
								PosZ = float.Parse(array3[3], CultureInfo.InvariantCulture),
								DirX = float.Parse(array3[4], CultureInfo.InvariantCulture),
								DirY = float.Parse(array3[5], CultureInfo.InvariantCulture),
								Health = float.Parse(array3[6], CultureInfo.InvariantCulture),
								IsAlive = (array3[7] == "1"),
								ActionName = ((array3.Length > 8) ? array3[8] : string.Empty)
							};
							this.Agents.Add(armyAgentData);
						}
					}
				}
			}
		}

		[CanBeNull]
		private readonly IEnvironmentClient clientEnv;

		public struct ArmyAgentData
		{
			public int AgentIndex;

			public float PosX;

			public float PosY;

			public float PosZ;

			public float DirX;

			public float DirY;

			public float Health;

			public bool IsAlive;

			public string ActionName;
		}
	}
}
