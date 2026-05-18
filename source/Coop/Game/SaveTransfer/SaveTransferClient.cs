using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NLog;

namespace Coop.Game.SaveTransfer
{
	public class SaveTransferClient
	{
		public Action<string> OnStatusMessage { get; set; }

		public void BeginReceive(IPAddress serverIp, CoopEvents events)
		{
			SaveTransferClient.Logger.Info("[COOP-ST] SaveTransferClient.BeginReceive → {ip}:{port} (arka plan thread başlatılıyor)", serverIp, 4202);
			Thread thread = new Thread((ThreadStart)delegate
			{
				this.ReceiveLoop(serverIp, events);
			})
			{
				IsBackground = true,
				Name = "CoopSaveReceive"
			};
			thread.Start();
		}

		public static string GetReceivedSavePath()
		{
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Game Saves", "coop_received.sav");
		}

		private void ReceiveLoop(IPAddress serverIp, CoopEvents events)
		{
			try
			{
				this.Status(string.Format("[COOP-ST] Connecting to {0}:{1}...", serverIp, 4202));
				SaveTransferClient.Logger.Info("[COOP-ST] ReceiveLoop START - attempting to connect to {0}:4202", serverIp);
				byte[] array = null;
				for (int i = 1; i <= 3; i++)
				{
					SaveTransferClient.Logger.Info("[COOP-ST] Attempt {0}/3 - connecting to {1}:4202", i, serverIp);
					array = this.DownloadFile(serverIp, i);
					bool flag = array != null;
					if (flag)
					{
						break;
					}
					bool flag2 = i < 3;
					if (flag2)
					{
						this.Status(string.Format("[COOP-ST] Attempt {0}/{1} failed, retrying...", i, 3));
						Thread.Sleep(1000);
					}
				}
				bool flag3 = array == null;
				if (flag3)
				{
					this.Status(string.Format("[COOP-ST] ERROR: Could not connect to {0}:{1} after {2} attempts.", serverIp, 4202, 3));
					this.Status(string.Format("[COOP-ST] ► Is the host's firewall allowing TCP port {0}?", 4202));
					this.Status("[COOP-ST] ► Manual alternative: copy the host's latest .sav from");
					this.Status("[COOP-ST]     %USERPROFILE%\\Documents\\Mount and Blade II Bannerlord\\Game Saves\\");
					this.Status("[COOP-ST]   to your own Game Saves folder as 'coop_received.sav',");
					this.Status("[COOP-ST]   then run:  coop.load_save");
				}
				else
				{
					string destPath = SaveTransferClient.GetReceivedSavePath();
					string directoryName = Path.GetDirectoryName(destPath);
					bool flag4 = !Directory.Exists(directoryName);
					if (flag4)
					{
						Directory.CreateDirectory(directoryName);
					}
					File.WriteAllBytes(destPath, array);
					this.Status(string.Format("[COOP-ST] Save received ({0} KB) → loading campaign...", array.Length / 1024));
					SaveTransferClient.Logger.Debug("[COOP-ST] Save written to '{path}'.", destPath);
					GameLoopRunner.RunOnMainThread(delegate
					{
						events.OnSaveReceived.Invoke(destPath);
					}, false);
				}
			}
			catch (Exception ex)
			{
				SaveTransferClient.Logger.Error(ex, "[COOP-ST] ReceiveLoop failed.");
				this.Status("[COOP-ST] ERROR: " + ex.Message);
			}
		}

		private byte[] DownloadFile(IPAddress serverIp, int attempt)
		{
			TcpClient tcpClient = null;
			byte[] array;
			try
			{
				tcpClient = new TcpClient();
				IAsyncResult asyncResult = tcpClient.BeginConnect(serverIp, 4202, null, null);
				bool flag = asyncResult.AsyncWaitHandle.WaitOne(5000);
				bool flag2 = !flag;
				if (flag2)
				{
					SaveTransferClient.Logger.Warn("[COOP-ST] Attempt {n}/{max}: TCP bağlantısı {ms}ms'de zaman aşımı — host çalışıyor mu? Firewall TCP {port} açık mı?", attempt, 3, 5000, 4202);
					array = null;
				}
				else
				{
					try
					{
						tcpClient.EndConnect(asyncResult);
					}
					catch (Exception ex)
					{
						SaveTransferClient.Logger.Warn(ex, "[COOP-ST] Attempt {n}: EndConnect başarısız.", new object[] { attempt });
						return null;
					}
					this.Status(string.Format("[COOP-ST] Connected (attempt {0}). Downloading save...", attempt));
					using (NetworkStream stream = tcpClient.GetStream())
					{
						byte[] array2 = SaveTransferClient.ReadExact(stream, 4);
						bool flag3 = array2 == null;
						if (flag3)
						{
							array = null;
						}
						else
						{
							int num = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(array2, 0));
							bool flag4 = num <= 0 || num > 209715200;
							if (flag4)
							{
								SaveTransferClient.Logger.Debug("[COOP-ST] Invalid file length from server: {n}.", num);
								array = null;
							}
							else
							{
								this.Status(string.Format("[COOP-ST] Downloading {0} KB...", num / 1024));
								byte[] array3 = SaveTransferClient.ReadExact(stream, num);
								bool flag5 = array3 == null;
								if (flag5)
								{
									array = null;
								}
								else
								{
									array = array3;
								}
							}
						}
					}
				}
			}
			catch (Exception ex2)
			{
				SaveTransferClient.Logger.Debug(ex2, "[COOP-ST] Attempt {n}: DownloadFile exception.", new object[] { attempt });
				array = null;
			}
			finally
			{
				try
				{
					if (tcpClient != null)
					{
						tcpClient.Close();
					}
				}
				catch
				{
				}
			}
			return array;
		}

		private static byte[] ReadExact(NetworkStream stream, int count)
		{
			byte[] array = new byte[count];
			int i = 0;
			while (i < count)
			{
				int num;
				try
				{
					num = stream.Read(array, i, count - i);
				}
				catch (Exception ex)
				{
					SaveTransferClient.Logger.Debug(ex, "[COOP-ST] ReadExact stream error at offset {o}.", new object[] { i });
					return null;
				}
				bool flag = num <= 0;
				if (!flag)
				{
					i += num;
					continue;
				}
				SaveTransferClient.Logger.Debug<int, int>("[COOP-ST] ReadExact: server closed at offset {o}/{total}.", i, count);
				return null;
			}
			return array;
		}

		private void Status(string msg)
		{
			Action<string> onStatusMessage = this.OnStatusMessage;
			if (onStatusMessage != null)
			{
				GameLoopRunner.RunOnMainThread(delegate
				{
					try
					{
						onStatusMessage(msg);
					}
					catch (Exception ex)
					{
						SaveTransferClient.Logger.Warn(ex, "[COOP-ST] Status callback failed.");
					}
				}, false);
			}
			SaveTransferClient.Logger.Info(msg);
		}

		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

		private const int ConnectTimeoutMs = 5000;

		private const int MaxRetries = 3;
	}
}
