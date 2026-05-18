using System;

namespace Coop.Network
{
	public interface INetworkConnection
	{
		int FragmentLength { get; }

		int MaxPackageLength { get; }

		int Latency { get; }

		void SendRaw(ArraySegment<byte> raw, EDeliveryMethod eMethod);

		void Close(EDisconnectReason eReason);
	}
}
