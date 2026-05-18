using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Coop.Common;
using Coop.Multiplayer;
using NLog;
using Stateless;

namespace Coop.Network
{
	public class Server : IUpdateable
	{
		public Server.EState State
		{
			get
			{
				return this.state.State;
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event Action<ConnectionServer> OnClientConnected;

		public void Start(ServerConfiguration config)
		{
			Logger.Info("[COOP-Server] Start() called — CurrentState={state}, Inactive={isInactive}", this.State, this.state.IsInState(Server.EState.Inactive));
			try
			{
				bool flag = this.state.IsInState(Server.EState.Inactive);
				if (flag)
				{
					Logger.Info("[COOP-Server] Firing Start trigger with config...");
					this.state.Fire<ServerConfiguration>(new StateMachine<Server.EState, Server.ETrigger>.TriggerWithParameters<ServerConfiguration>(Server.ETrigger.Start), config);
					Logger.Info("[COOP-Server] Start trigger fired OK — NewState={state}, ActiveConfig={cfg}", this.State, this.ActiveConfig != null ? "set" : "null");
				}
				else
				{
					Logger.Warn("[COOP-Server] Cannot start — not in Inactive state (current: {state})", this.State);
				}
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[COOP-Server] Exception in Start() — state machine may be in invalid state");
				throw;
			}
		}

		public void Stop()
		{
			bool flag = this.State > Server.EState.Inactive;
			if (flag)
			{
				this.state.Fire(Server.ETrigger.Stop);
			}
		}

		public void SendToAll(Packet packet)
		{
			foreach (ConnectionServer connectionServer in this.activeConnections)
			{
				if (packet.Length > connectionServer.Network.MaxPackageLength)
				{
					connectionServer.SendFragmented(packet);
				}
				else
				{
					connectionServer.Send(packet);
				}
			}
		}

		public int ActiveConnectionCount
		{
			get
			{
				return this.activeConnections.Count;
			}
		}

		public override string ToString()
		{
			string text = string.Join(Environment.NewLine, new string[]
			{
				string.Format("Server is '{0}' with '{1}/{2}' players.", this.State.ToString(), this.activeConnections.Count, this.ActiveConfig.MaxPlayerCount),
				string.Format("LAN:   {0}:{1}", this.ActiveConfig.LanAddress, this.ActiveConfig.LanPort),
				string.Format("WAN:   {0}:{1}", this.ActiveConfig.WanAddress, this.ActiveConfig.WanPort)
			});
			bool flag = this.activeConnections.Count > 0;
			if (flag)
			{
				text = text + Environment.NewLine + "Connections to clients:";
				text = text + Environment.NewLine + "Ping State                         Network";
				foreach (ConnectionServer connectionServer in this.activeConnections)
				{
					text = text + Environment.NewLine + string.Format("{0}", connectionServer);
				}
			}
			return text;
		}

		public virtual void Connected(ConnectionServer con)
		{
			this.activeConnections.Add(con);
			Action<ConnectionServer> onClientConnected = this.OnClientConnected;
			if (onClientConnected != null)
			{
				onClientConnected(con);
			}
			Server.Logger.Info<ConnectionServer>("Connection established: {connection}.", con);
		}

		public virtual void Disconnected(ConnectionServer con, EDisconnectReason eReason)
		{
			Server.Logger.Info<ConnectionServer, EDisconnectReason>("Connection closed: {connection}. {reason}.", con, eReason);
			con.Disconnect(eReason);
			bool flag = !this.activeConnections.Remove(con);
			if (flag)
			{
				Server.Logger.Error<ConnectionServer>("Unknown connection: {connection}.", con);
			}
		}

		public virtual bool CanPlayerJoin()
		{
			return this.State == Server.EState.Running && (long)this.activeConnections.Count < (long)((ulong)this.ActiveConfig.MaxPlayerCount);
		}

		public Server(Server.EType eType)
		{
			this.serverType = eType;
			this.Updateables = new UpdateableList();
			this.activeConnections = new List<ConnectionServer>();
			this.state = new StateMachine<Server.EState, Server.ETrigger>(Server.EState.Inactive);
			this.state.Configure(Server.EState.Inactive).Permit(Server.ETrigger.Start, Server.EState.Starting);
			StateMachine<Server.EState, Server.ETrigger>.TriggerWithParameters<ServerConfiguration> triggerWithParameters = this.state.SetTriggerParameters<ServerConfiguration>(Server.ETrigger.Start);
			this.state.Configure(Server.EState.Starting).OnEntryFrom<ServerConfiguration>(triggerWithParameters, new Action<ServerConfiguration>(this.Load), null).Permit(Server.ETrigger.Initialized, Server.EState.Running)
				.Permit(Server.ETrigger.Stop, Server.EState.Stopping);
			this.state.Configure(Server.EState.Running).OnEntryFrom(Server.ETrigger.Initialized, new Action(this.StartMainLoop), null).OnExit(new Action(this.StopMainLoop), null)
				.Permit(Server.ETrigger.Stop, Server.EState.Stopping);
			this.state.Configure(Server.EState.Stopping).OnEntry(new Action(this.ShutDown), null).Permit(Server.ETrigger.Stopped, Server.EState.Inactive);
		}

		~Server()
		{
			this.Stop();
		}

		private void Load(ServerConfiguration config)
		{
			Logger.Info("[COOP-Server] Load() called — setting ActiveConfig...");
			this.ActiveConfig = config;
			Logger.Info("[COOP-Server] ActiveConfig set — LanPort={port}, MaxPlayer={max}", config.LanPort, config.MaxPlayerCount);
			this.state.Fire(Server.ETrigger.Initialized);
			Logger.Info("[COOP-Server] Initialized trigger fired — State={state}", this.State);
		}

		private void ShutDown()
		{
			this.ActiveConfig = null;
			foreach (ConnectionServer connectionServer in this.activeConnections)
			{
				connectionServer.Disconnect(EDisconnectReason.ServerShutDown);
			}
			this.activeConnections.Clear();
			this.state.Fire(Server.ETrigger.Stopped);
		}

		private void StartMainLoop()
		{
			bool flag = this.serverType == Server.EType.Threaded;
			if (flag)
			{
				this.thread = new Thread(new ThreadStart(this.Run));
				object stopRequestLock = this.stopRequestLock;
				lock (stopRequestLock)
				{
					this.isStopRequest = false;
				}
				this.thread.Start();
			}
		}

		private void Run()
		{
			FrameLimiter frameLimiter = new FrameLimiter((this.ActiveConfig.TickRate > 0U) ? TimeSpan.FromMilliseconds(1000.0 / this.ActiveConfig.TickRate) : TimeSpan.Zero);
			bool flag = true;
			while (flag)
			{
				this.Update(frameLimiter.LastFrameTime);
				frameLimiter.Throttle();
				object stopRequestLock = this.stopRequestLock;
				lock (stopRequestLock)
				{
					flag = !this.isStopRequest;
				}
			}
		}

		private void StopMainLoop()
		{
			bool flag = this.thread == null;
			if (!flag)
			{
				object stopRequestLock = this.stopRequestLock;
				lock (stopRequestLock)
				{
					this.isStopRequest = true;
				}
				this.thread.Join();
				this.thread = null;
			}
		}

		public void Update(TimeSpan frameTime)
		{
			this.Updateables.UpdateAll(frameTime);
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		public readonly UpdateableList Updateables;

		public ServerConfiguration ActiveConfig;

		private readonly Server.EType serverType;

		private readonly List<ConnectionServer> activeConnections;

		private readonly StateMachine<Server.EState, Server.ETrigger> state;

		private bool isStopRequest;

		private readonly object stopRequestLock = new object();

		private Thread thread;

		public enum EState
		{
			Inactive,
			Starting,
			Running,
			Stopping
		}

		private enum ETrigger
		{
			Start,
			Initialized,
			Stop,
			Stopped
		}

		public enum EType
		{
			Threaded,
			Direct
		}
	}
}
