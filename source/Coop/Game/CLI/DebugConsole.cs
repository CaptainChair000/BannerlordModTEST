using System;
using System.Runtime.InteropServices;

namespace Coop.Game.CLI
{
	// Token: 0x020000E6 RID: 230
	public static class DebugConsole
	{
		// Token: 0x060004A7 RID: 1191
		[DllImport("Rgl.dll", CallingConvention = CallingConvention.StdCall, EntryPoint = "?toggle_imgui_console_visibility@rglCommand_line_manager@@QEAAXXZ")]
		private static extern void rgl_ToggleImguiConsoleVisibility();

		// Token: 0x060004A8 RID: 1192 RVA: 0x0000F501 File Offset: 0x0000D701
		public static void Toggle()
		{
			DebugConsole.rgl_ToggleImguiConsoleVisibility();
		}
	}
}
