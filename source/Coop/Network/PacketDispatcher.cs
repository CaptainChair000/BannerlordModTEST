using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace Coop.Network
{
	public class PacketDispatcher
	{
		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event EventHandler<PacketDispatcher.PacketEventArgs> OnDispatch;

		public void RegisterPacketHandlers(Type type)
		{
			foreach (MethodInfo methodInfo in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
			{
				bool flag = Attribute.IsDefined(methodInfo, typeof(PacketHandlerAttribute));
				if (flag)
				{
					this.registerPacketHandler(methodInfo, null);
				}
			}
		}

		public void RegisterPacketHandlers(object obj)
		{
			foreach (MethodInfo methodInfo in obj.GetType().GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
			{
				bool flag = Attribute.IsDefined(methodInfo, typeof(PacketHandlerAttribute));
				if (flag)
				{
					this.registerPacketHandler(methodInfo, methodInfo.IsStatic ? null : obj);
				}
			}
		}

		public void UnregisterPacketHandlers(object obj)
		{
			foreach (MethodInfo methodInfo in obj.GetType().GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
			{
				bool flag = Attribute.IsDefined(methodInfo, typeof(PacketHandlerAttribute));
				if (flag)
				{
					this.unregisterPacketHandler(methodInfo, obj);
				}
			}
		}

		public void Dispatch(EConnectionState state, Packet packet)
		{
			EventHandler<PacketDispatcher.PacketEventArgs> onDispatch = this.OnDispatch;
			if (onDispatch != null)
			{
				onDispatch(this, new PacketDispatcher.PacketEventArgs(state, packet));
			}
			ValueTuple<EConnectionState, Protocol.EPacket> valueTuple = new ValueTuple<EConnectionState, Protocol.EPacket>(state, packet.Type);
			bool flag = this.packetHandlers.ContainsKey(valueTuple);
			if (flag)
			{
				foreach (PacketDispatcher.PacketHandlerDelegate packetHandlerDelegate in this.packetHandlers[valueTuple])
				{
					packetHandlerDelegate(packet);
				}
			}
		}

		private void registerPacketHandler(MethodInfo method, object obj)
		{
			bool flag = !Attribute.IsDefined(method, typeof(PacketHandlerAttribute));
			if (flag)
			{
				throw new MissingPacketHandlerAttributeException("Method '" + method.Name + "' cannot be registered as packet handler: missing PacketHandlerAttribute.");
			}
			foreach (PacketHandlerAttribute packetHandlerAttribute in method.GetCustomAttributes<PacketHandlerAttribute>())
			{
				ValueTuple<EConnectionState, Protocol.EPacket> valueTuple = new ValueTuple<EConnectionState, Protocol.EPacket>(packetHandlerAttribute.State, packetHandlerAttribute.Type);
				bool flag2 = !this.packetHandlers.ContainsKey(valueTuple);
				if (flag2)
				{
					this.packetHandlers[valueTuple] = new List<PacketDispatcher.PacketHandlerDelegate>();
				}
				PacketDispatcher.PacketHandlerDelegate packetHandlerDelegate = this.createDelegate(method, obj);
				bool flag3 = this.packetHandlers[valueTuple].Contains(packetHandlerDelegate);
				if (flag3)
				{
					throw new DuplicatePacketHandlerRegistration(string.Format("Cannot register {0}: duplicate registration.", packetHandlerDelegate));
				}
				this.packetHandlers[valueTuple].Add(packetHandlerDelegate);
			}
		}

		private void unregisterPacketHandler(MethodInfo method, object obj)
		{
			bool flag = !Attribute.IsDefined(method, typeof(PacketHandlerAttribute));
			if (flag)
			{
				throw new MissingPacketHandlerAttributeException("Method '" + method.Name + "' cannot be registered as packet handler: missing PacketHandlerAttribute.");
			}
			foreach (PacketHandlerAttribute packetHandlerAttribute in method.GetCustomAttributes<PacketHandlerAttribute>())
			{
				ValueTuple<EConnectionState, Protocol.EPacket> valueTuple = new ValueTuple<EConnectionState, Protocol.EPacket>(packetHandlerAttribute.State, packetHandlerAttribute.Type);
				bool flag2 = this.packetHandlers.ContainsKey(valueTuple);
				if (flag2)
				{
					this.packetHandlers[valueTuple].Remove(this.createDelegate(method, obj));
				}
			}
		}

		private PacketDispatcher.PacketHandlerDelegate createDelegate(MethodInfo method, object obj)
		{
			bool flag = obj == null;
			PacketDispatcher.PacketHandlerDelegate packetHandlerDelegate;
			if (flag)
			{
				packetHandlerDelegate = (PacketDispatcher.PacketHandlerDelegate)method.CreateDelegate(typeof(PacketDispatcher.PacketHandlerDelegate));
			}
			else
			{
				packetHandlerDelegate = (PacketDispatcher.PacketHandlerDelegate)method.CreateDelegate(typeof(PacketDispatcher.PacketHandlerDelegate), obj);
			}
			return packetHandlerDelegate;
		}

		private readonly Dictionary<ValueTuple<EConnectionState, Protocol.EPacket>, List<PacketDispatcher.PacketHandlerDelegate>> packetHandlers = new Dictionary<ValueTuple<EConnectionState, Protocol.EPacket>, List<PacketDispatcher.PacketHandlerDelegate>>();

		public class PacketEventArgs : EventArgs
		{
			public PacketEventArgs(EConnectionState eState, Packet packet)
			{
				this.State = eState;
				this.Packet = packet;
			}

			public readonly Packet Packet;

			public readonly EConnectionState State;
		}

		private delegate void PacketHandlerDelegate(Packet packet);
	}
}
