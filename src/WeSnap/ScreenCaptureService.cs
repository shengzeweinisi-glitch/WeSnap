using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace WeSnap
{
	internal static class ScreenCaptureService
	{
		public static ScreenSnapshot CaptureVirtualScreen()
		{
			Rectangle virtualBounds = SystemInformation.VirtualScreen;
			if (virtualBounds.Width <= 0 || virtualBounds.Height <= 0)
			{
				virtualBounds = ((Screen.PrimaryScreen != null) ? Screen.PrimaryScreen.Bounds : new Rectangle(0, 0, 1920, 1080));
			}
			Bitmap bitmap = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(virtualBounds.Left, virtualBounds.Top, 0, 0, virtualBounds.Size, CopyPixelOperation.SourceCopy);
			}
			List<Rectangle> list = new List<Rectangle>();
			Screen[] allScreens = Screen.AllScreens;
			foreach (Screen screen in allScreens)
			{
				list.Add(new Rectangle(screen.Bounds.Left - virtualBounds.Left, screen.Bounds.Top - virtualBounds.Top, screen.Bounds.Width, screen.Bounds.Height));
			}
			ScreenSnapshot screenSnapshot = new ScreenSnapshot();
			screenSnapshot.FullBitmap = bitmap;
			screenSnapshot.VirtualBounds = virtualBounds;
			screenSnapshot.MonitorBounds = list;
			return screenSnapshot;
		}
	}
}
