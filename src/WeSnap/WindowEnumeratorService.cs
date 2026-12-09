using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace WeSnap
{
	internal sealed class WindowTarget
	{
		public IntPtr Handle;

		public Rectangle LocalBounds;

		public string Title;
	}

	internal static class WindowEnumeratorService
	{
		private static readonly HashSet<string> Ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "EdgeUiInputTopWndClass", "NativeHWNDHost", "ForegroundStaging" };

		public static List<Rectangle> CaptureVisibleWindowRects(Rectangle virtualBounds)
		{
			List<WindowTarget> targets = CaptureVisibleWindows(virtualBounds);
			List<Rectangle> rects = new List<Rectangle>(targets.Count);
			foreach (WindowTarget t in targets)
			{
				rects.Add(t.LocalBounds);
			}
			return rects;
		}

		public static List<WindowTarget> CaptureVisibleWindows(Rectangle virtualBounds)
		{
			List<WindowTarget> list = new List<WindowTarget>();
			int currentPid = Process.GetCurrentProcess().Id;
			StringBuilder cls = new StringBuilder(256);
			StringBuilder ttl = new StringBuilder(256);
			NativeMethods.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
			{
				if (!NativeMethods.IsWindowVisible(hWnd) || NativeMethods.IsIconic(hWnd))
				{
					return true;
				}
				int pvAttribute;
				if (NativeMethods.DwmGetWindowAttribute(hWnd, 14, out pvAttribute, 4) == 0 && pvAttribute != 0)
				{
					return true;
				}
				long windowLongPtr = NativeMethods.GetWindowLongPtr(hWnd, -20);
				if ((windowLongPtr & 0x80) != 0)
				{
					return true;
				}
				cls.Length = 0;
				NativeMethods.GetClassName(hWnd, cls, cls.Capacity);
				string item = cls.ToString();
				if (Ignored.Contains(item))
				{
					return true;
				}
				ttl.Length = 0;
				NativeMethods.GetWindowText(hWnd, ttl, ttl.Capacity);
				string title = ttl.ToString();
				uint lpdwProcessId;
				NativeMethods.GetWindowThreadProcessId(hWnd, out lpdwProcessId);
				if (lpdwProcessId == (uint)currentPid && title.Length == 0)
				{
					return true;
				}
				NativeMethods.RECT pvAttribute2;
				if (NativeMethods.DwmGetWindowAttribute(hWnd, 9, out pvAttribute2, Marshal.SizeOf(typeof(NativeMethods.RECT))) != 0 && !NativeMethods.GetWindowRect(hWnd, out pvAttribute2))
				{
					return true;
				}
				if (pvAttribute2.Width < 20 || pvAttribute2.Height < 20)
				{
					return true;
				}
				list.Add(new WindowTarget
				{
					Handle = hWnd,
					LocalBounds = new Rectangle(pvAttribute2.Left - virtualBounds.Left, pvAttribute2.Top - virtualBounds.Top, pvAttribute2.Width, pvAttribute2.Height),
					Title = title
				});
				return true;
			}, IntPtr.Zero);
			return list;
		}
	}
}
