using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using NewTek;
using NewTek.NDI;
using Serilog;
using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Extensions.NDI
{
    public class NdiSendContainer : ContentControl, INotifyPropertyChanged, IDisposable
    {
        public static readonly StyledProperty<string> NdiNameProperty =
            AvaloniaProperty.Register<NdiSendContainer, string>(nameof(NdiName), "Unnamed - Fix Me.");

        public string NdiName
        {
            get => GetValue(NdiNameProperty);
            set => SetValue(NdiNameProperty, value);
        }

        public static readonly StyledProperty<int> NdiFrameRateNumeratorProperty =
            AvaloniaProperty.Register<NdiSendContainer, int>(nameof(NdiFrameRateNumerator), 30000);

        public int NdiFrameRateNumerator
        {
            get => GetValue(NdiFrameRateNumeratorProperty);
            set => SetValue(NdiFrameRateNumeratorProperty, value);
        }

        public static readonly StyledProperty<int> NdiFrameRateDenominatorProperty =
            AvaloniaProperty.Register<NdiSendContainer, int>(nameof(NdiFrameRateDenominator), 1000);

        public int NdiFrameRateDenominator
        {
            get => GetValue(NdiFrameRateDenominatorProperty);
            set => SetValue(NdiFrameRateDenominatorProperty, value);
        }

        public static readonly StyledProperty<int> NdiIntegerScaleProperty =
            AvaloniaProperty.Register<NdiSendContainer, int>(nameof(NdiIntegerScale), 1);

        public int NdiIntegerScale
        {
            get => GetValue(NdiIntegerScaleProperty);
            set => SetValue(NdiIntegerScaleProperty, value);
        }

        public static readonly StyledProperty<bool> NdiDropShadowProperty =
            AvaloniaProperty.Register<NdiSendContainer, bool>(nameof(NdiDropShadow), false);

        public bool NdiDropShadow
        {
            get => GetValue(NdiDropShadowProperty);
            set => SetValue(NdiDropShadowProperty, value);
        }

        public static readonly StyledProperty<bool> NdiClockToVideoProperty =
            AvaloniaProperty.Register<NdiSendContainer, bool>(nameof(NdiClockToVideo), true);

        public bool NdiClockToVideo
        {
            get => GetValue(NdiClockToVideoProperty);
            set => SetValue(NdiClockToVideoProperty, value);
        }

        public static readonly StyledProperty<bool> NdiEnabledProperty =
            AvaloniaProperty.Register<NdiSendContainer, bool>(nameof(NdiEnabled), true);

        public bool NdiEnabled
        {
            get => GetValue(NdiEnabledProperty);
            set => SetValue(NdiEnabledProperty, value);
        }

        public static readonly StyledProperty<bool> UseExternalCaptureDriverProperty =
            AvaloniaProperty.Register<NdiSendContainer, bool>(nameof(UseExternalCaptureDriver), false);

        public bool UseExternalCaptureDriver
        {
            get => GetValue(UseExternalCaptureDriverProperty);
            set => SetValue(UseExternalCaptureDriverProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (_attached && (change.Property == NdiNameProperty || change.Property == NdiClockToVideoProperty))
                InitializeNdi();
        }

        private bool _isSendPaused = true;
        public bool IsSendPaused
        {
            get => _isSendPaused;
            private set
            {
                if (_isSendPaused == value) return;
                _isSendPaused = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSendPaused)));
            }
        }

        public new event PropertyChangedEventHandler PropertyChanged;

        private readonly object _sendInstanceLock = new();
        private IntPtr _sendInstancePtr = IntPtr.Zero;

        private DispatcherTimer _captureTimer;
        private Thread _sendThread;
        private bool _exitThread;
        private bool _attached;
        private bool _disposed;

        private bool _ndiInitialized;

        private bool _captureInProgress;

        private RenderTargetBitmap _rtb;

        private readonly BlockingCollection<PendingFrame> _pendingFrames = new();

        private struct PendingFrame
        {
            public byte[] Pixels;
            public int Width, Height, Stride;
            public int FrameRateNum, FrameRateDen;
            public int Scale;
            public bool DropShadow;
            public NDIlib.FourCC_type_e FourCC;
        }

        private byte[] _lastSentPixels;
        private int _lastSentWidth;
        private int _lastSentHeight;
        private int _lastSentStride;
        private int _lastSentFrameRateNum;
        private int _lastSentFrameRateDen;
        private float _lastSentAspect;
        private NDIlib.FourCC_type_e _lastSentFourCC;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _attached = true;

            Log.Debug(
                "[NDI] NdiSendContainer attached (Enabled={Enabled}, ExternalDriver={External}, Name={Name})",
                NdiEnabled, UseExternalCaptureDriver, NdiName);

            if (!NdiEnabled)
            {
                Log.Debug("[NDI] Container dormant (NdiEnabled=false); skipping init.");
                return;
            }

            try
            {
                NdiLibrary.EnsureRuntimeOnPath();

                if (!NDIlib.initialize())
                {
                    Log.Warning("[NDI] NDIlib.initialize() returned false. CPU unsupported or runtime not installed.");
                    return;
                }
                _ndiInitialized = true;

                InitializeNdi();
                if (_sendInstancePtr == IntPtr.Zero)
                {
                    Log.Warning("[NDI] NDIlib.send_create returned IntPtr.Zero for {Name}", NdiName);
                }
                else
                {
                    Log.Information("[NDI] Sender created for {Name} (ptr={Ptr:X})", NdiName, _sendInstancePtr.ToInt64());
                }

                _exitThread = false;
                _sendThread = new Thread(SendThreadProc) { IsBackground = true, Name = "AvaloniaNdiSendThread" };
                _sendThread.Start();

                StartCaptureTimer();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[NDI] Failed to initialize NDI: {Msg}", ex.Message);
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _attached = false;
            Dispose();
        }

        private void InitializeNdi()
        {
            if (string.IsNullOrEmpty(NdiName))
                return;

            lock (_sendInstanceLock)
            {
                if (_sendInstancePtr != IntPtr.Zero)
                {
                    NDIlib.send_destroy(_sendInstancePtr);
                    _sendInstancePtr = IntPtr.Zero;
                }

                IntPtr namePtr = UTF.StringToUtf8(NdiName);

                NDIlib.send_create_t desc = new NDIlib.send_create_t
                {
                    p_ndi_name  = namePtr,
                    p_groups    = IntPtr.Zero,
                    clock_video = NdiClockToVideo,
                    clock_audio = false,
                };

                _sendInstancePtr = NDIlib.send_create(ref desc);

                Marshal.FreeHGlobal(namePtr);
            }
        }

        private const double ExternalDriverPollIntervalMs = 250.0;

        private DateTime _lastMissingSenderLogUtc = DateTime.MinValue;
        private void LogSenderMissingWarning()
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastMissingSenderLogUtc).TotalSeconds < 5) return;
            _lastMissingSenderLogUtc = now;
            Log.Warning(
                "[NDI] TriggerCaptureAsync called but _sendInstancePtr is zero "
                + "(Attached={Attached}, Enabled={Enabled}, NdiInitialized={Init}, Name={Name})",
                _attached, NdiEnabled, _ndiInitialized, NdiName);
        }

        private bool _formatWarningLogged = false;
        private void LogUnsupportedFormatWarning(Avalonia.Platform.PixelFormat? format)
        {
            if (_formatWarningLogged) return;
            _formatWarningLogged = true;
            Log.Warning("[NDI] Unsupported snapshot pixel format {Format}; defaulting to platform default.", format);
        }

        private DateTime _lastCaptureHeartbeatUtc = DateTime.MinValue;
        private int _capturesSinceLastHeartbeat;
        private void LogCaptureHeartbeat(int width, int height)
        {
            _capturesSinceLastHeartbeat++;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastCaptureHeartbeatUtc).TotalSeconds < 5) return;
            Log.Debug("[NDI] Captured {Count} frames in last interval ({W}x{H})",
                _capturesSinceLastHeartbeat, width, height);
            _lastCaptureHeartbeatUtc = now;
            _capturesSinceLastHeartbeat = 0;
        }

        private void StartCaptureTimer()
        {
            double intervalMs;
            if (UseExternalCaptureDriver)
            {
                intervalMs = ExternalDriverPollIntervalMs;
            }
            else
            {
                double fps = NdiFrameRateNumerator / (double)NdiFrameRateDenominator;
                intervalMs = 1000.0 / Math.Max(fps, 1.0);
            }

            _captureTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(intervalMs)
            };
            _captureTimer.Tick += OnCaptureTick;
            _captureTimer.Start();
        }

        private async void OnCaptureTick(object sender, EventArgs e)
        {
            await TriggerCaptureAsync();
        }

        public async Task TriggerCaptureAsync()
        {
            if (_captureInProgress || _disposed)
                return;

            if (_sendInstancePtr == IntPtr.Zero)
            {
                LogSenderMissingWarning();
                return;
            }

            bool hasReceivers = NDIlib.send_get_no_connections(_sendInstancePtr, 0) > 0;
            IsSendPaused = !hasReceivers;

            if (!hasReceivers)
                return;

            if (!IsMeasureValid)
                Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (!IsArrangeValid)
                Arrange(new Rect(DesiredSize));

            if (Bounds.Width < 8 || Bounds.Height < 8)
                return;

            CompositionVisual compositionVisual = ElementComposition.GetElementVisual(this);
            if (compositionVisual == null)
                return;

            double renderScale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;

            _captureInProgress = true;
            try
            {
                using Bitmap snapshot = await compositionVisual.Compositor
                    .CreateCompositionVisualSnapshot(compositionVisual, renderScale);

                if (snapshot == null || _disposed)
                    return;

                int width  = snapshot.PixelSize.Width;
                int height = snapshot.PixelSize.Height;
                int stride     = width * 4;
                int bufferSize = height * stride;

                if (_rtb == null ||
                    _rtb.PixelSize.Width  != width ||
                    _rtb.PixelSize.Height != height)
                {
                    _rtb?.Dispose();
                    _rtb = new RenderTargetBitmap(
                        new PixelSize(width, height),
                        new Vector(96 * renderScale, 96 * renderScale));
                }

                using (var ctx = _rtb.CreateDrawingContext())
                {
                    ctx.DrawImage(snapshot, new Rect(0, 0, width / renderScale, height / renderScale));
                }

                NDIlib.FourCC_type_e platformDefault = RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                    ? NDIlib.FourCC_type_e.FourCC_type_RGBA
                    : NDIlib.FourCC_type_e.FourCC_type_BGRA;

                PixelFormat? rtbFormat = _rtb.Format;
                NDIlib.FourCC_type_e ndiFormat;
                if (rtbFormat == PixelFormat.Bgra8888)
                    ndiFormat = NDIlib.FourCC_type_e.FourCC_type_BGRA;
                else if (rtbFormat == PixelFormat.Rgba8888)
                    ndiFormat = NDIlib.FourCC_type_e.FourCC_type_RGBA;
                else
                {
                    LogUnsupportedFormatWarning(rtbFormat);
                    ndiFormat = platformDefault;
                }

                byte[] pixels = new byte[bufferSize];

                GCHandle gch = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    _rtb.CopyPixels(
                        new PixelRect(0, 0, width, height),
                        gch.AddrOfPinnedObject(),
                        bufferSize,
                        stride);
                }
                finally
                {
                    gch.Free();
                }

                _pendingFrames.Add(new PendingFrame
                {
                    Pixels       = pixels,
                    Width        = width,
                    Height       = height,
                    Stride       = stride,
                    FrameRateNum = NdiFrameRateNumerator,
                    FrameRateDen = NdiFrameRateDenominator,
                    Scale        = Math.Max(NdiIntegerScale, 1),
                    DropShadow   = NdiDropShadow,
                    FourCC       = ndiFormat,
                });

                LogCaptureHeartbeat(width, height);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[NDI] Capture failed: {Msg}", ex.Message);
            }
            finally
            {
                _captureInProgress = false;
            }
        }

        private void SendThreadProc()
        {
            Log.Debug("[NDI] Send thread started.");
            try
            {
                while (!_exitThread)
                {
                    try
                    {
                        ProcessOneFrame();
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        LogSendFailure(ex);
                    }
                }
            }
            finally
            {
                Log.Debug("[NDI] Send thread exiting (exitRequested={Exit}).", _exitThread);
            }
        }

        private void ProcessOneFrame()
        {
            if (!_pendingFrames.TryTake(out PendingFrame frame, 250))
            {
                SendCachedHeartbeatFrame();
                return;
            }

            while (_pendingFrames.Count > 1)
                _pendingFrames.TryTake(out _);

            NdiImageProcessing.UnPremultiply(frame.Pixels);

            byte[] pixels = frame.DropShadow
                ? NdiImageProcessing.FastDropShadow(frame.Pixels, frame.Width, frame.Height, frame.Stride)
                : frame.Pixels;

            pixels = NdiImageProcessing.ScaleBuffer(pixels, frame.Width, frame.Height, frame.Stride, frame.Scale);

            int scaledWidth  = frame.Width  * frame.Scale;
            int scaledHeight = frame.Height * frame.Scale;
            int stride       = scaledWidth  * 4;
            float aspect     = (float)frame.Width / frame.Height;

            if (SendVideoFrame(pixels, scaledWidth, scaledHeight, stride,
                               frame.FourCC, frame.FrameRateNum, frame.FrameRateDen, aspect))
            {
                _lastSentPixels       = pixels;
                _lastSentWidth        = scaledWidth;
                _lastSentHeight       = scaledHeight;
                _lastSentStride       = stride;
                _lastSentFrameRateNum = frame.FrameRateNum;
                _lastSentFrameRateDen = frame.FrameRateDen;
                _lastSentAspect       = aspect;
                _lastSentFourCC       = frame.FourCC;
            }
        }

        private void SendCachedHeartbeatFrame()
        {
            if (_lastSentPixels == null || _disposed || _exitThread)
                return;
            if (_sendInstancePtr == IntPtr.Zero)
                return;

            SendVideoFrame(_lastSentPixels, _lastSentWidth, _lastSentHeight,
                           _lastSentStride, _lastSentFourCC,
                           _lastSentFrameRateNum, _lastSentFrameRateDen,
                           _lastSentAspect);
        }

        private bool SendVideoFrame(byte[] pixels, int width, int height, int stride,
                                    NDIlib.FourCC_type_e fourCC, int frameRateNum,
                                    int frameRateDen, float aspect)
        {
            int bufferSize = height * stride;
            IntPtr bufferPtr = Marshal.AllocHGlobal(bufferSize);
            bool sent = false;
            try
            {
                Marshal.Copy(pixels, 0, bufferPtr, bufferSize);

                NDIlib.video_frame_v2_t videoFrame = new NDIlib.video_frame_v2_t
                {
                    xres                 = width,
                    yres                 = height,
                    FourCC               = fourCC,
                    frame_rate_N         = frameRateNum,
                    frame_rate_D         = frameRateDen,
                    picture_aspect_ratio = aspect,
                    frame_format_type    = NDIlib.frame_format_type_e.frame_format_type_progressive,
                    timecode             = NDIlib.send_timecode_synthesize,
                    p_data               = bufferPtr,
                    line_stride_in_bytes = stride,
                    p_metadata           = IntPtr.Zero,
                    timestamp            = 0,
                };

                if (Monitor.TryEnter(_sendInstanceLock, 250))
                {
                    try
                    {
                        if (_sendInstancePtr != IntPtr.Zero)
                        {
                            NDIlib.send_send_video_v2(_sendInstancePtr, ref videoFrame);
                            sent = true;
                        }
                    }
                    finally
                    {
                        Monitor.Exit(_sendInstanceLock);
                    }
                }

                if (sent)
                    LogSendHeartbeat();
            }
            finally
            {
                Marshal.FreeHGlobal(bufferPtr);
            }
            return sent;
        }

        private DateTime _lastSendHeartbeatUtc = DateTime.MinValue;
        private int _sendsSinceLastHeartbeat;
        private void LogSendHeartbeat()
        {
            _sendsSinceLastHeartbeat++;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastSendHeartbeatUtc).TotalSeconds < 5) return;
            Log.Debug("[NDI] Sent {Count} frames in last interval.", _sendsSinceLastHeartbeat);
            _lastSendHeartbeatUtc = now;
            _sendsSinceLastHeartbeat = 0;
        }

        private DateTime _lastSendFailureLogUtc = DateTime.MinValue;
        private void LogSendFailure(Exception ex)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastSendFailureLogUtc).TotalSeconds < 5) return;
            _lastSendFailureLogUtc = now;
            Log.Error(ex, "[NDI] Send thread frame processing failed: {Msg}", ex.Message);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        ~NdiSendContainer() => Dispose(false);

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            _disposed = true;

            if (disposing)
            {
                _captureTimer?.Stop();
                _captureTimer = null;

                _exitThread = true;
                _sendThread?.Join(500);
                _sendThread = null;

                _pendingFrames.CompleteAdding();
                _rtb?.Dispose();
                _rtb = null;
                _lastSentPixels = null;
            }

            try
            {
                lock (_sendInstanceLock)
                {
                    if (_sendInstancePtr != IntPtr.Zero)
                    {
                        NDIlib.send_destroy(_sendInstancePtr);
                        _sendInstancePtr = IntPtr.Zero;
                    }
                }

                if (_ndiInitialized)
                {
                    NDIlib.destroy();
                    _ndiInitialized = false;
                    Log.Debug("[NDI] NdiSendContainer disposed; NDIlib.destroy() called.");
                }
                else
                {
                    Log.Debug("[NDI] NdiSendContainer disposed; skipping NDIlib.destroy() (was dormant).");
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[NDI] Error during NDI cleanup: {Msg}", ex.Message);
            }
        }
    }
}
