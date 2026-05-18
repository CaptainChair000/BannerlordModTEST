using System;
using System.Collections.Generic;
using NLog;
using TaleWorlds.Library;
using NLogLogger = NLog.Logger;

namespace Coop.Game.Chat
{
	/// <summary>
	/// Chat Manager - Coop sohbet sistemini yönetir.
	/// </summary>
	public class ChatManager
	{
		private static readonly NLogLogger Logger = LogManager.GetCurrentClassLogger();
		private static ChatManager instance;

		public event Action<string, string> OnChatMessageReceived;

		public static ChatManager Instance
		{
			get
			{
				if (instance == null)
				{
					instance = new ChatManager();
				}
				return instance;
			}
		}

		private ChatManager()
		{
			Logger.Info("[ChatManager] Initialized");
		}

		/// <summary>
		/// Chat mesajı gönderir.
		/// </summary>
		public void SendMessage(string sender, string message)
		{
			if (string.IsNullOrWhiteSpace(message))
			{
				Logger.Warn("[ChatManager] Empty message ignored");
				return;
			}

			Logger.Info("[ChatManager] {sender}: {message}", sender, message);
			
			// Client tarafında mesajı sunucuya gönder
			// Server tarafında mesajı diğer oyunculara yayınla
			
			OnChatMessageReceived?.Invoke(sender, message);
		}

		/// <summary>
		/// Chat mesajı alır.
		/// </summary>
		public void ReceiveMessage(string sender, string message)
		{
			Logger.Info("[ChatManager] Received from {sender}: {message}", sender, message);
			
			// Oyun içinde mesajı göster
			DisplayChatMessage(sender, message);
			
			OnChatMessageReceived?.Invoke(sender, message);
		}

		private void DisplayChatMessage(string sender, string message)
		{
			try
			{
				// Bannerlord'da chat mesajı gösterme
				string formattedMessage = $"[CHAT] {sender}: {message}";
				InformationManager.DisplayMessage(new InformationMessage(formattedMessage, Colors.Cyan));
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[ChatManager] Failed to display chat message");
			}
		}
	}
}
