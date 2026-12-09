using System;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class HotkeyMessageWindow : NativeWindow, IDisposable
	{
		private const int CaptureHotkeyId = 22355;

		private const int TranslateHotkeyId = 22356;

		private bool _captureRegistered;

		private bool _translateRegistered;

		public event Action Pressed;

		public event Action TranslatePressed;

		public HotkeyMessageWindow()
		{
			CreateHandle(new CreateParams());
		}

		public bool TryRegister(HotkeyBinding b)
		{
			UnregisterCapture();
			if (b == null || !b.IsValid())
			{
				return false;
			}
			_captureRegistered = NativeMethods.RegisterHotKey(base.Handle, CaptureHotkeyId, (uint)(b.Modifiers | (HotkeyModifiers)16384u), (uint)b.VirtualKey);
			return _captureRegistered;
		}

		public bool TryRegisterTranslate(HotkeyBinding b)
		{
			UnregisterTranslate();
			if (b == null || !b.IsValid())
			{
				return false;
			}
			_translateRegistered = NativeMethods.RegisterHotKey(base.Handle, TranslateHotkeyId, (uint)(b.Modifiers | (HotkeyModifiers)16384u), (uint)b.VirtualKey);
			return _translateRegistered;
		}

		public void UnregisterCapture()
		{
			if (_captureRegistered && base.Handle != IntPtr.Zero)
			{
				NativeMethods.UnregisterHotKey(base.Handle, CaptureHotkeyId);
				_captureRegistered = false;
			}
		}

		public void UnregisterTranslate()
		{
			if (_translateRegistered && base.Handle != IntPtr.Zero)
			{
				NativeMethods.UnregisterHotKey(base.Handle, TranslateHotkeyId);
				_translateRegistered = false;
			}
		}

		public void Unregister()
		{
			UnregisterCapture();
			UnregisterTranslate();
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 786)
			{
				int id = m.WParam.ToInt32();
				if (id == CaptureHotkeyId)
				{
					Action pressed = this.Pressed;
					if (pressed != null)
					{
						pressed();
					}
					return;
				}
				if (id == TranslateHotkeyId)
				{
					Action tPressed = this.TranslatePressed;
					if (tPressed != null)
					{
						tPressed();
					}
					return;
				}
			}
			base.WndProc(ref m);
		}

		public void Dispose()
		{
			Unregister();
			if (base.Handle != IntPtr.Zero)
			{
				DestroyHandle();
			}
		}
	}
}
