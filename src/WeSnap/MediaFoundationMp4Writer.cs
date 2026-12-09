using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WeSnap
{
	internal sealed class MediaFoundationMp4Writer : IDisposable
	{
		private const uint MF_VERSION = 0x00020070u;

		private const uint MFSTARTUP_NOSOCKET = 1u;

		private const uint MFVideoInterlace_Progressive = 2u;

		private static readonly Guid MFMediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");

		private static readonly Guid MFVideoFormat_H264 = new Guid("34363248-0000-0010-8000-00AA00389B71");

		private static readonly Guid MFVideoFormat_RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71");

		private static readonly Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");

		private static readonly Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");

		private static readonly Guid MF_MT_AVG_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");

		private static readonly Guid MF_MT_INTERLACE_MODE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");

		private static readonly Guid MF_MT_FRAME_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");

		private static readonly Guid MF_MT_FRAME_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");

		private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");

		private static readonly Guid MF_MT_DEFAULT_STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

		private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");

		private static readonly Guid MF_SINK_WRITER_DISABLE_THROTTLING = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");

		private static readonly Guid MF_TRANSCODE_CONTAINERTYPE = new Guid("150ff23f-4abc-478b-ac4f-e1916fba1cca");

		private static readonly Guid MFTranscodeContainerType_MPEG4 = new Guid("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");

		private bool _mfStarted;

		private IMFSinkWriter _writer;

		private int _streamIndex;

		private int _width;

		private int _height;

		private int _fps;

		private bool _finalized;

		private bool _disposed;

		private bool _flipVertically;

		public int Width
		{
			get { return _width; }
		}

		public int Height
		{
			get { return _height; }
		}

		public int Fps
		{
			get { return _fps; }
		}

		public static void ComputeVideoSize(int srcWidth, int srcHeight, out int outWidth, out int outHeight)
		{
			double w = Math.Max(16, srcWidth);
			double h = Math.Max(16, srcHeight);
			const double maxW = 3840.0;
			const double maxH = 2160.0;
			if (w > maxW || h > maxH)
			{
				double scale = Math.Min(maxW / w, maxH / h);
				w *= scale;
				h *= scale;
			}
			outWidth = Math.Max(16, ((int)Math.Round(w)) & ~1);
			outHeight = Math.Max(16, ((int)Math.Round(h)) & ~1);
		}

		public MediaFoundationMp4Writer(string outputPath, int width, int height, int fps)
		{
			if (string.IsNullOrEmpty(outputPath))
			{
				throw new ArgumentNullException("outputPath");
			}
			_width = Math.Max(16, width & ~1);
			_height = Math.Max(16, height & ~1);
			_fps = Math.Max(5, Math.Min(60, fps));
			// RGB32 in MF Color Converter is historically bottom-up unless default stride is respected.
			// We pass explicit positive stride AND test empirically; _flipVertically is configurable.
			_flipVertically = false;

			int hr = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
			CheckHr(hr, "MFStartup");
			_mfStarted = true;

			try
			{
				try
				{
					InitializeSinkWriter(outputPath, true);
				}
				catch
				{
					ReleaseWriter();
					InitializeSinkWriter(outputPath, false);
				}
			}
			catch
			{
				Dispose();
				throw;
			}
		}

		private void InitializeSinkWriter(string outputPath, bool enableHardware)
		{
			IMFAttributes attrs = null;
			IMFMediaType outType = null;
			IMFMediaType inType = null;
			try
			{
				CheckHr(MFCreateAttributes(out attrs, 3), "MFCreateAttributes");
				CheckHr(attrs.SetUINT32(MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, enableHardware ? 1u : 0u), "SetEnableHardware");
				CheckHr(attrs.SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING, 1u), "SetDisableThrottling");
				Guid container = MFTranscodeContainerType_MPEG4;
				CheckHr(attrs.SetGUID(MF_TRANSCODE_CONTAINERTYPE, ref container), "SetContainerType");

				CheckHr(MFCreateSinkWriterFromURL(outputPath, IntPtr.Zero, attrs, out _writer), "MFCreateSinkWriterFromURL");

				// Output type: H.264
				CheckHr(MFCreateMediaType(out outType), "MFCreateMediaType(out)");
				Guid major = MFMediaType_Video;
				Guid h264 = MFVideoFormat_H264;
				CheckHr(outType.SetGUID(MF_MT_MAJOR_TYPE, ref major), "Out.SetMajor");
				CheckHr(outType.SetGUID(MF_MT_SUBTYPE, ref h264), "Out.SetSubtype");

				long pixelsPerSec = (long)_width * (long)_height * (long)_fps;
				uint bitrate = (uint)Math.Max(2000000L, Math.Min(14000000L, pixelsPerSec / 5L));
				CheckHr(outType.SetUINT32(MF_MT_AVG_BITRATE, bitrate), "Out.SetBitrate");
				CheckHr(outType.SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive), "Out.SetInterlace");
				CheckHr(outType.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)_width, (uint)_height)), "Out.SetFrameSize");
				CheckHr(outType.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)_fps, 1u)), "Out.SetFrameRate");
				CheckHr(outType.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1u, 1u)), "Out.SetPAR");

				CheckHr(_writer.AddStream(outType, out _streamIndex), "AddStream");

				// Input type: RGB32 (top-down stride = +width*4)
				CheckHr(MFCreateMediaType(out inType), "MFCreateMediaType(in)");
				Guid rgb32 = MFVideoFormat_RGB32;
				CheckHr(inType.SetGUID(MF_MT_MAJOR_TYPE, ref major), "In.SetMajor");
				CheckHr(inType.SetGUID(MF_MT_SUBTYPE, ref rgb32), "In.SetSubtype");
				CheckHr(inType.SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive), "In.SetInterlace");
				CheckHr(inType.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)_width, (uint)_height)), "In.SetFrameSize");
				CheckHr(inType.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)_fps, 1u)), "In.SetFrameRate");
				CheckHr(inType.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1u, 1u)), "In.SetPAR");
				CheckHr(inType.SetUINT32(MF_MT_DEFAULT_STRIDE, (uint)(_width * 4)), "In.SetStride");

				CheckHr(_writer.SetInputMediaType(_streamIndex, inType, null), "SetInputMediaType");
				CheckHr(_writer.BeginWriting(), "BeginWriting");
			}
			finally
			{
				SafeRelease(inType);
				SafeRelease(outType);
				SafeRelease(attrs);
			}
		}

		public void WriteFrame(Bitmap frame, long timestamp100Ns, long duration100Ns)
		{
			if (_disposed || _finalized || _writer == null)
			{
				return;
			}
			if (frame == null || frame.Width != _width || frame.Height != _height)
			{
				throw new ArgumentException("Frame dimensions must match writer dimensions.");
			}

			int rowBytes = _width * 4;
			int bufferSize = rowBytes * _height;
			IMFMediaBuffer buffer = null;
			IMFSample sample = null;
			BitmapData bmpData = null;
			bool locked = false;

			try
			{
				CheckHr(MFCreateMemoryBuffer(bufferSize, out buffer), "MFCreateMemoryBuffer");
				IntPtr destPtr;
				int maxLen;
				int curLen;
				CheckHr(buffer.Lock(out destPtr, out maxLen, out curLen), "Buffer.Lock");
				locked = true;

				bmpData = frame.LockBits(new Rectangle(0, 0, _width, _height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
				if (_flipVertically)
				{
					IntPtr srcLastRow = new IntPtr(bmpData.Scan0.ToInt64() + (long)(_height - 1) * (long)bmpData.Stride);
					CheckHr(MFCopyImage(destPtr, rowBytes, srcLastRow, -bmpData.Stride, rowBytes, _height), "MFCopyImage(flip)");
				}
				else
				{
					CheckHr(MFCopyImage(destPtr, rowBytes, bmpData.Scan0, bmpData.Stride, rowBytes, _height), "MFCopyImage");
				}

				frame.UnlockBits(bmpData);
				bmpData = null;

				CheckHr(buffer.Unlock(), "Buffer.Unlock");
				locked = false;

				CheckHr(buffer.SetCurrentLength(bufferSize), "Buffer.SetCurrentLength");

				CheckHr(MFCreateSample(out sample), "MFCreateSample");
				CheckHr(sample.AddBuffer(buffer), "Sample.AddBuffer");
				CheckHr(sample.SetSampleTime(timestamp100Ns), "Sample.SetSampleTime");
				CheckHr(sample.SetSampleDuration(duration100Ns), "Sample.SetSampleDuration");

				CheckHr(_writer.WriteSample(_streamIndex, sample), "WriteSample");
			}
			finally
			{
				if (bmpData != null)
				{
					try { frame.UnlockBits(bmpData); } catch { }
				}
				if (locked && buffer != null)
				{
					try { buffer.Unlock(); } catch { }
				}
				SafeRelease(sample);
				SafeRelease(buffer);
			}
		}

		public void Finish()
		{
			if (_disposed || _finalized || _writer == null)
			{
				return;
			}
			_finalized = true;
			CheckHr(_writer.FinalizeWriter(), "Finalize");
		}

		private void ReleaseWriter()
		{
			if (_writer != null)
			{
				SafeRelease(_writer);
				_writer = null;
			}
		}

		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}
			_disposed = true;
			ReleaseWriter();
			if (_mfStarted)
			{
				_mfStarted = false;
				try { MFShutdown(); } catch { }
			}
		}

		private static ulong PackUInt64(uint high, uint low)
		{
			return ((ulong)high << 32) | low;
		}

		private static void CheckHr(int hr, string step)
		{
			if (hr < 0)
			{
				throw new COMException("Media Foundation " + step + " failed (0x" + hr.ToString("X8") + ")", hr);
			}
		}

		private static void SafeRelease(object comObj)
		{
			if (comObj != null && Marshal.IsComObject(comObj))
			{
				try
				{
					Marshal.ReleaseComObject(comObj);
				}
				catch
				{
				}
			}
		}

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFStartup(uint version, uint dwFlags);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFShutdown();

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateMediaType(out IMFMediaType ppMFType);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, uint cInitialSize);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateMemoryBuffer(int cbMaxLength, out IMFMediaBuffer ppBuffer);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCreateSample(out IMFSample ppIMFSample);

		[DllImport("mfplat.dll", ExactSpelling = true)]
		private static extern int MFCopyImage(IntPtr pDest, int lDestStride, IntPtr pSrc, int lSrcStride, int dwWidthInBytes, int dwLines);

		[DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
		private static extern int MFCreateSinkWriterFromURL(
			[MarshalAs(UnmanagedType.LPWStr)] string pwszOutputURL,
			IntPtr pByteStream,
			IMFAttributes pAttributes,
			out IMFSinkWriter ppSinkWriter);

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3")]
		private interface IMFAttributes
		{
			[PreserveSig] int GetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pValue);
			[PreserveSig] int GetItemType([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out int pType);
			[PreserveSig] int CompareItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int GetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint punValue);
			[PreserveSig] int GetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out ulong punValue);
			[PreserveSig] int GetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out double pfValue);
			[PreserveSig] int GetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out Guid pguidValue);
			[PreserveSig] int GetStringLength([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcchLength);
			[PreserveSig] int GetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
			[PreserveSig] int GetAllocatedString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
			[PreserveSig] int GetBlobSize([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcbBlobSize);
			[PreserveSig] int GetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize, out uint pcbBlobSize);
			[PreserveSig] int GetAllocatedBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
			[PreserveSig] int GetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In, MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
			[PreserveSig] int SetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value);
			[PreserveSig] int DeleteItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey);
			[PreserveSig] int DeleteAllItems();
			[PreserveSig] int SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, uint unValue);
			[PreserveSig] int SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, ulong unValue);
			[PreserveSig] int SetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, double fValue);
			[PreserveSig] int SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In] ref Guid guidValue);
			[PreserveSig] int SetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
			[PreserveSig] int SetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize);
			[PreserveSig] int SetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
			[PreserveSig] int LockStore();
			[PreserveSig] int UnlockStore();
			[PreserveSig] int GetCount(out uint pcItems);
			[PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
			[PreserveSig] int CopyAllItems(IMFAttributes pDest);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555")]
		private interface IMFMediaType
		{
			// IMFAttributes (30 methods)
			[PreserveSig] int GetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pValue);
			[PreserveSig] int GetItemType([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out int pType);
			[PreserveSig] int CompareItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int GetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint punValue);
			[PreserveSig] int GetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out ulong punValue);
			[PreserveSig] int GetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out double pfValue);
			[PreserveSig] int GetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out Guid pguidValue);
			[PreserveSig] int GetStringLength([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcchLength);
			[PreserveSig] int GetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
			[PreserveSig] int GetAllocatedString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
			[PreserveSig] int GetBlobSize([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcbBlobSize);
			[PreserveSig] int GetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize, out uint pcbBlobSize);
			[PreserveSig] int GetAllocatedBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
			[PreserveSig] int GetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In, MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
			[PreserveSig] int SetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value);
			[PreserveSig] int DeleteItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey);
			[PreserveSig] int DeleteAllItems();
			[PreserveSig] int SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, uint unValue);
			[PreserveSig] int SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, ulong unValue);
			[PreserveSig] int SetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, double fValue);
			[PreserveSig] int SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In] ref Guid guidValue);
			[PreserveSig] int SetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
			[PreserveSig] int SetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize);
			[PreserveSig] int SetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
			[PreserveSig] int LockStore();
			[PreserveSig] int UnlockStore();
			[PreserveSig] int GetCount(out uint pcItems);
			[PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
			[PreserveSig] int CopyAllItems(IMFAttributes pDest);

			// IMFMediaType
			[PreserveSig] int GetMajorType(out Guid pguidMajorType);
			[PreserveSig] int IsCompressedFormat([MarshalAs(UnmanagedType.Bool)] out bool pfCompressed);
			[PreserveSig] int IsEqual(IMFMediaType pIMediaType, out uint pdwFlags);
			[PreserveSig] int GetRepresentation([In] Guid guidRepresentation, out IntPtr ppvRepresentation);
			[PreserveSig] int FreeRepresentation([In] Guid guidRepresentation, IntPtr pvRepresentation);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("045FA593-8799-42b8-BC8D-8968C6453507")]
		private interface IMFMediaBuffer
		{
			[PreserveSig] int Lock(out IntPtr ppbBuffer, out int pcbMaxLength, out int pcbCurrentLength);
			[PreserveSig] int Unlock();
			[PreserveSig] int GetCurrentLength(out int pcbCurrentLength);
			[PreserveSig] int SetCurrentLength(int cbCurrentLength);
			[PreserveSig] int GetMaxLength(out int pcbMaxLength);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4")]
		private interface IMFSample
		{
			// IMFAttributes (30 methods)
			[PreserveSig] int GetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pValue);
			[PreserveSig] int GetItemType([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out int pType);
			[PreserveSig] int CompareItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, [MarshalAs(UnmanagedType.Bool)] out bool pbResult);
			[PreserveSig] int GetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint punValue);
			[PreserveSig] int GetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out ulong punValue);
			[PreserveSig] int GetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out double pfValue);
			[PreserveSig] int GetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out Guid pguidValue);
			[PreserveSig] int GetStringLength([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcchLength);
			[PreserveSig] int GetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
			[PreserveSig] int GetAllocatedString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
			[PreserveSig] int GetBlobSize([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out uint pcbBlobSize);
			[PreserveSig] int GetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize, out uint pcbBlobSize);
			[PreserveSig] int GetAllocatedBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
			[PreserveSig] int GetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In, MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
			[PreserveSig] int SetItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr value);
			[PreserveSig] int DeleteItem([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey);
			[PreserveSig] int DeleteAllItems();
			[PreserveSig] int SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, uint unValue);
			[PreserveSig] int SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, ulong unValue);
			[PreserveSig] int SetDouble([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, double fValue);
			[PreserveSig] int SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [In] ref Guid guidValue);
			[PreserveSig] int SetString([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
			[PreserveSig] int SetBlob([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, IntPtr pBuf, uint cbBufSize);
			[PreserveSig] int SetUnknown([In, MarshalAs(UnmanagedType.LPStruct)] Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
			[PreserveSig] int LockStore();
			[PreserveSig] int UnlockStore();
			[PreserveSig] int GetCount(out uint pcItems);
			[PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
			[PreserveSig] int CopyAllItems(IMFAttributes pDest);

			// IMFSample
			[PreserveSig] int GetSampleFlags(out uint pdwSampleFlags);
			[PreserveSig] int SetSampleFlags(uint dwSampleFlags);
			[PreserveSig] int GetSampleTime(out long phnsSampleTime);
			[PreserveSig] int SetSampleTime(long hnsSampleTime);
			[PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
			[PreserveSig] int SetSampleDuration(long hnsSampleDuration);
			[PreserveSig] int GetBufferCount(out uint pdwBufferCount);
			[PreserveSig] int GetBufferByIndex(uint dwIndex, out IMFMediaBuffer ppBuffer);
			[PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
			[PreserveSig] int AddBuffer(IMFMediaBuffer pBuffer);
			[PreserveSig] int RemoveBufferByIndex(uint dwIndex);
			[PreserveSig] int RemoveAllBuffers();
			[PreserveSig] int GetTotalLength(out uint pcbTotalLength);
			[PreserveSig] int CopyToBuffer(IMFMediaBuffer pBuffer);
		}

		[ComImport]
		[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		[Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d")]
		private interface IMFSinkWriter
		{
			[PreserveSig] int AddStream(IMFMediaType pTargetMediaType, out int pdwStreamIndex);
			[PreserveSig] int SetInputMediaType(int dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes pEncodingParameters);
			[PreserveSig] int BeginWriting();
			[PreserveSig] int WriteSample(int dwStreamIndex, IMFSample pSample);
			[PreserveSig] int SendStreamTick(int dwStreamIndex, long llTimestamp);
			[PreserveSig] int PlaceMarker(int dwMarkerType, int dwStreamIndex, IntPtr pvContext);
			[PreserveSig] int NotifyEndOfSegment(int dwStreamIndex);
			[PreserveSig] int Flush(int dwStreamIndex);
			[PreserveSig] int FinalizeWriter();
			[PreserveSig] int GetServiceForStream(int dwStreamIndex, [In] ref Guid guidService, [In] ref Guid riid, out IntPtr ppvObject);
			[PreserveSig] int GetStatistics(int dwStreamIndex, IntPtr pStats);
		}
	}
}
