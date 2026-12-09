using System;
using System.Runtime.InteropServices;
using System.Text;

namespace WeSnap
{
	internal static class NativeMethods
	{
		public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

		public struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;

			public int Width
			{
				get
				{
					return Right - Left;
				}
			}

			public int Height
			{
				get
				{
					return Bottom - Top;
				}
			}
		}

		public struct POINT
		{
			public int X;

			public int Y;
		}

		public const int WM_HOTKEY = 786;

		public const uint MOD_NOREPEAT = 16384u;

		public const int GWL_EXSTYLE = -20;

		public const long WS_EX_TOOLWINDOW = 128L;

		public const int WS_EX_TRANSPARENT = 0x20;

		public const int WS_EX_LAYERED = 0x80000;

		public const int WS_EX_NOACTIVATE = 0x08000000;

		public const uint WDA_NONE = 0x00000000u;

		public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011u;

		public const int CURSOR_SHOWING = 0x00000001;

		public const int DI_NORMAL = 0x0003;

		public const int SRCCOPY = 0x00CC0020;

		public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

		public const int DWMWA_CLOAKED = 14;

		public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

		public const int DWMWCP_ROUND = 2;

		[StructLayout(LayoutKind.Sequential)]
		public struct CURSORINFO
		{
			public int cbSize;

			public int flags;

			public IntPtr hCursor;

			public POINT ptScreenPos;
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct ICONINFO
		{
			[MarshalAs(UnmanagedType.Bool)]
			public bool fIcon;

			public int xHotspot;

			public int yHotspot;

			public IntPtr hbmMask;

			public IntPtr hbmColor;
		}

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool IsWindowVisible(IntPtr hWnd);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool IsIconic(IntPtr hWnd);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

		[DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
		private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

		[DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
		private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

		public static long GetWindowLongPtr(IntPtr hWnd, int nIndex)
		{
			if (IntPtr.Size == 8)
			{
				return GetWindowLongPtr64(hWnd, nIndex).ToInt64();
			}
			return GetWindowLong32(hWnd, nIndex);
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

		[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

		[DllImport("user32.dll")]
		public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

		[DllImport("dwmapi.dll")]
		public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

		[DllImport("dwmapi.dll")]
		public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

		[DllImport("dwmapi.dll")]
		public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetCursorPos(out POINT lpPoint);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool SetCursorPos(int X, int Y);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool SetForegroundWindow(IntPtr hWnd);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool DestroyIcon(IntPtr hIcon);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool IsWindow(IntPtr hWnd);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetCursorInfo(ref CURSORINFO pci);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern IntPtr CopyIcon(IntPtr hIcon);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);

		[DllImport("gdi32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool DeleteObject(IntPtr hObject);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

		[DllImport("gdi32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

		[DllImport("user32.dll")]
		private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

		[DllImport("user32.dll")]
		private static extern bool SetProcessDPIAware();

		public static void EnablePerMonitorDpi()
		{
			try
			{
				if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
				{
					return;
				}
			}
			catch
			{
			}
			try
			{
				SetProcessDPIAware();
			}
			catch
			{
			}
		}

		public static void TryApplyRoundedCorners(IntPtr hwnd)
		{
			try
			{
				int pvAttribute = 2;
				DwmSetWindowAttribute(hwnd, 33, ref pvAttribute, 4);
			}
			catch
			{
			}
		}

		public static bool TryExcludeFromCapture(IntPtr hwnd)
		{
			try
			{
				if (hwnd != IntPtr.Zero)
				{
					return SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
				}
			}
			catch
			{
			}
			return false;
		}

		public static bool TryGetWindowScreenBounds(IntPtr hwnd, out System.Drawing.Rectangle bounds)
		{
			bounds = System.Drawing.Rectangle.Empty;
			if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd))
			{
				return false;
			}
			RECT rc;
			if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rc, Marshal.SizeOf(typeof(RECT))) != 0 && !GetWindowRect(hwnd, out rc))
			{
				return false;
			}
			if (rc.Width < 16 || rc.Height < 16)
			{
				return false;
			}
			bounds = new System.Drawing.Rectangle(rc.Left, rc.Top, rc.Width, rc.Height);
			return true;
		}
	}
}
