using System;
using System.IO;
using JetBrains.Annotations;

namespace Coop.Network
{
	public abstract class ConnectionBase
	{
		protected ConnectionBase([NotNull] INetworkConnection network, [NotNull] IGameStatePersistence persistence)
		{
			this.Dispatcher = new PacketDispatcher();
			if (network == null)
			{
				throw new ArgumentNullException("network");
			}
			this.Network = network;
			if (persistence == null)
			{
				throw new ArgumentNullException("persistence");
			}
			this.GameStatePersistence = persistence;
		}

		public IGameStatePersistence GameStatePersistence { get; }

		public void Send(Packet packet)
		{
			bool flag = this.State != EConnectionState.Disconnected;
			if (flag)
			{
				bool flag2 = packet.Length > this.Network.MaxPackageLength;
				if (flag2)
				{
					throw new PacketSendException(string.Format("Payload for package {0} too large ({1}>{2}).", packet.Type, packet.Length, this.Network.MaxPackageLength));
				}
				new PacketWriter(packet).Write(new BinaryWriter(this.stream));
				this.Network.SendRaw(new ArraySegment<byte>(this.stream.ToArray()), EDeliveryMethod.Reliable);
				this.stream.SetLength(0L);
			}
		}

		public void SendFragmented(Packet packet)
		{
			bool flag = this.State != EConnectionState.Disconnected;
			if (flag)
			{
				BinaryWriter binaryWriter = new BinaryWriter(this.stream);
				PacketWriter packetWriter = new PacketWriter(packet);
				while (!packetWriter.Done)
				{
					packetWriter.Write(binaryWriter, this.Network.FragmentLength);
					this.Network.SendRaw(new ArraySegment<byte>(this.stream.ToArray()), EDeliveryMethod.Reliable);
					this.stream.SetLength(0L);
				}
			}
		}

		public void Receive(ArraySegment<byte> buffer)
		{
			bool flag = this.State == EConnectionState.Disconnected;
			if (!flag)
			{
				Protocol.EPacket epacket = PacketReader.DecodePacketType(buffer.Array[buffer.Offset]);
				bool flag2 = epacket == Protocol.EPacket.Persistence;
				if (flag2)
				{
					this.GameStatePersistence.Receive(buffer);
				}
				else
				{
					bool flag3 = this.packageReader == null;
					if (flag3)
					{
						this.packageReader = new PacketReader();
					}
					Packet packet = this.packageReader.Read(new ByteReader(buffer));
					bool flag4 = packet != null;
					if (flag4)
					{
						this.packageReader = null;
						this.Dispatcher.Dispatch(this.State, packet);
					}
				}
			}
		}

		public INetworkConnection Network { get; }

		public abstract EConnectionState State { get; }

		public abstract void Disconnect(EDisconnectReason eReason);

		public override string ToString()
		{
			return string.Format("{0,-5}{1,-30}{2}", this.Latency, this.State, this.Network);
		}

		public readonly PacketDispatcher Dispatcher;

		public int Latency = 0;

		private readonly MemoryStream stream = new MemoryStream();

		private PacketReader packageReader;
	}
}
