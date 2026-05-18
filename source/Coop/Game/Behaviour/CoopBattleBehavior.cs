using System;
using System.Collections.Generic;
using System.Linq;
using Coop.Game.Persistence;
using Coop.Game.Persistence.Battle;
using NLog;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Coop.Game.Behaviour
{
	public class CoopBattleBehavior : MissionBehavior
	{
		public override MissionBehaviorType BehaviorType
		{
			get
			{
				return (MissionBehaviorType)1;
			}
		}

		public CoopBattleBehavior(IEnvironmentClient environment, int mapEventId, bool isSiege, string partnerHeroStringId = null)
		{
			this.environment = environment;
			this.mapEventId = mapEventId;
			this.isSiege = isSiege;
			this.partnerHeroStringId = partnerHeroStringId;
		}

		public override void OnBehaviorInitialize()
		{
			base.OnBehaviorInitialize();
			this.environment.RegisterAgentStateCallback(new Action<CoopAgentData>(this.OnRemotePlayerAgentStateReceived));
			this.environment.RegisterArmyStateCallback(new Action<List<EventArmyState.ArmyAgentData>>(this.OnRemoteArmyStateReceived));
			CoopBattleBehavior.Logger.Info<int, bool, string>("[COOP-Battle] Initialized — MapEvent {id} isSiege={siege} partner={p}.", this.mapEventId, this.isSiege, this.partnerHeroStringId ?? "(none)");
		}

		public override void AfterStart()
		{
			base.AfterStart();
			this.SpawnPartnerPlayerAgent();
			this.SpawnPartnerArmy();
		}

		public override void OnMissionTick(float dt)
		{
			base.OnMissionTick(dt);
			this.playerSyncTimer += dt;
			bool flag = this.playerSyncTimer >= 0.1f;
			if (flag)
			{
				this.playerSyncTimer = 0f;
				this.SendLocalPlayerState();
			}
			bool flag2 = Coop.IsServer && Coop.IsClient;
			bool flag3 = flag2;
			if (flag3)
			{
				this.armySyncTimer += dt;
				bool flag4 = this.armySyncTimer >= 0.05f;
				if (flag4)
				{
					this.armySyncTimer = 0f;
					this.BroadcastAIArmyState();
				}
			}
		}

		public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
            bool flag = affectedAgent == this.remotePlayerAgent;
            if (flag)
            {
                CoopBattleBehavior.Logger.Info("[COOP-Battle] Remote player agent removed (MapEvent {id}).", this.mapEventId);
                this.remotePlayerAgent = null;
            }
            int num = -1;
            foreach (KeyValuePair<int, Agent> keyValuePair in this.remoteAIAgents)
            {
                bool flag2 = keyValuePair.Value == affectedAgent;
                if (flag2)
                {
                    num = keyValuePair.Key;
                    break;
                }
            }
            bool flag3 = num >= 0;
            if (flag3)
            {
                this.remoteAIAgents.Remove(num);
            }
        }

        protected override void OnEndMission()
        {
            base.OnEndMission();
            this.environment.UnregisterAgentStateCallback(new Action<CoopAgentData>(this.OnRemotePlayerAgentStateReceived));
            this.environment.UnregisterArmyStateCallback(new Action<List<EventArmyState.ArmyAgentData>>(this.OnRemoteArmyStateReceived));
            MissionResult missionResult = base.Mission.MissionResult;
            bool flag = missionResult != null;
            if (flag)
            {
                bool playerVictory = missionResult.PlayerVictory;
                string text = (missionResult.PlayerVictory ? "Victory" : (missionResult.PlayerDefeated ? "Defeat" : "Retreat"));
                CoopBattleBehavior.Logger.Info<int, string>("[COOP-Battle] MapEvent {id} ended: {label}.", this.mapEventId, text);
                this.environment.OnBattleResultReady(this.mapEventId, playerVictory, text);
            }
        }

        public void OnSiegeObjectDestroyedReceived(int objectNetworkId, bool isWall)
        {
            bool flag = !this.isSiege;
            if (!flag)
            {
                MissionObject missionObject = base.Mission.MissionObjects.FirstOrDefault((MissionObject o) => o.Id.Id == objectNetworkId);
                bool flag2 = missionObject == null;
                if (flag2)
                {
                    CoopBattleBehavior.Logger.Warn("[COOP-Battle] SiegeObject {id} not found.", objectNetworkId);
                }
                else
                {
                    WeakGameEntity gameEntity = missionObject.GameEntity;
                    bool flag3 = !gameEntity.IsValid;
                    if (!flag3)
                    {
                        DestructableComponent destructableComponent = gameEntity.GetScriptComponents<DestructableComponent>().FirstOrDefault<DestructableComponent>();
                        if (destructableComponent != null)
                        {
                            destructableComponent.SetDisabled(false);
                        }
                        CoopBattleBehavior.Logger.Info<int, bool>("[COOP-Battle] SiegeObject {id} disabled (isWall={w}).", objectNetworkId, isWall);
                    }
                }
            }
        }

        private void SendLocalPlayerState()
        {
            Agent mainAgent = base.Mission.MainAgent;
            bool flag = mainAgent == null || !mainAgent.IsActive();
            if (!flag)
            {
                string text = string.Empty;
                try
                {
                    ActionIndexCache currentAction = mainAgent.GetCurrentAction(0);
                    bool flag2 = currentAction != ActionIndexCache.act_none;
                    if (flag2)
                    {
                        text = currentAction.GetName() ?? string.Empty;
                    }
                }
                catch
                {
                }
                this.environment.SendAgentState(this.mapEventId, new CoopAgentData
                {
                    AgentIndex = mainAgent.Index,
                    Position = mainAgent.Position,
                    Direction = mainAgent.GetMovementDirection(),
                    Health = mainAgent.Health,
                    IsAlive = mainAgent.IsActive(),
                    InputVector = mainAgent.MovementInputVector,
                    LookDirection = mainAgent.LookDirection,
                    IsRunning = mainAgent.IsRunningAway,
                    IsCrouching = mainAgent.CrouchMode,
                    ActionName = text
                });
            }
        }

        private void OnRemotePlayerAgentStateReceived(CoopAgentData data)
        {
            bool flag = this.remotePlayerAgent == null || !this.remotePlayerAgent.IsActive();
            if (!flag)
            {
                float lengthSquared = (this.remotePlayerAgent.Position - data.Position).LengthSquared;
                bool flag2 = lengthSquared > 4f;
                if (flag2)
                {
                    this.remotePlayerAgent.TeleportToPosition(data.Position);
                }
                this.remotePlayerAgent.MovementInputVector = data.InputVector;
                this.remotePlayerAgent.LookDirection = data.LookDirection;
                bool flag3 = !string.IsNullOrEmpty(data.ActionName);
                if (flag3)
                {
                    try
                    {
                        ActionIndexCache actionIndexCache = ActionIndexCache.Create(data.ActionName);
                        bool flag4 = actionIndexCache != ActionIndexCache.act_none;
                        if (flag4)
                        {
                            float num = 0f;
                            this.remotePlayerAgent.SetActionChannel(0, actionIndexCache, false, 0L, 0f, 1f, -0.2f, 0.4f, num, false, -0.2f, 0, true);
                        }
                    }
                    catch (Exception ex)
                    {
                        CoopBattleBehavior.Logger.Warn<string, string>("[COOP-Battle] SetActionChannel for '{a}' failed: {e}.", data.ActionName, ex.Message);
                    }
                }
                bool flag5 = !data.IsAlive && this.remotePlayerAgent.IsActive();
                if (flag5)
                {
                    this.remotePlayerAgent.Die(new Blow(this.remotePlayerAgent.Index), (Agent.KillInfo)(-1));
                }
            }
        }

        private void BroadcastAIArmyState()
        {
            List<EventArmyState.ArmyAgentData> list = new List<EventArmyState.ArmyAgentData>();
            foreach (Agent agent in base.Mission.AllAgents)
            {
                bool isPlayerControlled = agent.IsPlayerControlled;
                if (!isPlayerControlled)
                {
                    bool flag = !agent.IsActive() && agent.Health <= 0f;
                    if (!flag)
                    {
                        string text = string.Empty;
                        try
                        {
                            ActionIndexCache currentAction = agent.GetCurrentAction(0);
                            bool flag2 = currentAction != ActionIndexCache.act_none;
                            if (flag2)
                            {
                                text = currentAction.GetName() ?? string.Empty;
                            }
                        }
                        catch
                        {
                        }
                        list.Add(new EventArmyState.ArmyAgentData
                        {
                            AgentIndex = agent.Index,
                            PosX = agent.Position.x,
                            PosY = agent.Position.y,
                            PosZ = agent.Position.z,
                            DirX = agent.GetMovementDirection().x,
                            DirY = agent.GetMovementDirection().y,
                            Health = agent.Health,
                            IsAlive = agent.IsActive(),
                            ActionName = text
                        });
                    }
                }
            }
            bool flag3 = list.Count > 0;
            if (flag3)
            {
                this.environment.SendArmyState(this.mapEventId, list);
            }
        }

        private void OnRemoteArmyStateReceived(List<EventArmyState.ArmyAgentData> snapshots)
        {
            bool flag = Coop.IsServer && Coop.IsClient;
            if (!flag)
            {
                foreach (EventArmyState.ArmyAgentData armyAgentData in snapshots)
                {
                    bool flag2 = !armyAgentData.IsAlive;
                    if (flag2)
                    {
                        Agent agent;
                        bool flag3 = this.remoteAIAgents.TryGetValue(armyAgentData.AgentIndex, out agent) && agent.IsActive();
                        if (flag3)
                        {
                            agent.Die(new Blow(agent.Index), (Agent.KillInfo)(-1));
                        }
                    }
                    else
                    {
                        Agent agent2;
                        bool flag4 = !this.remoteAIAgents.TryGetValue(armyAgentData.AgentIndex, out agent2) || agent2 == null;
                        if (!flag4)
                        {
                            bool flag5 = !agent2.IsActive();
                            if (!flag5)
                            {
                                Vec3 vec = new Vec3(armyAgentData.PosX, armyAgentData.PosY, armyAgentData.PosZ, -1f);
                                bool flag6 = (agent2.Position - vec).LengthSquared > 4f;
                                if (flag6)
                                {
                                    agent2.TeleportToPosition(vec);
                                }
                                bool flag7 = !string.IsNullOrEmpty(armyAgentData.ActionName);
                                if (flag7)
                                {
                                    try
                                    {
                                        ActionIndexCache actionIndexCache = ActionIndexCache.Create(armyAgentData.ActionName);
                                        bool flag8 = actionIndexCache != ActionIndexCache.act_none;
                                        if (flag8)
                                        {
                                            float num = 0f;
                                            agent2.SetActionChannel(0, actionIndexCache, false, 0L, 0f, 1f, -0.2f, 0.4f, num, false, -0.2f, 0, true);
                                        }
                                    }
                                    catch
                                    {
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void SpawnPartnerPlayerAgent()
        {
            Hero hero = CoopBattleBehavior.FindHeroByStringId(this.partnerHeroStringId);
            CharacterObject characterObject;
            if ((characterObject = ((hero != null) ? hero.CharacterObject : null)) == null)
            {
                Hero mainHero = Hero.MainHero;
                characterObject = ((mainHero != null) ? mainHero.CharacterObject : null);
            }
            BasicCharacterObject basicCharacterObject = characterObject;
            bool flag = basicCharacterObject == null;
            if (flag)
            {
                CoopBattleBehavior.Logger.Warn("[COOP-Battle] SpawnPartnerPlayerAgent: no character object found.");
            }
            else
            {
                Team playerTeam = base.Mission.PlayerTeam;
                bool flag2 = playerTeam == null;
                if (flag2)
                {
                    CoopBattleBehavior.Logger.Warn("[COOP-Battle] SpawnPartnerPlayerAgent: PlayerTeam is null.");
                }
                else
                {
                    Agent mainAgent = base.Mission.MainAgent;
                    Vec3 vec = ((mainAgent != null) ? mainAgent.Position : Vec3.Zero);
                    vec.x += 2f;
                    AgentBuildData agentBuildData = new AgentBuildData(basicCharacterObject).Team(playerTeam).Controller(0).InitialPosition(vec)
                        .FixedEquipment(true);
                    object obj;
                    if (hero == null)
                    {
                        obj = null;
                    }
                    else
                    {
                        Clan clan = hero.Clan;
                        obj = ((clan != null) ? clan.Banner : null);
                    }
                    bool flag3 = obj != null;
                    if (flag3)
                    {
                        agentBuildData = agentBuildData.Banner(hero.Clan.Banner);
                    }
                    this.remotePlayerAgent = base.Mission.SpawnAgent(agentBuildData, false);
                    NLog.Logger logger = CoopBattleBehavior.Logger;
                    string text = "[COOP-Battle] Partner player agent spawned (hero={h}).";
                    string text2;
                    if (hero == null)
                    {
                        text2 = null;
                    }
                    else
                    {
                        TextObject name = hero.Name;
                        text2 = ((name != null) ? name.ToString() : null);
                    }
                    logger.Info(text, text2 ?? "fallback");
                }
            }
        }

        private void SpawnPartnerArmy()
        {
            Hero partnerHero = CoopBattleBehavior.FindHeroByStringId(this.partnerHeroStringId);
            bool flag = partnerHero == null;
            if (flag)
            {
                CoopBattleBehavior.Logger.Warn("[COOP-Battle] SpawnPartnerArmy: partner hero not found (stringId={s}).", this.partnerHeroStringId ?? "(null)");
            }
            else
            {
                MobileParty partyBelongedTo = partnerHero.PartyBelongedTo;
                bool flag2 = partyBelongedTo == null;
                if (flag2)
                {
                    CoopBattleBehavior.Logger.Warn("[COOP-Battle] SpawnPartnerArmy: partner party is null.");
                }
                else
                {
                    Team playerTeam = base.Mission.PlayerTeam;
                    bool flag3 = playerTeam == null;
                    if (!flag3)
                    {
                        FlattenedTroopRoster flattenedTroopRoster = partyBelongedTo.MemberRoster.ToFlattenedRoster();
                        int num = 0;
                        int num2 = flattenedTroopRoster.Count((FlattenedTroopRosterElement e) => !e.IsWounded && !e.IsKilled && !e.IsRouted && (e.Troop == null || !e.Troop.IsHero || e.Troop.HeroObject != partnerHero));
                        foreach (FlattenedTroopRosterElement flattenedTroopRosterElement in flattenedTroopRoster)
                        {
                            bool flag4 = flattenedTroopRosterElement.IsWounded || flattenedTroopRosterElement.IsKilled || flattenedTroopRosterElement.IsRouted;
                            if (!flag4)
                            {
                                CharacterObject troop = flattenedTroopRosterElement.Troop;
                                bool flag5 = troop == null;
                                if (!flag5)
                                {
                                    bool flag6 = troop.IsHero && troop.HeroObject == partnerHero;
                                    if (!flag6)
                                    {
                                        try
                                        {
                                            PartyAgentOrigin partyAgentOrigin = new PartyAgentOrigin(partyBelongedTo.Party, troop, num, flattenedTroopRosterElement.Descriptor, false, false);
                                            FormationClass agentTroopClass = base.Mission.GetAgentTroopClass(BattleSideEnum.Defender, troop);
                                            Agent agent = base.Mission.SpawnTroop(partyAgentOrigin, true, true, troop.HasMount(), false, num2, num, true, true, false, null, null, null, null, agentTroopClass, true);
                                            bool flag7 = agent != null;
                                            if (flag7)
                                            {
                                                bool flag8 = !Coop.IsServer || Coop.IsClient;
                                                bool flag9 = flag8;
                                                if (flag9)
                                                {
                                                    this.remoteAIAgents[agent.Index] = agent;
                                                }
                                                num++;
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            CoopBattleBehavior.Logger.Warn<string, string>("[COOP-Battle] SpawnTroop failed for {t}: {e}.", troop.StringId, ex.Message);
                                        }
                                    }
                                }
                            }
                        }
                        CoopBattleBehavior.Logger.Info<int, TextObject>("[COOP-Battle] Partner army spawned: {n} troops for '{p}'.", num, partyBelongedTo.Name);
                    }
                }
            }
        }

        private static TaleWorlds.CampaignSystem.Hero FindHeroByStringId(string stringId)
        {
            return string.IsNullOrEmpty(stringId) ? null : TaleWorlds.CampaignSystem.Hero.AllAliveHeroes.FirstOrDefault((TaleWorlds.CampaignSystem.Hero h) => h.StringId == stringId) ?? TaleWorlds.CampaignSystem.Hero.DeadOrDisabledHeroes.FirstOrDefault((TaleWorlds.CampaignSystem.Hero h) => h.StringId == stringId);
        }

        private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly IEnvironmentClient environment;

        private readonly int mapEventId;

		private readonly bool isSiege;

		private readonly string partnerHeroStringId;

		private Agent remotePlayerAgent;

		private readonly Dictionary<int, Agent> remoteAIAgents = new Dictionary<int, Agent>();

		private const float PlayerSyncIntervalSec = 0.1f;

		private const float ArmySyncIntervalSec = 0.05f;

		private float playerSyncTimer;

		private float armySyncTimer;

		private const float PositionSnapThresholdSqr = 4f;
	}
}
