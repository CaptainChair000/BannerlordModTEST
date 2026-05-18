using System;
using System.Net;

namespace Coop.Network
{
	public class ServerConfiguration
	{
		public IPAddress LanAddress { get; set; } = IPAddress.Parse("0.0.0.0"); // Tüm network interface'lerine bind et (Hamachi dahil)

		public int LanPort { get; set; } = 4201;

		public IPAddress WanAddress { get; set; } = null;

		public int WanPort { get; set; } = 4200;

		public TimeSpan KeepAliveInterval { get; set; } = TimeSpan.FromSeconds(5.0);

		public TimeSpan LanDiscoveryInterval { get; } = TimeSpan.FromSeconds(2.0);

		public uint MaxPlayerCount { get; set; } = 8U;

		public uint TickRate { get; set; } = 120U;
	}
}
