using System;
using Coop.Network;
using LiteNetLib;

namespace Coop.Multiplayer.Network
{
	public class LiteNetConnection : INetworkConnection
	{
		public LiteNetConnection(NetPeer peer)
		{
			this.peer = peer;
		}

		public int FragmentLength
		{
			get
			{
				return 100000;
			}
		}

		public int MaxPackageLength
		{
			get
			{
				return 100000000;
			}
		}

		public int Latency
		{
			get
			{
				return this.peer.Ping;
			}
		}

		public void SendRaw(ArraySegment<byte> raw, EDeliveryMethod eMethod)
		{
			this.peer.Send(raw.Array, raw.Offset, raw.Count, (eMethod == EDeliveryMethod.Reliable) ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
		}

		public void Close(EDisconnectReason eReason)
		{
			this.peer.Flush();
			this.peer.NetManager.DisconnectPeer(this.peer, new byte[] { Convert.ToByte(EDisconnectReason.ServerIsFull) });
		}

		public override string ToString()
		{
			return string.Format("{0}-{1}-{2}", base.ToString(), this.peer.EndPoint.ToFriendlyString(), this.peer.ConnectionState);
		}

		private readonly NetPeer peer;
	}
}
