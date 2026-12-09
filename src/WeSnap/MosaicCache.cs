using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace WeSnap
{
	internal sealed class MosaicCache : IDisposable
	{
		private readonly Bitmap _source;

		private readonly Dictionary<int, Bitmap> _cache = new Dictionary<int, Bitmap>();

		public MosaicCache(Bitmap source)
		{
			_source = source;
		}

		public Bitmap GetMosaicBitmap(int blockSize)
		{
			int num = MathUtil.Clamp(blockSize, 4, 48);
			Bitmap value;
			if (_cache.TryGetValue(num, out value))
			{
				return value;
			}
			Bitmap bitmap = CreateMosaic(_source, num);
			_cache[num] = bitmap;
			return bitmap;
		}

		private unsafe static Bitmap CreateMosaic(Bitmap src, int block)
		{
			int width = src.Width;
			int height = src.Height;
			Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
			Rectangle rect = new Rectangle(0, 0, width, height);
			BitmapData bitmapData = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			BitmapData bitmapData2 = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			try
			{
				byte* ptr = (byte*)(void*)bitmapData.Scan0;
				byte* ptr2 = (byte*)(void*)bitmapData2.Scan0;
				int stride = bitmapData.Stride;
				int stride2 = bitmapData2.Stride;
				for (int i = 0; i < height; i += block)
				{
					int num = Math.Min(i + block, height);
					for (int j = 0; j < width; j += block)
					{
						int num2 = Math.Min(j + block, width);
						long num3 = 0L;
						long num4 = 0L;
						long num5 = 0L;
						int num6 = 0;
						for (int k = i; k < num; k++)
						{
							byte* ptr3 = ptr + (long)k * (long)stride + (long)j * 4L;
							for (int l = j; l < num2; l++)
							{
								num3 += *ptr3;
								num4 += ptr3[1];
								num5 += ptr3[2];
								ptr3 += 4;
								num6++;
							}
						}
						byte b = (byte)(num3 / num6);
						byte b2 = (byte)(num4 / num6);
						byte b3 = (byte)(num5 / num6);
						for (int m = i; m < num; m++)
						{
							byte* ptr4 = ptr2 + (long)m * (long)stride2 + (long)j * 4L;
							for (int n = j; n < num2; n++)
							{
								*ptr4 = b;
								ptr4[1] = b2;
								ptr4[2] = b3;
								ptr4[3] = byte.MaxValue;
								ptr4 += 4;
							}
						}
					}
				}
			}
			finally
			{
				src.UnlockBits(bitmapData);
				bitmap.UnlockBits(bitmapData2);
			}
			return bitmap;
		}

		public void Dispose()
		{
			foreach (Bitmap value in _cache.Values)
			{
				value.Dispose();
			}
			_cache.Clear();
		}
	}
}
