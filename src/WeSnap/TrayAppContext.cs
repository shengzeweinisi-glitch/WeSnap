using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace WeSnap
{
	internal sealed class TrayAppContext : ApplicationContext
	{
		private readonly SettingsStore _store = new SettingsStore();

		private readonly HotkeyMessageWindow _hkWin = new HotkeyMessageWindow();

		private readonly Icon _icon;

		private readonly NotifyIcon _tray;

		private readonly ToolStripMenuItem _captureItem;

		private readonly ToolStripMenuItem _translateItem;

		private readonly ToolStripMenuItem _recordItem;

		private readonly ToolStripMenuItem _startupItem;

		private readonly ToolStripMenuItem _pinsItem;

		private readonly List<PinWindowForm> _pins = new List<PinWindowForm>();

		private readonly List<TranslateOverlayForm> _translates = new List<TranslateOverlayForm>();

		private readonly Timer _delayTimer = new Timer();

		private AppSettings _settings;

		private bool _capturing;

		private ScreenRecorderSession _activeRecorder;

		private RecordingControlBarForm _activeRecordBar;

		private RecordingFinishedForm _finishedCard;

		public TrayAppContext()
		{
			_settings = _store.Load();
			_icon = AppIconFactory.CreateAppIcon(32);
			_hkWin.Pressed += BeginCapture;
			_hkWin.TranslatePressed += BeginTranslateCapture;

			_captureItem = new ToolStripMenuItem("", null, delegate
			{
				BeginCapture();
			});
			_translateItem = new ToolStripMenuItem("", null, delegate
			{
				BeginTranslateCapture();
			});
			_recordItem = new ToolStripMenuItem("", null, delegate
			{
				if (_activeRecordBar != null && !_activeRecordBar.IsDisposed)
				{
					_activeRecordBar.StopAndFinish();
				}
				else
				{
					BeginRecordCapture();
				}
			});

			_pinsItem = new ToolStripMenuItem("管理贴图 (0)");
			_pinsItem.DropDownItems.Add("显示全部贴图", null, delegate
			{
				foreach (PinWindowForm pin in _pins)
				{
					pin.Visible = true;
				}
				foreach (TranslateOverlayForm tf in _translates)
				{
					tf.Visible = true;
				}
			});
			_pinsItem.DropDownItems.Add("隐藏全部贴图", null, delegate
			{
				foreach (PinWindowForm pin2 in _pins)
				{
					pin2.Visible = false;
				}
				foreach (TranslateOverlayForm tf2 in _translates)
				{
					tf2.Visible = false;
				}
			});
			_pinsItem.DropDownItems.Add(new ToolStripSeparator());
			_pinsItem.DropDownItems.Add("关闭所有贴图与翻译", null, delegate
			{
				CloseAllPins();
				CloseAllTranslates();
			});

			_startupItem = new ToolStripMenuItem("开机自启动")
			{
				Checked = StartupService.IsEnabled(),
				CheckOnClick = true
			};
			_startupItem.CheckedChanged += delegate
			{
				_settings.LaunchAtStartup = _startupItem.Checked;
				StartupService.SetEnabled(_settings.LaunchAtStartup);
				_store.Save(_settings);
			};

			ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
			contextMenuStrip.Items.Add(_captureItem);
			contextMenuStrip.Items.Add(_recordItem);
			contextMenuStrip.Items.Add(_translateItem);
			contextMenuStrip.Items.Add("延时截图 (3秒)", null, delegate
			{
				if (!_capturing)
				{
					_delayTimer.Stop();
					_delayTimer.Interval = 3000;
					_delayTimer.Start();
					Balloon("延时截图", "3 秒后开始截图...", ToolTipIcon.Info);
				}
			});
			contextMenuStrip.Items.Add(_pinsItem);
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add("设置...", null, delegate
			{
				OpenSettings();
			});
			contextMenuStrip.Items.Add(_startupItem);
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add("退出", null, delegate
			{
				ExitApp();
			});

			_tray = new NotifyIcon
			{
				Icon = _icon,
				ContextMenuStrip = contextMenuStrip,
				Visible = true
			};
			_tray.MouseClick += delegate(object s, MouseEventArgs e)
			{
				if (e.Button == MouseButtons.Left)
				{
					BeginCapture();
				}
			};
			_delayTimer.Tick += delegate
			{
				_delayTimer.Stop();
				BeginCapture();
			};

			bool capOk = _hkWin.TryRegister(_settings.CaptureHotkey);
			bool trOk = _hkWin.TryRegisterTranslate(_settings.TranslateHotkey);
			if (capOk && trOk)
			{
				Balloon("WeSnap 已就绪", "截图：" + _settings.CaptureHotkey.ToDisplayString() + "  |  截图翻译：" + _settings.TranslateHotkey.ToDisplayString(), ToolTipIcon.Info);
			}
			else
			{
				List<string> failed = new List<string>();
				if (!capOk) failed.Add("截图 " + _settings.CaptureHotkey.ToDisplayString());
				if (!trOk) failed.Add("截图翻译 " + _settings.TranslateHotkey.ToDisplayString());
				Balloon("快捷键冲突提示", string.Join("、", failed.ToArray()) + " 已被其他软件占用，请右键托盘图标打开“设置”更换快捷键。", ToolTipIcon.Warning);
			}
			UpdateLabels();
		}

		private void UpdateLabels()
		{
			string capTxt = _settings.CaptureHotkey.ToDisplayString();
			string trTxt = _settings.TranslateHotkey.ToDisplayString();
			bool isRecording = _activeRecordBar != null && !_activeRecordBar.IsDisposed;
			_captureItem.Text = "截图 (" + capTxt + ")";
			_recordItem.Text = isRecording ? "■ 停止当前录屏" : "区域 / 窗口录屏";
			_translateItem.Text = "截图翻译 (" + trTxt + ")";
			string trayText = isRecording ? "WeSnap (正在录屏中...)" : ("WeSnap (" + capTxt + " / 翻译 " + trTxt + ")");
			_tray.Text = (trayText.Length > 63) ? trayText.Substring(0, 63) : trayText;
			int totalPins = _pins.Count + _translates.Count;
			_pinsItem.Text = "管理贴图与翻译 (" + totalPins + ")";
			_pinsItem.Enabled = totalPins > 0;
		}

		private void BeginCapture()
		{
			RunCaptureFlow(false, false);
		}

		private void BeginTranslateCapture()
		{
			RunCaptureFlow(true, false);
		}

		private void BeginRecordCapture()
		{
			RunCaptureFlow(false, true);
		}

		private void RunCaptureFlow(bool directTranslate, bool directRecord)
		{
			if (_activeRecordBar != null && !_activeRecordBar.IsDisposed)
			{
				_activeRecordBar.Activate();
				Balloon("正在录屏中", "请先点击悬浮控制条的“停止”按钮（或右键托盘停止录屏）。", ToolTipIcon.Info);
				return;
			}
			if (_capturing)
			{
				return;
			}
			_capturing = true;
			bool startRecordAfterClose = false;
			Rectangle recordBounds = Rectangle.Empty;
			IntPtr recordWindowHandle = IntPtr.Zero;
			try
			{
				Rectangle virtualScreen = SystemInformation.VirtualScreen;
				List<WindowTarget> windows = (_settings.EnableWindowAutoDetect ? WindowEnumeratorService.CaptureVisibleWindows(virtualScreen) : new List<WindowTarget>());
				ScreenSnapshot screenSnapshot = ScreenCaptureService.CaptureVirtualScreen();
				try
				{
					using (CaptureOverlayForm captureOverlayForm = new CaptureOverlayForm(screenSnapshot, windows, _settings, directTranslate, directRecord))
					{
						captureOverlayForm.ShowDialog();
						if (captureOverlayForm.Outcome == CaptureOutcome.RecordRegion && captureOverlayForm.ResultScreenBounds.Width >= 16 && captureOverlayForm.ResultScreenBounds.Height >= 16)
						{
							startRecordAfterClose = true;
							recordBounds = captureOverlayForm.ResultScreenBounds;
							recordWindowHandle = captureOverlayForm.ResultWindowHandle;
						}
						else if (captureOverlayForm.Outcome == CaptureOutcome.CopiedToClipboard && captureOverlayForm.ResultBitmap != null)
						{
							using (Bitmap bmp = captureOverlayForm.ResultBitmap)
							{
								HandleCopy(bmp);
								return;
							}
						}
						else if (captureOverlayForm.Outcome == CaptureOutcome.SavedToFile && captureOverlayForm.ResultBitmap != null)
						{
							using (Bitmap image = captureOverlayForm.ResultBitmap)
							{
								ClipboardService.CopyImage(image);
								if (_settings.ShowCopyNotification && !string.IsNullOrEmpty(captureOverlayForm.SavedFilePath))
								{
									Balloon("截图已保存并复制", "已保存至 " + Path.GetFileName(captureOverlayForm.SavedFilePath) + "，可直接 Ctrl+V 粘贴。", ToolTipIcon.Info);
								}
								return;
							}
						}
						else if (captureOverlayForm.Outcome == CaptureOutcome.PinnedToScreen && captureOverlayForm.ResultBitmap != null)
						{
							ClipboardService.CopyImage(captureOverlayForm.ResultBitmap);
							PinWindowForm pin = new PinWindowForm(captureOverlayForm.ResultBitmap, captureOverlayForm.ResultScreenBounds);
							pin.CloseAllRequested += CloseAllPins;
							pin.FormClosed += delegate
							{
								_pins.Remove(pin);
								UpdateLabels();
							};
							_pins.Add(pin);
							UpdateLabels();
							pin.Show();
							return;
						}
						else if (captureOverlayForm.Outcome == CaptureOutcome.TranslateRegion && captureOverlayForm.ResultBitmap != null)
						{
							TranslateOverlayForm overlay = new TranslateOverlayForm(captureOverlayForm.ResultBitmap, captureOverlayForm.ResultScreenBounds, _settings);
							overlay.CloseAllRequested += CloseAllTranslates;
							overlay.FormClosed += delegate
							{
								_translates.Remove(overlay);
								UpdateLabels();
							};
							_translates.Add(overlay);
							UpdateLabels();
							overlay.Show();
						}
					}
				}
				finally
				{
					screenSnapshot.FullBitmap.Dispose();
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show("截图出错：" + ex.Message, "WeSnap", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
			finally
			{
				_capturing = false;
			}

			if (startRecordAfterClose)
			{
				Application.DoEvents();
				StartRecording(recordBounds, recordWindowHandle);
			}
		}

		private void StartRecording(Rectangle screenBounds, IntPtr windowHandle)
		{
			try
			{
				string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
				if (string.IsNullOrEmpty(baseDir))
				{
					baseDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
				}
				string outDir = Path.Combine(baseDir, "WeSnap");
				Directory.CreateDirectory(outDir);
				string outPath = Path.Combine(outDir, "WeSnap_Rec_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");

				bool followWin = windowHandle != IntPtr.Zero;
				ScreenRecorderSession session = new ScreenRecorderSession(screenBounds, windowHandle, followWin, true, 30, outPath);
				RecordingControlBarForm bar = new RecordingControlBarForm(session);

				bar.RecordingCompleted += delegate(string filePath, TimeSpan duration)
				{
					ReleaseActiveRecorder();
					bool copied = ClipboardService.CopyFilePath(filePath);
					ShowFinishedCard(filePath, duration, copied);
				};
				bar.RecordingCancelled += delegate
				{
					ReleaseActiveRecorder();
					if (_settings.ShowCopyNotification)
					{
						Balloon("已取消录屏", "本次录屏已放弃，未保留文件。", ToolTipIcon.Info);
					}
				};
				bar.RecordingFailed += delegate(string errMsg)
				{
					ReleaseActiveRecorder();
					MessageBox.Show("录屏失败：" + errMsg, "WeSnap 录屏", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				};
				bar.FormClosed += delegate
				{
					if (_activeRecordBar == bar)
					{
						ReleaseActiveRecorder();
					}
				};

				_activeRecorder = session;
				_activeRecordBar = bar;
				UpdateLabels();
				bar.StartRecordingSession();
			}
			catch (Exception ex)
			{
				ReleaseActiveRecorder();
				MessageBox.Show("启动录屏失败：" + ex.Message, "WeSnap 录屏", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		private void ReleaseActiveRecorder()
		{
			ScreenRecorderSession s = _activeRecorder;
			_activeRecorder = null;
			_activeRecordBar = null;
			if (s != null)
			{
				try { s.Dispose(); } catch { }
			}
			UpdateLabels();
		}

		private void ShowFinishedCard(string filePath, TimeSpan duration, bool copied)
		{
			if (_finishedCard != null && !_finishedCard.IsDisposed)
			{
				_finishedCard.Close();
			}
			_finishedCard = new RecordingFinishedForm(filePath, duration, copied);
			_finishedCard.FormClosed += delegate
			{
				_finishedCard = null;
			};
			_finishedCard.Show();
		}

		private void HandleCopy(Bitmap bmp)
		{
			bool flag = ClipboardService.CopyImage(bmp);
			string text = null;
			if (_settings.AutoSaveEnabled)
			{
				try
				{
					string text2 = (string.IsNullOrEmpty(_settings.AutoSaveDirectory) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "WeSnap") : _settings.AutoSaveDirectory);
					Directory.CreateDirectory(text2);
					text = Path.Combine(text2, "WeSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
					bmp.Save(text, ImageFormat.Png);
				}
				catch
				{
					text = null;
				}
			}
			if (_settings.ShowCopyNotification)
			{
				if (!flag)
				{
					Balloon("复制失败", "剪贴板正被其他程序占用，请重试。", ToolTipIcon.Warning);
				}
				else if (text != null)
				{
					Balloon("截图已复制并自动保存", "可直接 Ctrl+V 粘贴（已保存 " + Path.GetFileName(text) + "）", ToolTipIcon.Info);
				}
				else
				{
					Balloon("截图已复制到剪贴板", "切换到任意聊天框或编辑器按 Ctrl+V 即可粘贴。", ToolTipIcon.Info);
				}
			}
		}

		private void CloseAllPins()
		{
			PinWindowForm[] array = _pins.ToArray();
			foreach (PinWindowForm pinWindowForm in array)
			{
				pinWindowForm.Close();
			}
		}

		private void CloseAllTranslates()
		{
			TranslateOverlayForm[] array = _translates.ToArray();
			foreach (TranslateOverlayForm tf in array)
			{
				tf.Close();
			}
		}

		private void OpenSettings()
		{
			_settings.LaunchAtStartup = StartupService.IsEnabled();
			_hkWin.Unregister();
			using (SettingsForm settingsForm = new SettingsForm(_settings, _icon))
			{
				if (settingsForm.ShowDialog() == DialogResult.OK)
				{
					_settings = settingsForm.UpdatedSettings;
					_store.Save(_settings);
					StartupService.SetEnabled(_settings.LaunchAtStartup);
					_startupItem.Checked = _settings.LaunchAtStartup;
					bool capOk = _hkWin.TryRegister(_settings.CaptureHotkey);
					bool trOk = _hkWin.TryRegisterTranslate(_settings.TranslateHotkey);
					UpdateLabels();
					if (!capOk || !trOk)
					{
						List<string> bad = new List<string>();
						if (!capOk) bad.Add("截图快捷键 " + _settings.CaptureHotkey.ToDisplayString());
						if (!trOk) bad.Add("截图翻译快捷键 " + _settings.TranslateHotkey.ToDisplayString());
						MessageBox.Show("无法注册：" + string.Join("、", bad.ToArray()) + "，可能已被其他软件占用，请更换组合键。", "快捷键冲突", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
					}
				}
				else
				{
					_hkWin.TryRegister(_settings.CaptureHotkey);
					_hkWin.TryRegisterTranslate(_settings.TranslateHotkey);
				}
			}
		}

		private void Balloon(string title, string text, ToolTipIcon icon)
		{
			_tray.ShowBalloonTip(2000, title, text, icon);
		}

		private void ExitApp()
		{
			if (_activeRecordBar != null && !_activeRecordBar.IsDisposed)
			{
				_activeRecordBar.CancelRecording();
			}
			if (_finishedCard != null && !_finishedCard.IsDisposed)
			{
				_finishedCard.Close();
			}
			CloseAllPins();
			CloseAllTranslates();
			_delayTimer.Stop();
			_hkWin.Dispose();
			_tray.Visible = false;
			_tray.Dispose();
			_icon.Dispose();
			ExitThread();
		}
	}
}
