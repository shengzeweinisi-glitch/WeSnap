using System.Collections.Generic;

namespace WeSnap
{
	internal sealed class HotkeyBinding
	{
		public HotkeyModifiers Modifiers { get; set; }

		public int VirtualKey { get; set; }

		public HotkeyBinding()
		{
			Modifiers = HotkeyModifiers.Alt;
			VirtualKey = 65;
		}

		public static HotkeyBinding DefaultCapture()
		{
			HotkeyBinding hotkeyBinding = new HotkeyBinding();
			hotkeyBinding.Modifiers = HotkeyModifiers.Alt;
			hotkeyBinding.VirtualKey = 65;
			return hotkeyBinding;
		}

		public static HotkeyBinding DefaultTranslate()
		{
			HotkeyBinding hotkeyBinding = new HotkeyBinding();
			hotkeyBinding.Modifiers = HotkeyModifiers.Alt;
			hotkeyBinding.VirtualKey = 68;
			return hotkeyBinding;
		}

		public bool SameAs(HotkeyBinding other)
		{
			if (other == null)
			{
				return false;
			}
			return Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;
		}

		public static bool IsModifierVirtualKey(int vk)
		{
			if (vk != 16 && vk != 17 && vk != 18 && vk != 91 && vk != 92)
			{
				if (vk >= 160)
				{
					return vk <= 165;
				}
				return false;
			}
			return true;
		}

		public bool IsValid()
		{
			if (VirtualKey <= 0 || IsModifierVirtualKey(VirtualKey))
			{
				return false;
			}
			bool result = (VirtualKey >= 112 && VirtualKey <= 135) || VirtualKey == 44;
			if (Modifiers == HotkeyModifiers.None)
			{
				return result;
			}
			return true;
		}

		public string ToDisplayString()
		{
			List<string> list = new List<string>();
			if ((Modifiers & HotkeyModifiers.Control) != HotkeyModifiers.None)
			{
				list.Add("Ctrl");
			}
			if ((Modifiers & HotkeyModifiers.Alt) != HotkeyModifiers.None)
			{
				list.Add("Alt");
			}
			if ((Modifiers & HotkeyModifiers.Shift) != HotkeyModifiers.None)
			{
				list.Add("Shift");
			}
			if ((Modifiers & HotkeyModifiers.Win) != HotkeyModifiers.None)
			{
				list.Add("Win");
			}
			list.Add(FormatVirtualKey(VirtualKey));
			return string.Join(" + ", list.ToArray());
		}

		public static string FormatVirtualKey(int vk)
		{
			if (vk >= 65 && vk <= 90)
			{
				return ((char)vk).ToString();
			}
			if (vk >= 48 && vk <= 57)
			{
				return ((char)vk).ToString();
			}
			if (vk >= 112 && vk <= 135)
			{
				return "F" + (vk - 112 + 1);
			}
			if (vk >= 96 && vk <= 105)
			{
				return "Num" + (vk - 96);
			}
			switch (vk)
			{
			case 44:
				return "PrtSc";
			case 32:
				return "Space";
			case 9:
				return "Tab";
			case 45:
				return "Insert";
			case 46:
				return "Delete";
			case 36:
				return "Home";
			case 35:
				return "End";
			case 33:
				return "PageUp";
			case 34:
				return "PageDown";
			default:
				return string.Format("Key(0x{0:X2})", vk);
			}
		}

		public HotkeyBinding Clone()
		{
			HotkeyBinding hotkeyBinding = new HotkeyBinding();
			hotkeyBinding.Modifiers = Modifiers;
			hotkeyBinding.VirtualKey = VirtualKey;
			return hotkeyBinding;
		}
	}
}
