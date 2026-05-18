using System;
using NLog;

namespace Coop.Common
{
	/// <summary>
	/// Standardized error handling utilities for consistent error logging and recovery.
	/// </summary>
	public static class ErrorHandler
	{
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		/// <summary>
		/// Logs an error with exception details and returns a default value.
		/// </summary>
		public static T LogError<T>(Exception ex, string message, T defaultValue = default(T), params object[] args)
		{
			Logger.Error(ex, message, args);
			return defaultValue;
		}

		/// <summary>
		/// Logs a warning with exception details and returns a default value.
		/// </summary>
		public static T LogWarning<T>(Exception ex, string message, T defaultValue = default(T), params object[] args)
		{
			Logger.Warn(ex, message, args);
			return defaultValue;
		}

		/// <summary>
		/// Logs an error with exception details.
		/// </summary>
		public static void LogError(Exception ex, string message, params object[] args)
		{
			Logger.Error(ex, message, args);
		}

		/// <summary>
		/// Logs a warning with exception details.
		/// </summary>
		public static void LogWarning(Exception ex, string message, params object[] args)
		{
			Logger.Warn(ex, message, args);
		}

		/// <summary>
		/// Wraps an action with try-catch and logs errors.
		/// Returns true if successful, false if an exception occurred.
		/// </summary>
		public static bool TryExecute(Action action, string context = "operation")
		{
			try
			{
				action();
				return true;
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[ErrorHandler] {context} failed.", context);
				return false;
			}
		}

		/// <summary>
		/// Wraps a function with try-catch and logs errors.
		/// Returns the result if successful, or default value if an exception occurred.
		/// </summary>
		public static T TryExecute<T>(Func<T> func, T defaultValue = default(T), string context = "operation")
		{
			try
			{
				return func();
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "[ErrorHandler] {context} failed.", context);
				return defaultValue;
			}
		}

		/// <summary>
		/// Logs an error and displays an in-game message to the user.
		/// </summary>
		public static void LogErrorWithMessage(Exception ex, string logMessage, string userMessage = null, params object[] args)
		{
			Logger.Error(ex, logMessage, args);
			
			if (userMessage != null)
			{
				TryExecute(() => 
				{
					TaleWorlds.Library.InformationManager.DisplayMessage(
						new TaleWorlds.Library.InformationMessage(userMessage,
						TaleWorlds.Library.Color.FromUint(0xFF4444u)));
				}, "DisplayError");
			}
		}

		/// <summary>
		/// Logs a warning and displays an in-game message to the user.
		/// </summary>
		public static void LogWarningWithMessage(Exception ex, string logMessage, string userMessage = null, params object[] args)
		{
			Logger.Warn(ex, logMessage, args);
			
			if (userMessage != null)
			{
				TryExecute(() => 
				{
					TaleWorlds.Library.InformationManager.DisplayMessage(
						new TaleWorlds.Library.InformationMessage(userMessage,
						TaleWorlds.Library.Color.FromUint(0xFFAA00u)));
				}, "DisplayWarning");
			}
		}
	}
}
