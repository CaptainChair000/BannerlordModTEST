using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NLog;

namespace Coop.Game.SaveTransfer
{
	public class SaveTransferServer
	{
		public void Start(string saveFilePath)
		{
			this.Start(() => saveFilePath);
		}

		public void Start(Func<string> saveFilePathResolver)
		{
			bool running = this.running;
			if (running)
			{
				SaveTransferServer.Logger.Info("[COOP-ST] SaveTransferServer already running.");
			}
			else
			{
				this.saveFilePathResolver = saveFilePathResolver;
				try
				{
					this.listener = new TcpListener(IPAddress.Any, 4202);
					this.listener.Start();
					SaveTransferServer.Logger.Debug("[COOP-ST] Listening on TCP port {port}.", 4202);
				}
				catch (Exception ex2)
				{
					SaveTransferServer.Logger.Error(ex2, "[COOP-ST] Failed to start TcpListener on port {port}.", new object[] { 4202 });
					return;
				}
				this.running = true;
				this.thread = new Thread(new ThreadStart(this.ListenLoop))
				{
					IsBackground = true,
					Name = "CoopSaveTransfer"
				};
				this.thread.Start();
			}
		}

		public void Stop()
		{
			this.running = false;
			try
			{
				TcpListener listener = this.listener;
				if (listener != null)
				{
					listener.Stop();
				}
			}
			catch
			{
			}
			SaveTransferServer.Logger.Info("[COOP-ST] SaveTransferServer stopped.");
		}

		private void ListenLoop()
		{
			SaveTransferServer.Logger.Debug("[COOP-ST] Listen loop started.");
			while (this.running)
			{
				try
				{
					TcpClient client = this.listener.AcceptTcpClient();
					SaveTransferServer.Logger.Debug<EndPoint>("[COOP-ST] Client connected: {ep}", client.Client.RemoteEndPoint);
					byte[] snap = this.LoadCurrentSaveBytes();
					Thread thread = new Thread((ThreadStart)delegate
					{
						SaveTransferServer.HandleClient(client, snap);
					})
					{
						IsBackground = true,
						Name = "CoopSaveTransfer-Send"
					};
					thread.Start();
				}
				catch (SocketException) when (!this.running)
				{
					break;
				}
				catch (Exception ex)
				{
					bool running = this.running;
					if (running)
					{
						SaveTransferServer.Logger.Error(ex, "[COOP-ST] Error in listen loop.");
					}
				}
			}
			SaveTransferServer.Logger.Debug("[COOP-ST] Listen loop ended.");
		}

		private byte[] LoadCurrentSaveBytes()
		{
			for (int i = 0; i < 120; i++)
			{
				string path = this.ResolveCurrentSavePath();
				if (string.IsNullOrEmpty(path) || !File.Exists(path))
				{
					Thread.Sleep(500);
					continue;
				}

				try
				{
					byte[] bytes = File.ReadAllBytes(path);
					if (bytes != null && bytes.Length > 0)
					{
						SaveTransferServer.Logger.Debug<string, int>("[COOP-ST] Save file loaded for request: {path} ({kb} KB)", Path.GetFileName(path), bytes.Length / 1024);
						return bytes;
					}
				}
				catch (IOException ex)
				{
					SaveTransferServer.Logger.Debug(ex, "[COOP-ST] Save file is not ready yet; retrying.");
				}
				catch (UnauthorizedAccessException ex2)
				{
					SaveTransferServer.Logger.Debug(ex2, "[COOP-ST] Save file is locked or not readable yet; retrying.");
				}
				Thread.Sleep(500);
			}

			SaveTransferServer.Logger.Warn("[COOP-ST] Could not read a current save file for client request.");
			return null;
		}

		private string ResolveCurrentSavePath()
		{
			try
			{
				Func<string> resolver = this.saveFilePathResolver;
				return resolver != null ? resolver() : null;
			}
			catch (Exception ex)
			{
				SaveTransferServer.Logger.Warn(ex, "[COOP-ST] Save path resolver failed.");
				return null;
			}
		}

		private static void HandleClient(TcpClient client, byte[] fileBytes)
		{
			try
			{
				try
				{
					if (fileBytes == null || fileBytes.Length == 0)
					{
						SaveTransferServer.Logger.Warn("[COOP-ST] No save bytes available; closing client connection.");
						return;
					}
					using (NetworkStream stream = client.GetStream())
					{
						uint num = (uint)fileBytes.Length;
						byte[] bytes = BitConverter.GetBytes(IPAddress.HostToNetworkOrder((int)num));
						stream.Write(bytes, 0, 4);
						stream.Write(fileBytes, 0, fileBytes.Length);
						stream.Flush();
						SaveTransferServer.Logger.Debug<int, EndPoint>("[COOP-ST] Sent {kb} KB to client {ep}.", fileBytes.Length / 1024, client.Client.RemoteEndPoint);
					}
				}
				finally
				{
					if (client != null)
					{
						((IDisposable)client).Dispose();
					}
				}
			}
			catch (Exception ex)
			{
				SaveTransferServer.Logger.Error(ex, "[COOP-ST] HandleClient failed.");
			}
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		public const int TransferPort = 4202;

		private TcpListener listener;

		private Thread thread;

		private volatile bool running;

		private Func<string> saveFilePathResolver;
	}
}
