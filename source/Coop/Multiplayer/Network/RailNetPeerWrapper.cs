using System;
using System.Diagnostics;
using Coop.Network;
using RailgunNet.Connection.Traffic;

namespace Coop.Multiplayer.Network
{
	public class RailNetPeerWrapper : IRailNetPeer, IGameStatePersistence
	{
		public RailNetPeerWrapper(INetworkConnection connection)
		{
			this.connection = connection;
		}

		public void Receive(ArraySegment<byte> buffer)
		{
			RailNetPeerWrapper.AssertIsPersistencePayload(buffer);
			RailNetPeerEvent payloadReceived = this.PayloadReceived;
			if (payloadReceived != null)
			{
				payloadReceived(this, new ArraySegment<byte>(buffer.Array, buffer.Offset + 1, buffer.Count - 1));
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event EventHandler OnDisconnected;

		[Conditional("DEBUG")]
		private static void AssertIsPersistencePayload(ArraySegment<byte> buffer)
		{
			bool flag = buffer.Array == null;
			if (flag)
			{
				throw new ArgumentNullException("buffer");
			}
			Protocol.EPacket epacket = PacketReader.DecodePacketType(buffer.Array[buffer.Offset]);
			bool flag2 = epacket != Protocol.EPacket.Persistence;
			if (flag2)
			{
				throw new ArgumentException("buffer");
			}
		}

		public void Disconnect()
		{
			EventHandler onDisconnected = this.OnDisconnected;
			if (onDisconnected != null)
			{
				onDisconnected(this, EventArgs.Empty);
			}
		}

		public object PlayerData { get; set; }

		public float? Ping
		{
			get
			{
				return new float?((float)this.connection.Latency);
			}
		}

		[field: DebuggerBrowsable(DebuggerBrowsableState.Never)]
		public event RailNetPeerEvent PayloadReceived;

		public void SendPayload(ArraySegment<byte> buffer)
		{
			byte[] array = new byte[buffer.Count + 1];
			array[0] = PacketWriter.EncodePacketType(Protocol.EPacket.Persistence);
			Array.Copy(buffer.Array, buffer.Offset, array, 1, buffer.Count);
			this.connection.SendRaw(new ArraySegment<byte>(array), EDeliveryMethod.Reliable);
		}

		private readonly INetworkConnection connection;
	}
}
