using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using RailgunNet.Logic;
using TaleWorlds.CampaignSystem;

namespace Coop.Game.Persistence.World
{
	public class WorldState : RailState, INotifyPropertyChanged
	{
		private CampaignTimeControlMode timeControlMode;

		[Mutable]
		public CampaignTimeControlMode TimeControlMode
		{
			get => timeControlMode;
			set
			{
				if (timeControlMode == value)
					return;
				timeControlMode = value;
				OnPropertyChanged();
			}
		}

		public event PropertyChangedEventHandler PropertyChanged;

		protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}
	}
}
