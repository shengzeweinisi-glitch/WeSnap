using System;
using System.Threading;
using System.Windows.Forms;

namespace WeSnap
{
	internal static class Program
	{
		[STAThread]
		private static void Main()
		{
			bool createdNew;
			using (new Mutex(true, "Global\\WeSnap_Screenshot_Tool_SingleInstance_v1", out createdNew))
			{
				if (!createdNew)
				{
					MessageBox.Show("WeSnap 已经在后台运行，请在右下角系统托盘图标中查看，或直接按截图快捷键使用。", "WeSnap", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
					return;
				}
				NativeMethods.EnablePerMonitorDpi();
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(false);
				using (TrayAppContext context = new TrayAppContext())
				{
					Application.Run(context);
				}
			}
		}
	}
}
