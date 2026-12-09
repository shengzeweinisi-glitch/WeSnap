using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace WeSnap
{
	internal static class ClipboardService
	{
		public static bool CopyImage(Bitmap image)
		{
			for (int i = 0; i < 6; i++)
			{
				try
				{
					using (MemoryStream memoryStream = new MemoryStream())
					{
						image.Save(memoryStream, ImageFormat.Png);
						memoryStream.Position = 0L;
						DataObject dataObject = new DataObject();
						dataObject.SetData(DataFormats.Bitmap, true, image);
						dataObject.SetData("PNG", false, memoryStream);
						Clipboard.SetDataObject(dataObject, true);
						return true;
					}
				}
				catch
				{
					Thread.Sleep(35);
				}
			}
			return false;
		}

		public static bool CopyText(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			for (int i = 0; i < 5; i++)
			{
				try
				{
					Clipboard.SetText(text, TextDataFormat.UnicodeText);
					return true;
				}
				catch
				{
					Thread.Sleep(30);
				}
			}
			return false;
		}

		public static bool CopyFilePath(string filePath)
		{
			if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
			{
				return false;
			}
			for (int i = 0; i < 6; i++)
			{
				try
				{
					StringCollection files = new StringCollection();
					files.Add(filePath);
					Clipboard.SetFileDropList(files);
					return true;
				}
				catch
				{
					Thread.Sleep(35);
				}
			}
			return false;
		}
	}
}
