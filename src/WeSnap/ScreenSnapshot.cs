using System.Collections.Generic;
using System.Drawing;

namespace WeSnap
{
	internal sealed class ScreenSnapshot
	{
		public Bitmap FullBitmap { get; set; }

		public Rectangle VirtualBounds { get; set; }

		public List<Rectangle> MonitorBounds { get; set; }
	}
}
