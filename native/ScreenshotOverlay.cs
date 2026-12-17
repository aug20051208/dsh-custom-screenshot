using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DshCustomScreenshot
{
    internal static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("shcore.dll")]
        internal static extern int SetProcessDpiAwareness(int awareness);

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern bool BitBlt(IntPtr destinationDc, int x, int y, int width, int height,
            IntPtr sourceDc, int sourceX, int sourceY, int rasterOperation);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr hdc);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool OpenClipboard(IntPtr newOwner);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetClipboardData(uint format, IntPtr memoryHandle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern uint RegisterClipboardFormat(string formatName);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr GlobalLock(IntPtr memoryHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool GlobalUnlock(IntPtr memoryHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr GlobalFree(IntPtr memoryHandle);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UnregisterHotKey(IntPtr windowHandle, int id);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName,
            int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool DestroyWindow(IntPtr windowHandle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool PeekMessage(out NativeMessage message, IntPtr windowHandle,
            uint minMessage, uint maxMessage, uint removeMessage);

        [DllImport("user32.dll")]
        internal static extern bool TranslateMessage(ref NativeMessage message);

        [DllImport("user32.dll")]
        internal static extern IntPtr DispatchMessage(ref NativeMessage message);

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern bool Process32First(IntPtr snapshot, ref ProcessEntry32 entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry32 entry);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeMessage
        {
            internal IntPtr hwnd;
            internal uint message;
            internal UIntPtr wParam;
            internal IntPtr lParam;
            internal uint time;
            internal int pointX;
            internal int pointY;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct ProcessEntry32
        {
            internal uint size;
            internal uint usage;
            internal uint processId;
            internal IntPtr defaultHeapId;
            internal uint moduleId;
            internal uint threads;
            internal uint parentProcessId;
            internal int priorityClassBase;
            internal uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            internal string executableFile;
        }
    }

    internal sealed class CaptureResult
    {
        internal int Width;
        internal int Height;
        internal int SourceWidth;
        internal int SourceHeight;
        internal int Bytes;
    }

    internal static class Program
    {
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;
        private const int MaxLongEdge = 1800;
        private const long JpegQuality = 82L;
        private const uint CF_DIB = 8;
        private const uint GMEM_MOVEABLE = 0x0002;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--hotkey-agent")
                {
                    return HotkeyAgent.Run(args);
                }
                EnableDpiAwareness();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length > 0 && args[0] == "--info")
                {
                    WriteLine(BuildInfoJson());
                    return 0;
                }
                WriteLine(RunCapture());
                return 0;
            }
            catch (Exception error)
            {
                WriteLine("{\"status\":\"error\",\"message\":\"" + EscapeJson(error.Message) + "\"}");
                return 2;
            }
        }

        private static void EnableDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
                if (NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            try
            {
                // PROCESS_PER_MONITOR_DPI_AWARE
                if (NativeMethods.SetProcessDpiAwareness(2) == 0) return;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            try { NativeMethods.SetProcessDPIAware(); } catch { }
        }

        private static Rectangle GetVirtualScreenBounds()
        {
            int x = NativeMethods.GetSystemMetrics(SM_XVIRTUALSCREEN);
            int y = NativeMethods.GetSystemMetrics(SM_YVIRTUALSCREEN);
            int width = NativeMethods.GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int height = NativeMethods.GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (width <= 0 || height <= 0) throw new InvalidOperationException("No active display was found.");
            return new Rectangle(x, y, width, height);
        }

        private static string BuildInfoJson()
        {
            Rectangle virtualBounds = GetVirtualScreenBounds();
            StringBuilder json = new StringBuilder();
            json.Append("{\"status\":\"ok\"");
            json.Append(",\"virtual\":").Append(RectJson(virtualBounds));
            json.Append(",\"monitors\":[");
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                if (i > 0) json.Append(',');
                json.Append("{\"device\":\"").Append(EscapeJson(screens[i].DeviceName)).Append("\",\"primary\":")
                    .Append(screens[i].Primary ? "true" : "false").Append(",\"bounds\":")
                    .Append(RectJson(screens[i].Bounds)).Append('}');
            }
            json.Append("]}");
            return json.ToString();
        }

        private static string RectJson(Rectangle rect)
        {
            return "{\"x\":" + rect.X + ",\"y\":" + rect.Y + ",\"width\":" + rect.Width + ",\"height\":" + rect.Height + "}";
        }

        private static string RunCapture()
        {
            Rectangle virtualBounds = GetVirtualScreenBounds();
            IntPtr previousForeground = NativeMethods.GetForegroundWindow();
            using (Bitmap frozen = CaptureScreen(virtualBounds))
            {
                try
                {
                    using (SelectionForm overlay = new SelectionForm(frozen, virtualBounds))
                    {
                        DialogResult result = overlay.ShowDialog();
                        CaptureResult captured = overlay.Result;
                        if (result != DialogResult.OK || captured == null)
                        {
                            return "{\"status\":\"cancelled\"}";
                        }
                        StringBuilder json = new StringBuilder(256);
                        json.Append("{\"status\":\"copied\"");
                        json.Append(",\"width\":").Append(captured.Width);
                        json.Append(",\"height\":").Append(captured.Height);
                        json.Append(",\"sourceWidth\":").Append(captured.SourceWidth);
                        json.Append(",\"sourceHeight\":").Append(captured.SourceHeight);
                        json.Append(",\"bytes\":").Append(captured.Bytes);
                        json.Append('}');
                        return json.ToString();
                    }
                }
                finally
                {
                    if (previousForeground != IntPtr.Zero && NativeMethods.IsWindow(previousForeground))
                    {
                        NativeMethods.SetForegroundWindow(previousForeground);
                    }
                }
            }
        }

        private static Bitmap CaptureScreen(Rectangle virtualBounds)
        {
            const int SRCCOPY = 0x00CC0020;
            const int CAPTUREBLT = 0x40000000;
            IntPtr screenDc = IntPtr.Zero;
            IntPtr memoryDc = IntPtr.Zero;
            IntPtr bitmapHandle = IntPtr.Zero;
            IntPtr previousObject = IntPtr.Zero;
            bool selected = false;
            try
            {
                screenDc = NativeMethods.GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero) throw new InvalidOperationException("The desktop device context is unavailable.");
                memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
                if (memoryDc == IntPtr.Zero) throw new InvalidOperationException("A capture memory context could not be created.");
                bitmapHandle = NativeMethods.CreateCompatibleBitmap(screenDc, virtualBounds.Width, virtualBounds.Height);
                if (bitmapHandle == IntPtr.Zero) throw new InvalidOperationException("A capture bitmap could not be created.");
                previousObject = NativeMethods.SelectObject(memoryDc, bitmapHandle);
                selected = true;
                bool copied = NativeMethods.BitBlt(memoryDc, 0, 0, virtualBounds.Width, virtualBounds.Height,
                    screenDc, virtualBounds.X, virtualBounds.Y, SRCCOPY | CAPTUREBLT);
                if (!copied)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new InvalidOperationException("The screen could not be captured (Win32 error " + error + ").");
                }
                return Image.FromHbitmap(bitmapHandle);
            }
            finally
            {
                if (selected) NativeMethods.SelectObject(memoryDc, previousObject);
                if (bitmapHandle != IntPtr.Zero) NativeMethods.DeleteObject(bitmapHandle);
                if (memoryDc != IntPtr.Zero) NativeMethods.DeleteDC(memoryDc);
                if (screenDc != IntPtr.Zero) NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        internal static Bitmap RenderSelection(Bitmap full, Rectangle selection, int maxLongEdge, out int outputWidth, out int outputHeight)
        {
            int sourceWidth = selection.Width;
            int sourceHeight = selection.Height;
            int longEdge = Math.Max(sourceWidth, sourceHeight);
            if (longEdge <= maxLongEdge)
            {
                outputWidth = sourceWidth;
                outputHeight = sourceHeight;
                return full.Clone(selection, PixelFormat.Format24bppRgb);
            }

            double scale = (double)maxLongEdge / (double)longEdge;
            outputWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale, MidpointRounding.AwayFromZero));
            outputHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale, MidpointRounding.AwayFromZero));
            Bitmap output = new Bitmap(outputWidth, outputHeight, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(output))
                using (ImageAttributes attributes = new ImageAttributes())
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    Rectangle destination = new Rectangle(0, 0, outputWidth, outputHeight);
                    graphics.DrawImage(full, destination, selection.X, selection.Y, sourceWidth, sourceHeight,
                        GraphicsUnit.Pixel, attributes);
                }
                return output;
            }
            catch
            {
                output.Dispose();
                throw;
            }
        }

        internal static void SaveJpeg(Bitmap bitmap, Stream stream, long quality)
        {
            ImageCodecInfo jpegCodec = null;
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid)
                {
                    jpegCodec = codec;
                    break;
                }
            }
            if (jpegCodec == null) throw new InvalidOperationException("JPEG encoder is unavailable.");
            using (EncoderParameters parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bitmap.Save(stream, jpegCodec, parameters);
            }
        }

        internal static void CopyImageToClipboard(Bitmap bitmap)
        {
            byte[] dib = BuildDeviceIndependentBitmap(bitmap);
            bool opened = false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                if (NativeMethods.OpenClipboard(IntPtr.Zero))
                {
                    opened = true;
                    break;
                }
                Thread.Sleep(55);
            }
            if (!opened) throw new ExternalException("The clipboard is busy.");
            IntPtr memoryHandle = IntPtr.Zero;
            try
            {
                if (!NativeMethods.EmptyClipboard()) throw new ExternalException("The clipboard could not be cleared.");
                memoryHandle = NativeMethods.GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)dib.Length));
                if (memoryHandle == IntPtr.Zero) throw new OutOfMemoryException("Clipboard memory allocation failed.");
                IntPtr destination = NativeMethods.GlobalLock(memoryHandle);
                if (destination == IntPtr.Zero) throw new ExternalException("Clipboard memory could not be locked.");
                try
                {
                    Marshal.Copy(dib, 0, destination, dib.Length);
                }
                finally
                {
                    NativeMethods.GlobalUnlock(memoryHandle);
                }
                if (NativeMethods.SetClipboardData(CF_DIB, memoryHandle) == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new ExternalException("Clipboard data could not be set (Win32 error " + error + ").");
                }
                memoryHandle = IntPtr.Zero; // Clipboard now owns the allocation.
            }
            finally
            {
                if (memoryHandle != IntPtr.Zero) NativeMethods.GlobalFree(memoryHandle);
                NativeMethods.CloseClipboard();
            }
        }

        internal static void CopyImageToClipboardWithPng(Bitmap fallbackBitmap, byte[] pngBytes)
        {
            byte[] dib = BuildDeviceIndependentBitmap(fallbackBitmap);
            uint pngFormat = NativeMethods.RegisterClipboardFormat("PNG");
            if (pngFormat == 0) throw new ExternalException("The PNG clipboard format could not be registered.");
            bool opened = false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                if (NativeMethods.OpenClipboard(IntPtr.Zero))
                {
                    opened = true;
                    break;
                }
                Thread.Sleep(55);
            }
            if (!opened) throw new ExternalException("The clipboard is busy.");
            try
            {
                if (!NativeMethods.EmptyClipboard()) throw new ExternalException("The clipboard could not be cleared.");
                SetClipboardBlock(pngFormat, pngBytes);
                SetClipboardBlock(CF_DIB, dib);
            }
            finally
            {
                NativeMethods.CloseClipboard();
            }
        }

        private static void SetClipboardBlock(uint format, byte[] data)
        {
            IntPtr memoryHandle = NativeMethods.GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)data.Length));
            if (memoryHandle == IntPtr.Zero) throw new OutOfMemoryException("Clipboard memory allocation failed.");
            IntPtr destination = NativeMethods.GlobalLock(memoryHandle);
            if (destination == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(memoryHandle);
                throw new ExternalException("Clipboard memory could not be locked.");
            }
            try
            {
                Marshal.Copy(data, 0, destination, data.Length);
            }
            finally
            {
                NativeMethods.GlobalUnlock(memoryHandle);
            }
            if (NativeMethods.SetClipboardData(format, memoryHandle) == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                NativeMethods.GlobalFree(memoryHandle);
                throw new ExternalException("Clipboard data could not be set (Win32 error " + error + ").");
            }
        }

        internal static Bitmap RenderStyledSelection(Bitmap full, Rectangle selection, int maxLongEdge,
            int cornerPercent, int shadowPercent, out int outputWidth, out int outputHeight)
        {
            int baseWidth;
            int baseHeight;
            using (Bitmap baseBitmap = RenderSelection(full, selection, maxLongEdge, out baseWidth, out baseHeight))
            {
                float corner = Math.Max(0, Math.Min(100, cornerPercent)) / 100f;
                float shadow = Math.Max(0, Math.Min(100, shadowPercent)) / 100f;
                float radius = Math.Min(baseWidth, baseHeight) * 0.5f * corner;
                int pad = 0;
                int offsetY = 0;
                if (shadow > 0f)
                {
                    pad = (int)Math.Round(Math.Min(baseWidth, baseHeight) * 0.065f * shadow);
                    if (pad < 6) pad = 6;
                    offsetY = (int)Math.Round(pad * 0.35f);
                    if (offsetY < 2) offsetY = 2;
                }
                int cardX = pad;
                int cardY = pad;
                int paddedWidth = baseWidth + pad * 2;
                int paddedHeight = baseHeight + pad * 2 + offsetY;
                Bitmap styled = new Bitmap(paddedWidth, paddedHeight, PixelFormat.Format32bppArgb);
                try
                {
                    using (Graphics graphics = Graphics.FromImage(styled))
                    {
                        graphics.Clear(Color.Transparent);
                        graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (shadow > 0f)
                        {
                            const int maxLayers = 24;
                            int layers = Math.Max(6, (int)Math.Round(maxLayers * shadow));
                            int alphaPerLayer = Math.Max(1, (int)Math.Round(255f * 0.60f * shadow / layers));
                            for (int index = layers - 1; index >= 0; index--)
                            {
                                float expansion = pad * (index + 1) / (float)layers;
                                RectangleF shadowRect = new RectangleF(cardX - expansion, cardY - expansion + offsetY,
                                    baseWidth + 2f * expansion, baseHeight + 2f * expansion);
                                float shadowRadius = radius + expansion;
                                using (GraphicsPath shadowPath = CreateRoundedRectPath(shadowRect, shadowRadius))
                                using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(alphaPerLayer, 0, 0, 0)))
                                {
                                    graphics.FillPath(shadowBrush, shadowPath);
                                }
                            }
                        }
                        RectangleF cardRect = new RectangleF(cardX, cardY, baseWidth, baseHeight);
                        GraphicsState saved = graphics.Save();
                        using (GraphicsPath cardPath = CreateRoundedRectPath(cardRect, radius))
                        {
                            if (radius > 0.5f) graphics.SetClip(cardPath, CombineMode.Replace);
                            else graphics.SetClip(new RectangleF(cardX, cardY, baseWidth, baseHeight));
                            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                            graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            graphics.DrawImage(baseBitmap, new Rectangle(cardX, cardY, baseWidth, baseHeight),
                                0, 0, baseWidth, baseHeight, GraphicsUnit.Pixel);
                        }
                        graphics.Restore(saved);
                    }
                    if (Math.Max(paddedWidth, paddedHeight) > maxLongEdge)
                    {
                        double scale = (double)maxLongEdge / Math.Max(paddedWidth, paddedHeight);
                        int scaledWidth = Math.Max(1, (int)Math.Round(paddedWidth * scale, MidpointRounding.AwayFromZero));
                        int scaledHeight = Math.Max(1, (int)Math.Round(paddedHeight * scale, MidpointRounding.AwayFromZero));
                        Bitmap scaled = new Bitmap(scaledWidth, scaledHeight, PixelFormat.Format32bppArgb);
                        try
                        {
                            using (Graphics graphics = Graphics.FromImage(scaled))
                            using (ImageAttributes attributes = new ImageAttributes())
                            {
                                graphics.Clear(Color.Transparent);
                                graphics.CompositingQuality = CompositingQuality.HighQuality;
                                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                graphics.SmoothingMode = SmoothingMode.HighQuality;
                                attributes.SetWrapMode(WrapMode.TileFlipXY);
                                graphics.DrawImage(styled, new Rectangle(0, 0, scaledWidth, scaledHeight),
                                    0, 0, paddedWidth, paddedHeight, GraphicsUnit.Pixel, attributes);
                            }
                            outputWidth = scaledWidth;
                            outputHeight = scaledHeight;
                            styled.Dispose();
                            return scaled;
                        }
                        catch
                        {
                            scaled.Dispose();
                            throw;
                        }
                    }
                    outputWidth = paddedWidth;
                    outputHeight = paddedHeight;
                    return styled;
                }
                catch
                {
                    styled.Dispose();
                    throw;
                }
            }
        }

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            GraphicsPath path = new GraphicsPath();
            if (diameter <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static byte[] BuildDeviceIndependentBitmap(Bitmap source)
        {
            int width = source.Width;
            int height = source.Height;
            int stride = ((width * 24 + 31) / 32) * 4;
            int pixelBytes = stride * height;
            byte[] buffer = new byte[40 + pixelBytes];
            // BITMAPINFOHEADER (40 bytes), bottom-up 24-bit BI_RGB DIB.
            WriteInt32(buffer, 0, 40);
            WriteInt32(buffer, 4, width);
            WriteInt32(buffer, 8, height);
            WriteInt16(buffer, 12, 1);
            WriteInt16(buffer, 14, 24);
            WriteInt32(buffer, 16, 0);
            WriteInt32(buffer, 20, pixelBytes);
            WriteInt32(buffer, 24, 2835);
            WriteInt32(buffer, 28, 2835);
            WriteInt32(buffer, 32, 0);
            WriteInt32(buffer, 36, 0);
            using (Bitmap normalized = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(normalized))
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, width, height, GraphicsUnit.Pixel);
                }
                BitmapData data = normalized.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    byte[] row = new byte[stride];
                    for (int y = 0; y < height; y++)
                    {
                        int sourceRow = height - 1 - y;
                        Marshal.Copy(IntPtr.Add(data.Scan0, sourceRow * data.Stride), row, 0, width * 3);
                        Buffer.BlockCopy(row, 0, buffer, 40 + y * stride, stride);
                    }
                }
                finally
                {
                    normalized.UnlockBits(data);
                }
            }
            return buffer;
        }

        private static void WriteInt16(byte[] buffer, int offset, short value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        private static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteLine(string text)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Console.Out.Write(text);
            Console.Out.Flush();
        }

        private static string EscapeJson(string value)
        {
            if (value == null) return "";
            StringBuilder escaped = new StringBuilder(value.Length + 16);
            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\': escaped.Append("\\\\"); break;
                    case '"': escaped.Append("\\\""); break;
                    case '\n': escaped.Append("\\n"); break;
                    case '\r': escaped.Append("\\r"); break;
                    case '\t': escaped.Append("\\t"); break;
                    default:
                        if (c < 32) escaped.Append("\\u").Append(((int)c).ToString("x4"));
                        else escaped.Append(c);
                        break;
                }
            }
            return escaped.ToString();
        }
    }

    /// <summary>
    /// Resident, windowless helper that owns the system-wide capture hotkey only
    /// while DSH is not the foreground application. When DSH is active the
    /// existing DSH shortcut handles the same key, so a press is never handled
    /// twice and the composer keeps its toast/focus behaviour.
    /// </summary>
    internal static class HotkeyAgent
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_S = 0x53;
        private const int HOTKEY_ID = 1;
        private const uint PM_REMOVE = 0x0001;
        private const uint TH32CS_SNAPPROCESS = 0x00000002;
        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        private static volatile bool stopRequested;

        internal static int Run(string[] args)
        {
            bool debug = Environment.GetEnvironmentVariable("DSH_HOTKEY_DEBUG") == "1";
            uint rootPid = 0;
            bool watchStdin = false;
            for (int index = 1; index < args.Length; index++)
            {
                if (args[index] == "--dsh-pid" && index + 1 < args.Length)
                {
                    uint.TryParse(args[++index], out rootPid);
                }
                else if (args[index] == "--watch-stdin")
                {
                    watchStdin = true;
                }
            }

            stopRequested = false;
            if (watchStdin)
            {
                Thread watcher = new Thread(WatchOwnerStdin);
                watcher.IsBackground = true;
                watcher.Start();
            }

            IntPtr window = NativeMethods.CreateWindowEx(0, "STATIC", "DshScreenshotHotkey", 0,
                0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (debug) Console.Error.WriteLine("[hotkey-debug] started root=" + rootPid + " window=" + window + " watchStdin=" + watchStdin);
            if (window == IntPtr.Zero)
            {
                Console.Error.WriteLine("[hotkey] Could not create the hotkey listener window.");
                return 1;
            }

            bool registered = false;
            bool dshForeground = true;
            IntPtr lastForeground = IntPtr.Zero;
            int lastLoggedError = 0;
            long lastRegisterAttempt = 0;
            try
            {
                while (!stopRequested)
                {
                    IntPtr foreground = NativeMethods.GetForegroundWindow();
                    if (foreground != lastForeground)
                    {
                        lastForeground = foreground;
                        dshForeground = IsDshForeground(foreground, rootPid);
                        if (debug) Console.Error.WriteLine("[hotkey-debug] foreground changed dshForeground=" + dshForeground);
                    }

                    // The global registration is intentionally parked while DSH
                    // has focus; DSH's own shortcut then receives the keystroke.
                    bool wantRegistered = !dshForeground;
                    if (wantRegistered && !registered)
                    {
                        long now = Environment.TickCount;
                        if (lastRegisterAttempt == 0 || unchecked((uint)(now - (int)lastRegisterAttempt)) >= 2000)
                        {
                            lastRegisterAttempt = now;
                            if (NativeMethods.RegisterHotKey(window, HOTKEY_ID,
                                MOD_ALT | MOD_CONTROL | MOD_NOREPEAT, VK_S))
                            {
                                registered = true;
                                lastLoggedError = 0;
                                if (debug) Console.Error.WriteLine("[hotkey-debug] global Ctrl+Alt+S registered");
                            }
                            else
                            {
                                int error = Marshal.GetLastWin32Error();
                                if (error != lastLoggedError)
                                {
                                    lastLoggedError = error;
                                    Console.Error.WriteLine("[hotkey] Ctrl+Alt+S is unavailable globally (Win32 error " + error + ").");
                                }
                            }
                        }
                    }
                    else if (!wantRegistered && registered)
                    {
                        NativeMethods.UnregisterHotKey(window, HOTKEY_ID);
                        registered = false;
                    }

                    bool pressed = false;
                    NativeMethods.NativeMessage message;
                    while (NativeMethods.PeekMessage(out message, IntPtr.Zero, 0, 0, PM_REMOVE))
                    {
                        if (message.message == WM_HOTKEY && message.wParam.ToUInt64() == HOTKEY_ID)
                        {
                            pressed = true;
                            if (debug) Console.Error.WriteLine("[hotkey-debug] WM_HOTKEY received");
                        }
                        NativeMethods.TranslateMessage(ref message);
                        NativeMethods.DispatchMessage(ref message);
                    }

                    if (pressed && registered)
                    {
                        NativeMethods.UnregisterHotKey(window, HOTKEY_ID);
                        registered = false;
                        RunOverlay();
                        lastForeground = IntPtr.Zero;
                    }
                    Thread.Sleep(35);
                }
            }
            finally
            {
                if (registered) NativeMethods.UnregisterHotKey(window, HOTKEY_ID);
                NativeMethods.DestroyWindow(window);
                if (debug) Console.Error.WriteLine("[hotkey-debug] agent stopped");
            }
            return 0;
        }

        private static void WatchOwnerStdin()
        {
            try
            {
                using (Stream input = Console.OpenStandardInput())
                {
                    byte[] buffer = new byte[64];
                    while (input.Read(buffer, 0, buffer.Length) > 0)
                    {
                        // Host never sends data; it only keeps the pipe open
                        // while the plugin is alive.
                    }
                }
            }
            catch { }
            finally { stopRequested = true; }
        }

        private static void RunOverlay()
        {
            try
            {
                string directory = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(directory)) return;
                string overlay = Path.Combine(directory, "ScreenshotOverlay.exe");
                if (!File.Exists(overlay)) return;
                using (Process child = Process.Start(new ProcessStartInfo
                {
                    FileName = overlay,
                    WorkingDirectory = directory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }))
                {
                    if (child == null) return;
                    while (!child.HasExited)
                    {
                        if (stopRequested)
                        {
                            try { child.Kill(); } catch { }
                            break;
                        }
                        Thread.Sleep(30);
                    }
                }
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("[hotkey] Could not start the capture overlay: " + error.Message);
            }
        }

        private static bool IsDshForeground(IntPtr foreground, uint rootPid)
        {
            if (foreground == IntPtr.Zero) return false;
            uint foregroundPid;
            NativeMethods.GetWindowThreadProcessId(foreground, out foregroundPid);
            if (foregroundPid == 0) return false;

            IntPtr snapshot = NativeMethods.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snapshot == IntPtr.Zero || snapshot == INVALID_HANDLE_VALUE) return false;
            try
            {
                Dictionary<uint, uint> parents = new Dictionary<uint, uint>(256);
                string foregroundName = null;
                NativeMethods.ProcessEntry32 entry = new NativeMethods.ProcessEntry32();
                entry.size = (uint)Marshal.SizeOf(typeof(NativeMethods.ProcessEntry32));
                if (NativeMethods.Process32First(snapshot, ref entry))
                {
                    do
                    {
                        parents[entry.processId] = entry.parentProcessId;
                        if (entry.processId == foregroundPid) foregroundName = entry.executableFile;
                    }
                    while (NativeMethods.Process32Next(snapshot, ref entry));
                }
                if (rootPid == 0)
                {
                    return foregroundName != null
                        && foregroundName.IndexOf("DeepSeek Harness", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                uint current = foregroundPid;
                for (int depth = 0; depth < 16 && current != 0; depth++)
                {
                    if (current == rootPid) return true;
                    uint parent;
                    if (!parents.TryGetValue(current, out parent)) break;
                    if (parent == current) break;
                    current = parent;
                }
                return false;
            }
            finally
            {
                NativeMethods.CloseHandle(snapshot);
            }
        }
    }

    internal enum InteractionMode
    {
        None,
        Creating,
        Moving,
        Resizing,
        Slider
    }

    internal sealed class SelectionForm : Form
    {
        private const int WM_DPICHANGED = 0x02E0;
        private const int MinSelectionSize = 8;
        private const int HandleCount = 8;
        private readonly Bitmap frozen;
        private readonly Rectangle virtualBounds;
        private readonly Color accent = Color.FromArgb(255, 71, 145, 255);
        private readonly Font sizeFont;
        private readonly Font hintFont;
        private Point dragOrigin;
        private Point dragCurrent;
        private Rectangle startRect;
        private Rectangle selection;
        private InteractionMode mode;
        private int resizeHandle = -1;
        private int hoverButton;
        private int pressedButton;
        private float uiScale = 1f;
        private RectangleF cancelButtonRect;
        private RectangleF confirmButtonRect;
        private RectangleF cancelHitRect;
        private RectangleF confirmHitRect;
        private RectangleF buttonClusterHitRect;
        private RectangleF topBarRect;
        private RectangleF topSizeTextRect;
        private RectangleF cornerLabelRect;
        private RectangleF shadowLabelRect;
        private RectangleF cornerValueRect;
        private RectangleF shadowValueRect;
        private RectangleF cornerSliderRect;
        private RectangleF shadowSliderRect;
        private RectangleF cornerSliderHitRect;
        private RectangleF shadowSliderHitRect;
        private float sliderKnobRadius;
        private float bottomBarHeight;
        private bool hasButtonLayout;
        private bool hasTopBarLayout;
        private int cornerValue;
        private int shadowValue;
        private int activeSlider;
        private string errorText;
        private IntPtr frozenMemDc = IntPtr.Zero;
        private IntPtr frozenMemBitmap = IntPtr.Zero;
        private IntPtr frozenOldBitmap = IntPtr.Zero;
        private IntPtr dimmedMemDc = IntPtr.Zero;
        private IntPtr dimmedMemBitmap = IntPtr.Zero;
        private IntPtr dimmedOldBitmap = IntPtr.Zero;

        internal Rectangle SelectedRect { get { return this.selection; } }
        internal CaptureResult Result { get; private set; }

        private bool HasSelection
        {
            get { return this.selection.Width >= MinSelectionSize && this.selection.Height >= MinSelectionSize; }
        }

        private bool ShowEditControls
        {
            get { return this.HasSelection && this.mode != InteractionMode.Creating; }
        }

        internal SelectionForm(Bitmap frozen, Rectangle virtualBounds)
        {
            this.frozen = frozen;
            this.virtualBounds = virtualBounds;
            this.selection = Rectangle.Empty;
            this.AutoScaleMode = AutoScaleMode.None;
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = virtualBounds;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.KeyPreview = true;
            this.BackColor = Color.Black;
            this.Text = "DSH Screenshot";
            this.Cursor = Cursors.Cross;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            this.sizeFont = CreatePreferredFont(
                new[] { "Segoe UI Semibold", "Segoe UI", "Microsoft YaHei UI" }, 10f, FontStyle.Regular);
            this.hintFont = CreateUiFont(10.5f, FontStyle.Regular);
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
            {
                this.uiScale = Math.Max(1f, graphics.DpiY / 96f);
            }
        }

        private static Font CreateUiFont(float size, FontStyle style)
        {
            foreach (string family in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" })
            {
                try { return new Font(family, size, style, GraphicsUnit.Point); }
                catch (ArgumentException) { }
            }
            return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Point);
        }

        private static Font CreatePreferredFont(string[] families, float size, FontStyle style)
        {
            foreach (string family in families)
            {
                try { return new Font(family, size, style, GraphicsUnit.Point); }
                catch (ArgumentException) { }
            }
            return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Point);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            this.Bounds = this.virtualBounds;
            using (Graphics graphics = this.CreateGraphics())
            {
                this.uiScale = Math.Max(1f, graphics.DpiY / 96f);
            }
            this.EnsureBlitBuffers();
            this.UpdateOverlayLayout();
        }

        private void EnsureBlitBuffers()
        {
            if (this.frozenMemDc != IntPtr.Zero && this.dimmedMemDc != IntPtr.Zero) return;
            int width = this.frozen.Width;
            int height = this.frozen.Height;
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                if (this.frozenMemDc == IntPtr.Zero)
                {
                    this.frozenMemDc = NativeMethods.CreateCompatibleDC(screenDc);
                    this.frozenMemBitmap = NativeMethods.CreateCompatibleBitmap(screenDc, width, height);
                    if (this.frozenMemDc == IntPtr.Zero || this.frozenMemBitmap == IntPtr.Zero)
                    {
                        throw new InvalidOperationException("A capture paint buffer could not be created.");
                    }
                    this.frozenOldBitmap = NativeMethods.SelectObject(this.frozenMemDc, this.frozenMemBitmap);
                }
                if (this.dimmedMemDc == IntPtr.Zero)
                {
                    this.dimmedMemDc = NativeMethods.CreateCompatibleDC(screenDc);
                    this.dimmedMemBitmap = NativeMethods.CreateCompatibleBitmap(screenDc, width, height);
                    if (this.dimmedMemDc == IntPtr.Zero || this.dimmedMemBitmap == IntPtr.Zero)
                    {
                        throw new InvalidOperationException("A capture dim buffer could not be created.");
                    }
                    this.dimmedOldBitmap = NativeMethods.SelectObject(this.dimmedMemDc, this.dimmedMemBitmap);
                }
            }
            finally
            {
                if (screenDc != IntPtr.Zero) NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }

            using (Graphics graphics = Graphics.FromHdc(this.frozenMemDc))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(this.frozen, new Rectangle(0, 0, width, height),
                    new Rectangle(0, 0, width, height), GraphicsUnit.Pixel);
            }
            using (Graphics graphics = Graphics.FromHdc(this.dimmedMemDc))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(this.frozen, new Rectangle(0, 0, width, height),
                    new Rectangle(0, 0, width, height), GraphicsUnit.Pixel);
                graphics.CompositingMode = CompositingMode.SourceOver;
                graphics.PixelOffsetMode = PixelOffsetMode.Default;
                using (SolidBrush dim = new SolidBrush(Color.FromArgb(120, 8, 12, 20)))
                {
                    graphics.FillRectangle(dim, 0, 0, width, height);
                }
            }
        }

        private void ReleaseBlitBuffers()
        {
            if (this.frozenMemDc != IntPtr.Zero)
            {
                if (this.frozenOldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(this.frozenMemDc, this.frozenOldBitmap);
                    this.frozenOldBitmap = IntPtr.Zero;
                }
                NativeMethods.DeleteDC(this.frozenMemDc);
                this.frozenMemDc = IntPtr.Zero;
            }
            if (this.frozenMemBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(this.frozenMemBitmap);
                this.frozenMemBitmap = IntPtr.Zero;
            }
            if (this.dimmedMemDc != IntPtr.Zero)
            {
                if (this.dimmedOldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(this.dimmedMemDc, this.dimmedOldBitmap);
                    this.dimmedOldBitmap = IntPtr.Zero;
                }
                NativeMethods.DeleteDC(this.dimmedMemDc);
                this.dimmedMemDc = IntPtr.Zero;
            }
            if (this.dimmedMemBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(this.dimmedMemBitmap);
                this.dimmedMemBitmap = IntPtr.Zero;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            this.Activate();
            this.BringToFront();
            NativeMethods.SetForegroundWindow(this.Handle);
            this.Focus();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED)
            {
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            this.ReleaseBlitBuffers();
            this.sizeFont.Dispose();
            this.hintFont.Dispose();
            base.OnFormClosed(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                CancelSelection();
                return true;
            }
            if ((keyData == Keys.Enter || keyData == Keys.Return) && this.ShowEditControls)
            {
                ConfirmSelection();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                CancelSelection();
                return;
            }
            if (e.KeyCode == Keys.Enter && this.ShowEditControls)
            {
                e.Handled = true;
                ConfirmSelection();
                return;
            }
            base.OnKeyDown(e);
        }

        private void CancelSelection()
        {
            this.Result = null;
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private Point ClampPoint(Point point)
        {
            int x = Math.Max(0, Math.Min(this.ClientSize.Width - 1, point.X));
            int y = Math.Max(0, Math.Min(this.ClientSize.Height - 1, point.Y));
            return new Point(x, y);
        }

        private Rectangle SelectionFromPoints(Point a, Point b)
        {
            int left = Math.Min(a.X, b.X);
            int top = Math.Min(a.Y, b.Y);
            int right = Math.Max(a.X, b.X);
            int bottom = Math.Max(a.Y, b.Y);
            return new Rectangle(left, top, right - left, bottom - top);
        }

        private Rectangle ResizeSelection(Rectangle original, int handle, Point point)
        {
            int left = original.Left;
            int top = original.Top;
            int right = original.Right;
            int bottom = original.Bottom;
            bool moveLeft = handle == 0 || handle == 6 || handle == 7;
            bool moveRight = handle == 2 || handle == 3 || handle == 4;
            bool moveTop = handle == 0 || handle == 1 || handle == 2;
            bool moveBottom = handle == 4 || handle == 5 || handle == 6;
            if (moveLeft) left = Math.Min(point.X, right - MinSelectionSize);
            if (moveRight) right = Math.Max(point.X, left + MinSelectionSize);
            if (moveTop) top = Math.Min(point.Y, bottom - MinSelectionSize);
            if (moveBottom) bottom = Math.Max(point.Y, top + MinSelectionSize);
            left = Math.Max(0, left);
            top = Math.Max(0, top);
            right = Math.Min(this.ClientSize.Width, right);
            bottom = Math.Min(this.ClientSize.Height, bottom);
            if (right - left < MinSelectionSize) right = Math.Min(this.ClientSize.Width, left + MinSelectionSize);
            if (bottom - top < MinSelectionSize) bottom = Math.Min(this.ClientSize.Height, top + MinSelectionSize);
            return new Rectangle(left, top, right - left, bottom - top);
        }

        private Rectangle MoveSelection(Rectangle original, int deltaX, int deltaY)
        {
            int maxX = Math.Max(0, this.ClientSize.Width - original.Width);
            int maxY = Math.Max(0, this.ClientSize.Height - original.Height);
            int x = Math.Max(0, Math.Min(maxX, original.X + deltaX));
            int y = Math.Max(0, Math.Min(maxY, original.Y + deltaY));
            return new Rectangle(x, y, original.Width, original.Height);
        }

        private Point[] HandleCenters(Rectangle rect)
        {
            int left = rect.Left;
            int top = rect.Top;
            int right = rect.Right;
            int bottom = rect.Bottom;
            int midX = (left + right) / 2;
            int midY = (top + bottom) / 2;
            return new[]
            {
                new Point(left, top),
                new Point(midX, top),
                new Point(right, top),
                new Point(right, midY),
                new Point(right, bottom),
                new Point(midX, bottom),
                new Point(left, bottom),
                new Point(left, midY)
            };
        }

        private int HitHandle(Point point)
        {
            if (!this.HasSelection) return -1;
            Point[] centers = this.HandleCenters(this.selection);
            float hitRadius = 11f * this.UiScaleForHit();
            // Check corners before edge midpoints so corners win near small selections.
            int[] order = { 0, 2, 4, 6, 1, 3, 5, 7 };
            foreach (int index in order)
            {
                Point center = centers[index];
                if (Math.Abs(point.X - center.X) <= hitRadius && Math.Abs(point.Y - center.Y) <= hitRadius)
                {
                    return index;
                }
            }
            return -1;
        }

        private float UiScaleForHit()
        {
            return this.uiScale > 0f ? this.uiScale : 1f;
        }

        private int HitButton(Point point)
        {
            if (!this.ShowEditControls || !this.hasButtonLayout) return 0;
            if (this.cancelHitRect.Contains(point.X, point.Y)) return 1;
            if (this.confirmHitRect.Contains(point.X, point.Y)) return 2;
            return 0;
        }

        private int HitSlider(Point point)
        {
            if (!this.ShowEditControls || !this.hasTopBarLayout) return 0;
            if (this.cornerSliderHitRect.Contains(point.X, point.Y)) return 1;
            if (this.shadowSliderHitRect.Contains(point.X, point.Y)) return 2;
            return 0;
        }

        private static RectangleF InflateRect(RectangleF rect, float padding)
        {
            return new RectangleF(rect.X - padding, rect.Y - padding, rect.Width + padding * 2f, rect.Height + padding * 2f);
        }

        private static Size MeasureStaticText(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, new Size(4000, 4000),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        private void UpdateOverlayLayout()
        {
            if (!this.HasSelection)
            {
                this.hasButtonLayout = false;
                this.hasTopBarLayout = false;
                this.cancelButtonRect = RectangleF.Empty;
                this.confirmButtonRect = RectangleF.Empty;
                this.cancelHitRect = RectangleF.Empty;
                this.confirmHitRect = RectangleF.Empty;
                this.buttonClusterHitRect = RectangleF.Empty;
                this.topBarRect = RectangleF.Empty;
                this.topSizeTextRect = RectangleF.Empty;
                this.cornerLabelRect = RectangleF.Empty;
                this.shadowLabelRect = RectangleF.Empty;
                this.cornerValueRect = RectangleF.Empty;
                this.shadowValueRect = RectangleF.Empty;
                this.cornerSliderRect = RectangleF.Empty;
                this.shadowSliderRect = RectangleF.Empty;
                this.cornerSliderHitRect = RectangleF.Empty;
                this.shadowSliderHitRect = RectangleF.Empty;
                return;
            }
            float scale = this.UiScaleForHit();
            float margin = 8f * scale;
            float width = this.ClientSize.Width;
            float height = this.ClientSize.Height;
            Rectangle rect = this.selection;

            // Top light bar: size + rounded-corner slider + shadow slider.
            string sizeText = rect.Width + " \u00d7 " + rect.Height;
            Size sizeMeasure = MeasureStaticText(sizeText, this.sizeFont);
            Size cornerLabelMeasure = MeasureStaticText("\u5706\u89d2", this.hintFont);
            Size shadowLabelMeasure = MeasureStaticText("\u9634\u5f71", this.hintFont);
            Size maxValueMeasure = MeasureStaticText("100", this.sizeFont);
            Size zeroValueMeasure = MeasureStaticText("0", this.sizeFont);
            float topPadX = 14f * scale;
            float sizeGap = 16f * scale;
            float labelGap = 8f * scale;
            float sliderWidth = 84f * scale;
            float knobRadius = 6f * scale;
            float valueGap = 7f * scale;
            float valueWidth = Math.Max(maxValueMeasure.Width, zeroValueMeasure.Width) + 2f * scale;
            float groupGap = 14f * scale;
            float topHeight = 34f * scale;
            float contentWidth = topPadX + sizeMeasure.Width + sizeGap
                + cornerLabelMeasure.Width + labelGap + sliderWidth + valueGap + valueWidth + groupGap
                + shadowLabelMeasure.Width + labelGap + sliderWidth + valueGap + valueWidth + topPadX;
            float topWidth = Math.Max((float)rect.Width, contentWidth);
            if (topWidth > width - margin * 2f) topWidth = width - margin * 2f;
            float topX = rect.Left;
            if (topX + topWidth > width - margin) topX = width - margin - topWidth;
            if (topX < margin) topX = margin;
            float topY = rect.Top - 4f * scale - topHeight;
            if (topY < margin)
            {
                topY = rect.Top + 6f * scale;
                if (topY + topHeight > height - margin) topY = height - margin - topHeight;
                if (topY < margin) topY = margin;
            }
            this.topBarRect = new RectangleF(topX, topY, topWidth, topHeight);
            float centerY = topY + topHeight / 2f;
            float cursor = topX + topPadX;
            this.topSizeTextRect = new RectangleF(cursor, topY, sizeMeasure.Width + 2f, topHeight);
            cursor += sizeMeasure.Width + sizeGap;
            this.cornerLabelRect = new RectangleF(cursor, topY, cornerLabelMeasure.Width + 2f, topHeight);
            cursor += cornerLabelMeasure.Width + labelGap;
            float sliderTravel = sliderWidth - 2f * knobRadius;
            this.cornerSliderRect = new RectangleF(cursor + knobRadius, centerY, sliderTravel, 0f);
            this.cornerSliderHitRect = new RectangleF(cursor - 2f * scale, centerY - 16f * scale,
                sliderWidth + 4f * scale, 32f * scale);
            cursor += sliderWidth + valueGap;
            this.cornerValueRect = new RectangleF(cursor, topY, valueWidth, topHeight);
            cursor += valueWidth + groupGap;
            this.shadowLabelRect = new RectangleF(cursor, topY, shadowLabelMeasure.Width + 2f, topHeight);
            cursor += shadowLabelMeasure.Width + labelGap;
            this.shadowSliderRect = new RectangleF(cursor + knobRadius, centerY, sliderTravel, 0f);
            this.shadowSliderHitRect = new RectangleF(cursor - 2f * scale, centerY - 16f * scale,
                sliderWidth + 4f * scale, 32f * scale);
            cursor += sliderWidth + valueGap;
            this.shadowValueRect = new RectangleF(cursor, topY, valueWidth, topHeight);
            this.sliderKnobRadius = knobRadius;
            this.hasTopBarLayout = true;

            // Bottom light bar: only red cancel X and green confirm tick, right-aligned.
            float iconSize = 28f * scale;
            float iconGap = 6f * scale;
            float bottomPadX = 4f * scale;
            float bottomHeight = 36f * scale;
            float bottomWidth = bottomPadX * 2f + iconSize * 2f + iconGap;
            float bottomX = rect.Right - bottomWidth;
            if (bottomX < margin) bottomX = margin;
            if (bottomX + bottomWidth > width - margin) bottomX = width - margin - bottomWidth;
            float bottomY = rect.Bottom + 8f * scale;
            if (this.hasTopBarLayout && bottomY < this.topBarRect.Bottom + 6f * scale
                && bottomX < this.topBarRect.Right + 4f * scale
                && bottomX + bottomWidth > this.topBarRect.Left - 4f * scale)
            {
                float pushedY = this.topBarRect.Bottom + 6f * scale;
                if (pushedY + bottomHeight <= height - margin) bottomY = pushedY;
            }
            if (bottomY + bottomHeight > height - margin)
            {
                bottomY = rect.Bottom - bottomHeight - 8f * scale;
            }
            if (bottomY < margin) bottomY = margin;
            if (bottomY + bottomHeight > height - margin) bottomY = height - margin - bottomHeight;
            float iconY = bottomY + (bottomHeight - iconSize) / 2f;
            this.cancelButtonRect = new RectangleF(bottomX + bottomPadX, iconY, iconSize, iconSize);
            this.confirmButtonRect = new RectangleF(this.cancelButtonRect.Right + iconGap, iconY, iconSize, iconSize);
            // Keep the two hit boxes clear of each other: the space between
            // them stays a true dead strip (absorbed below by the bar cluster).
            float hitPadding = 2f * scale;
            this.cancelHitRect = InflateRect(this.cancelButtonRect, hitPadding);
            this.confirmHitRect = InflateRect(this.confirmButtonRect, hitPadding);
            this.buttonClusterHitRect = InflateRect(
                new RectangleF(bottomX, bottomY, bottomWidth, bottomHeight), 2f * scale);
            this.bottomBarHeight = bottomHeight;
            this.hasButtonLayout = true;
        }

        private void SetSliderFromPoint(int slider, Point point)
        {
            RectangleF line = slider == 1 ? this.cornerSliderRect : this.shadowSliderRect;
            if (line.Width <= 0f) return;
            float ratio = (point.X - line.X) / line.Width;
            if (ratio < 0f) ratio = 0f;
            if (ratio > 1f) ratio = 1f;
            int value = (int)Math.Round(ratio * 100f, MidpointRounding.AwayFromZero);
            if (slider == 1)
            {
                if (this.cornerValue != value)
                {
                    this.cornerValue = value;
                    this.Invalidate();
                }
            }
            else if (this.shadowValue != value)
            {
                this.shadowValue = value;
                this.Invalidate();
            }
        }

        private Cursor CursorForHandle(int handle, Point point)
        {
            if (handle == 0 || handle == 4) return Cursors.SizeNWSE;
            if (handle == 2 || handle == 6) return Cursors.SizeNESW;
            if (handle == 1 || handle == 5) return Cursors.SizeNS;
            if (handle == 3 || handle == 7) return Cursors.SizeWE;
            if (this.HasSelection && this.selection.Contains(point)) return Cursors.SizeAll;
            return Cursors.Cross;
        }

        private void UpdateCursor(Point point)
        {
            if (this.mode == InteractionMode.Slider)
            {
                this.Cursor = Cursors.Hand;
                return;
            }
            if (this.HitSlider(point) != 0)
            {
                this.Cursor = Cursors.Hand;
                return;
            }
            if (this.hasTopBarLayout && this.topBarRect.Contains(point.X, point.Y))
            {
                this.Cursor = Cursors.Default;
                return;
            }
            int button = this.HitButton(point);
            if (button != 0)
            {
                this.Cursor = Cursors.Hand;
                return;
            }
            if (this.ShowEditControls && this.hasButtonLayout
                && this.buttonClusterHitRect.Contains(point.X, point.Y))
            {
                this.Cursor = Cursors.Default;
                return;
            }
            if (this.mode == InteractionMode.Resizing)
            {
                this.Cursor = this.CursorForHandle(this.resizeHandle, point);
                return;
            }
            if (this.mode == InteractionMode.Creating)
            {
                this.Cursor = Cursors.Cross;
                return;
            }
            if (this.mode == InteractionMode.Moving)
            {
                this.Cursor = Cursors.SizeAll;
                return;
            }
            int handle = this.HitHandle(point);
            if (handle >= 0)
            {
                this.Cursor = this.CursorForHandle(handle, point);
                return;
            }
            if (this.HasSelection && this.selection.Contains(point))
            {
                this.Cursor = Cursors.SizeAll;
                return;
            }
            this.Cursor = Cursors.Cross;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                CancelSelection();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Point point = this.ClampPoint(e.Location);
            this.errorText = null;
            if (this.ShowEditControls)
            {
                int slider = this.HitSlider(point);
                if (slider != 0)
                {
                    this.mode = InteractionMode.Slider;
                    this.activeSlider = slider;
                    this.pressedButton = 0;
                    this.hoverButton = 0;
                    this.Capture = true;
                    this.SetSliderFromPoint(slider, point);
                    this.UpdateCursor(point);
                    this.Invalidate();
                    return;
                }
                if (this.hasTopBarLayout && this.topBarRect.Contains(point.X, point.Y))
                {
                    this.pressedButton = 0;
                    this.hoverButton = 0;
                    return;
                }
                int button = this.HitButton(point);
                if (button != 0)
                {
                    this.pressedButton = button;
                    this.hoverButton = button;
                    this.Invalidate();
                    return;
                }
                if (this.hasButtonLayout && this.buttonClusterHitRect.Contains(point.X, point.Y))
                {
                    // A click in the gap between the tick and X is a harmless
                    // near-miss: keep the current selection instead of starting
                    // a fresh capture.
                    this.pressedButton = 0;
                    this.hoverButton = 0;
                    return;
                }
                int handle = this.HitHandle(point);
                if (handle >= 0)
                {
                    this.mode = InteractionMode.Resizing;
                    this.resizeHandle = handle;
                    this.dragOrigin = point;
                    this.startRect = this.selection;
                    this.Capture = true;
                    this.UpdateCursor(point);
                    this.UpdateOverlayLayout();
                    this.Invalidate();
                    return;
                }
                if (this.selection.Contains(point))
                {
                    this.mode = InteractionMode.Moving;
                    this.dragOrigin = point;
                    this.startRect = this.selection;
                    this.Capture = true;
                    this.UpdateCursor(point);
                    this.UpdateOverlayLayout();
                    this.Invalidate();
                    return;
                }
            }
            this.mode = InteractionMode.Creating;
            this.dragOrigin = point;
            this.dragCurrent = point;
            this.selection = Rectangle.Empty;
            this.hasButtonLayout = false;
            this.hasTopBarLayout = false;
            this.activeSlider = 0;
            this.pressedButton = 0;
            this.hoverButton = 0;
            this.Capture = true;
            this.UpdateCursor(point);
            this.Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point point = this.ClampPoint(e.Location);
            if (this.mode == InteractionMode.Creating)
            {
                this.dragCurrent = point;
                Rectangle next = this.SelectionFromPoints(this.dragOrigin, this.dragCurrent);
                if (next.Equals(this.selection)) return;
                this.selection = next;
                this.UpdateOverlayLayout();
                this.UpdateCursor(point);
                this.Invalidate();
                return;
            }
            if (this.mode == InteractionMode.Slider)
            {
                this.SetSliderFromPoint(this.activeSlider, point);
                return;
            }
            if (this.mode == InteractionMode.Resizing)
            {
                Rectangle next = this.ResizeSelection(this.startRect, this.resizeHandle, point);
                if (!next.Equals(this.selection))
                {
                    this.selection = next;
                    this.UpdateOverlayLayout();
                    this.UpdateCursor(point);
                    this.Invalidate();
                }
                return;
            }
            if (this.mode == InteractionMode.Moving)
            {
                Rectangle next = this.MoveSelection(this.startRect, point.X - this.dragOrigin.X, point.Y - this.dragOrigin.Y);
                if (!next.Equals(this.selection))
                {
                    this.selection = next;
                    this.UpdateOverlayLayout();
                    this.UpdateCursor(point);
                    this.Invalidate();
                }
                return;
            }
            int nextHover = this.HitButton(point);
            if (nextHover != this.hoverButton)
            {
                this.hoverButton = nextHover;
                this.Invalidate();
            }
            this.UpdateCursor(point);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            Point point = this.ClampPoint(e.Location);
            if (this.pressedButton != 0)
            {
                int button = this.pressedButton;
                this.pressedButton = 0;
                this.hoverButton = this.HitButton(point);
                if (button == 1 && this.cancelHitRect.Contains(point.X, point.Y))
                {
                    CancelSelection();
                    return;
                }
                if (button == 2 && this.confirmHitRect.Contains(point.X, point.Y))
                {
                    ConfirmSelection();
                    return;
                }
                this.Invalidate();
                return;
            }
            if (this.mode == InteractionMode.Slider)
            {
                this.Capture = false;
                this.mode = InteractionMode.None;
                this.activeSlider = 0;
                this.UpdateCursor(point);
                this.Invalidate();
                return;
            }
            if (this.mode == InteractionMode.Creating)
            {
                this.Capture = false;
                this.mode = InteractionMode.None;
                this.selection = this.SelectionFromPoints(this.dragOrigin, point);
                if (this.selection.Width < MinSelectionSize || this.selection.Height < MinSelectionSize)
                {
                    this.selection = Rectangle.Empty;
                }
                this.UpdateOverlayLayout();
                this.hoverButton = this.HitButton(point);
                this.UpdateCursor(point);
                this.Invalidate();
                return;
            }
            if (this.mode == InteractionMode.Resizing || this.mode == InteractionMode.Moving)
            {
                this.Capture = false;
                this.mode = InteractionMode.None;
                this.resizeHandle = -1;
                this.UpdateOverlayLayout();
                this.hoverButton = this.HitButton(point);
                this.UpdateCursor(point);
                this.Invalidate();
            }
        }

        private void ConfirmSelection()
        {
            if (!this.HasSelection) return;
            try
            {
                int outputWidth;
                int outputHeight;
                int payloadBytes;
                if (this.cornerValue == 0 && this.shadowValue == 0)
                {
                    using (Bitmap rendered = Program.RenderSelection(this.frozen, this.selection, 1800, out outputWidth, out outputHeight))
                    using (MemoryStream jpegStream = new MemoryStream())
                    {
                        Program.SaveJpeg(rendered, jpegStream, 82L);
                        byte[] jpegBytes = jpegStream.ToArray();
                        jpegStream.Position = 0;
                        using (Image decoded = Image.FromStream(jpegStream))
                        using (Bitmap clipBitmap = new Bitmap(decoded))
                        {
                            Program.CopyImageToClipboard(clipBitmap);
                        }
                        payloadBytes = jpegBytes.Length;
                    }
                }
                else
                {
                    using (Bitmap styledBitmap = Program.RenderStyledSelection(this.frozen, this.selection, 1800,
                        this.cornerValue, this.shadowValue, out outputWidth, out outputHeight))
                    using (MemoryStream pngStream = new MemoryStream())
                    {
                        styledBitmap.Save(pngStream, ImageFormat.Png);
                        byte[] pngBytes = pngStream.ToArray();
                        using (Bitmap fallback = new Bitmap(outputWidth, outputHeight, PixelFormat.Format24bppRgb))
                        {
                            using (Graphics graphics = Graphics.FromImage(fallback))
                            {
                                graphics.Clear(Color.White);
                                graphics.DrawImageUnscaled(styledBitmap, 0, 0);
                            }
                            Program.CopyImageToClipboardWithPng(fallback, pngBytes);
                        }
                        payloadBytes = pngBytes.Length;
                    }
                }
                CaptureResult result = new CaptureResult();
                result.Width = outputWidth;
                result.Height = outputHeight;
                result.SourceWidth = this.selection.Width;
                result.SourceHeight = this.selection.Height;
                result.Bytes = payloadBytes;
                this.Result = result;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch
            {
                this.errorText = "\u590d\u5236\u5931\u8d25\uff0c\u8bf7\u91cd\u8bd5";
                this.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            float paintScale = Math.Max(1f, graphics.DpiY / 96f);
            if (this.frozenMemDc == IntPtr.Zero || this.dimmedMemDc == IntPtr.Zero) this.EnsureBlitBuffers();
            Rectangle current = this.selection;
            int width = this.ClientSize.Width;
            int height = this.ClientSize.Height;
            bool styled = this.cornerValue > 0 || this.shadowValue > 0;
            // Blit the cached dimmed frame and the selected bright window straight
            // through GDI. This avoids redrawing a full-screen bitmap through GDI+
            // on every mouse move, which is what made the selection feel heavy.
            IntPtr hdc = graphics.GetHdc();
            try
            {
                NativeMethods.BitBlt(hdc, 0, 0, width, height, this.dimmedMemDc, 0, 0, 0x00CC0020);
                if (!styled && current.Width > 0 && current.Height > 0)
                {
                    NativeMethods.BitBlt(hdc, current.Left, current.Top, current.Width, current.Height,
                        this.frozenMemDc, current.Left, current.Top, 0x00CC0020);
                }
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (current.Width <= 0 || current.Height <= 0)
            {
                this.DrawHint(graphics);
                this.DrawErrorBanner(graphics, paintScale);
                return;
            }

            if (styled)
            {
                this.DrawStyledSelection(graphics, current, paintScale);
            }

            using (Pen darkBorder = new Pen(Color.FromArgb(160, 4, 10, 24), 3f))
            using (Pen accentBorder = new Pen(this.accent, 2f))
            {
                darkBorder.Alignment = PenAlignment.Inset;
                accentBorder.Alignment = PenAlignment.Inset;
                graphics.DrawRectangle(darkBorder, current);
                graphics.DrawRectangle(accentBorder, current);
            }

            if (this.hasTopBarLayout)
            {
                this.DrawTopBar(graphics, paintScale);
            }
            if (this.ShowEditControls)
            {
                this.DrawHandles(graphics, current, paintScale);
                if (this.hasButtonLayout)
                {
                    this.DrawBottomBar(graphics, paintScale);
                }
            }
            this.DrawErrorBanner(graphics, paintScale);
        }

        private void DrawStyledSelection(Graphics graphics, Rectangle rect, float scale)
        {
            float corner = Math.Max(0, Math.Min(100, this.cornerValue)) / 100f;
            float shadow = Math.Max(0, Math.Min(100, this.shadowValue)) / 100f;
            float radius = Math.Min(rect.Width, rect.Height) * 0.5f * corner;
            if (shadow > 0f)
            {
                int pad = (int)Math.Round(Math.Min(rect.Width, rect.Height) * 0.065f * shadow);
                if (pad < 6) pad = 6;
                int offsetY = (int)Math.Round(pad * 0.35f);
                if (offsetY < 2) offsetY = 2;
                const int maxLayers = 24;
                int layers = Math.Max(6, (int)Math.Round(maxLayers * shadow));
                int alphaPerLayer = Math.Max(1, (int)Math.Round(255f * 0.60f * shadow / layers));
                for (int index = layers - 1; index >= 0; index--)
                {
                    float expansion = pad * (index + 1) / (float)layers;
                    RectangleF shadowRect = new RectangleF(rect.X - expansion, rect.Y - expansion + offsetY,
                        rect.Width + 2f * expansion, rect.Height + 2f * expansion);
                    using (GraphicsPath shadowPath = CreateRoundedRect(shadowRect, radius + expansion))
                    using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(alphaPerLayer, 0, 0, 0)))
                    {
                        graphics.FillPath(shadowBrush, shadowPath);
                    }
                }
            }
            GraphicsState saved = graphics.Save();
            using (GraphicsPath cardPath = CreateRoundedRect(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), radius))
            {
                if (radius > 0.5f) graphics.SetClip(cardPath, CombineMode.Replace);
                else graphics.SetClip(rect);
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(this.frozen, new Rectangle(rect.X, rect.Y, rect.Width, rect.Height),
                    rect.X, rect.Y, rect.Width, rect.Height, GraphicsUnit.Pixel);
            }
            graphics.Restore(saved);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }

        private void DrawHandles(Graphics graphics, Rectangle rect, float scale)
        {
            float visualSize = 10f * scale;
            float half = visualSize / 2f;
            Point[] centers = this.HandleCenters(rect);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(65, 0, 0, 0)))
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen border = new Pen(this.accent, 1.8f * scale))
            {
                foreach (Point center in centers)
                {
                    RectangleF shadowRect = new RectangleF(center.X - half, center.Y - half + 1.5f * scale,
                        visualSize, visualSize);
                    RectangleF handle = new RectangleF(center.X - half, center.Y - half,
                        visualSize, visualSize);
                    graphics.FillEllipse(shadow, shadowRect);
                    graphics.FillEllipse(fill, handle);
                    graphics.DrawEllipse(border, handle);
                }
            }
        }

        private void DrawTopBar(Graphics graphics, float scale)
        {
            if (!this.hasTopBarLayout) return;
            DrawFloatingSurface(graphics, this.topBarRect, 10f * scale,
                Color.FromArgb(232, 247, 249, 252), Color.FromArgb(235, 226, 232, 240), scale);
            string sizeText = this.selection.Width + " \u00d7 " + this.selection.Height;
            DrawBarText(graphics, sizeText, this.sizeFont, this.topSizeTextRect, Color.FromArgb(255, 30, 41, 59));
            DrawBarText(graphics, "\u5706\u89d2", this.hintFont, this.cornerLabelRect, Color.FromArgb(255, 71, 85, 105));
            DrawBarText(graphics, "\u9634\u5f71", this.hintFont, this.shadowLabelRect, Color.FromArgb(255, 71, 85, 105));
            DrawBarText(graphics, this.cornerValue.ToString(), this.sizeFont, this.cornerValueRect, Color.FromArgb(255, 51, 65, 85));
            DrawBarText(graphics, this.shadowValue.ToString(), this.sizeFont, this.shadowValueRect, Color.FromArgb(255, 51, 65, 85));
            this.DrawSlider(graphics, this.cornerSliderRect, this.cornerValue, this.activeSlider == 1, scale);
            this.DrawSlider(graphics, this.shadowSliderRect, this.shadowValue, this.activeSlider == 2, scale);
        }

        private static void DrawBarText(Graphics graphics, string text, Font font, RectangleF bounds, Color color)
        {
            graphics.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(graphics, text, font, Rectangle.Round(bounds), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }

        private void DrawSlider(Graphics graphics, RectangleF lineRect, int value, bool active, float scale)
        {
            float startX = lineRect.X;
            float endX = lineRect.X + lineRect.Width;
            float y = lineRect.Y;
            float ratio = Math.Max(0f, Math.Min(100, value)) / 100f;
            float knobX = startX + lineRect.Width * ratio;
            using (Pen track = new Pen(Color.FromArgb(255, 203, 213, 225), 2f * scale))
            {
                track.StartCap = LineCap.Round;
                track.EndCap = LineCap.Round;
                graphics.DrawLine(track, startX, y, endX, y);
            }
            if (value > 0)
            {
                using (Pen fill = new Pen(Color.FromArgb(255, 91, 155, 243), 2f * scale))
                {
                    fill.StartCap = LineCap.Round;
                    fill.EndCap = LineCap.Round;
                    graphics.DrawLine(fill, startX, y, knobX, y);
                }
            }
            float radius = this.sliderKnobRadius;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(55, 15, 23, 42)))
            {
                graphics.FillEllipse(shadow, knobX - radius, y - radius + 1.3f * scale, radius * 2f, radius * 2f);
            }
            using (SolidBrush knobFill = new SolidBrush(Color.White))
            {
                graphics.FillEllipse(knobFill, knobX - radius, y - radius, radius * 2f, radius * 2f);
            }
            using (Pen knobBorder = new Pen(active ? Color.FromArgb(255, 71, 145, 255) : Color.FromArgb(255, 125, 151, 194),
                active ? 2f * scale : 1.6f * scale))
            {
                graphics.DrawEllipse(knobBorder, knobX - radius, y - radius, radius * 2f, radius * 2f);
            }
        }

        private void DrawBottomBar(Graphics graphics, float scale)
        {
            if (!this.hasButtonLayout) return;
            RectangleF bar = InflateRect(this.buttonClusterHitRect, -2f * scale);
            DrawFloatingSurface(graphics, bar, 10f * scale,
                Color.FromArgb(240, 248, 250, 252), Color.FromArgb(235, 226, 232, 240), scale);
            this.DrawToolIconButton(graphics, this.cancelButtonRect, 1, scale);
            this.DrawToolIconButton(graphics, this.confirmButtonRect, 2, scale);
        }

        private void DrawToolIconButton(Graphics graphics, RectangleF bounds, int buttonId, float scale)
        {
            bool hovered = this.hoverButton == buttonId;
            bool pressed = this.pressedButton == buttonId && hovered;
            if (hovered || pressed)
            {
                using (GraphicsPath path = CreateRoundedRect(bounds, 7f * scale))
                using (SolidBrush hoverFill = new SolidBrush(pressed
                    ? Color.FromArgb(34, 15, 23, 42) : Color.FromArgb(20, 15, 23, 42)))
                {
                    graphics.FillPath(hoverFill, path);
                }
            }
            float centerX = bounds.X + bounds.Width / 2f;
            float centerY = bounds.Y + bounds.Height / 2f;
            Color iconColor = buttonId == 2
                ? Color.FromArgb(255, 52, 168, 83) : Color.FromArgb(255, 229, 72, 77);
            using (Pen iconPen = new Pen(iconColor, 2.2f * scale))
            {
                iconPen.StartCap = LineCap.Round;
                iconPen.EndCap = LineCap.Round;
                iconPen.LineJoin = LineJoin.Round;
                if (buttonId == 2)
                {
                    PointF[] check =
                    {
                        new PointF(centerX - 5.4f * scale, centerY + 0.2f * scale),
                        new PointF(centerX - 1.6f * scale, centerY + 4.0f * scale),
                        new PointF(centerX + 5.8f * scale, centerY - 4.2f * scale)
                    };
                    graphics.DrawLines(iconPen, check);
                }
                else
                {
                    float arm = 4.6f * scale;
                    graphics.DrawLine(iconPen, centerX - arm, centerY - arm, centerX + arm, centerY + arm);
                    graphics.DrawLine(iconPen, centerX + arm, centerY - arm, centerX - arm, centerY + arm);
                }
            }
        }

        private void DrawHint(Graphics graphics)
        {
            float scale = Math.Max(1f, graphics.DpiY / 96f);
            string text = "\u62d6\u52a8\u9f20\u6807\u6846\u9009\u622a\u56fe  \u00b7  Esc / \u53f3\u952e\u53d6\u6d88";
            Size measured = MeasurePillText(graphics, text, this.hintFont);
            float padX = 18f * scale;
            float width = measured.Width + padX * 2f;
            float height = Math.Max(measured.Height + 14f * scale, 36f * scale);
            float x = (this.ClientSize.Width - width) / 2f;
            float y = 26f * scale;
            RectangleF hint = new RectangleF(x, y, width, height);
            DrawFloatingSurface(graphics, hint, height / 2f,
                Color.FromArgb(234, 247, 249, 252), Color.FromArgb(235, 226, 232, 240), scale);
            graphics.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(graphics, text, this.hintFont, Rectangle.Round(hint),
                Color.FromArgb(255, 51, 65, 85),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }

        private void DrawErrorBanner(Graphics graphics, float scale)
        {
            if (string.IsNullOrEmpty(this.errorText)) return;
            Size measured = MeasurePillText(graphics, this.errorText, this.hintFont);
            float padX = 18f * scale;
            float width = measured.Width + padX * 2f;
            float x = (this.ClientSize.Width - width) / 2f;
            float y = 26f * scale;
            float height = Math.Max(measured.Height + 14f * scale, 36f * scale);
            RectangleF banner = new RectangleF(x, y, width, height);
            DrawFloatingSurface(graphics, banner, height / 2f,
                Color.FromArgb(245, 254, 226, 226), Color.FromArgb(235, 248, 113, 113), scale);
            graphics.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(graphics, this.errorText, this.hintFont, Rectangle.Round(banner),
                Color.FromArgb(255, 153, 27, 27),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }

        private static void DrawFloatingSurface(Graphics graphics, RectangleF bounds, float radius,
            Color fill, Color borderColor, float scale)
        {
            RectangleF shadow = new RectangleF(bounds.X, bounds.Y + 2f * scale, bounds.Width, bounds.Height);
            using (GraphicsPath shadowPath = CreateRoundedRect(shadow, radius))
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(62, 0, 0, 0)))
            {
                graphics.FillPath(shadowBrush, shadowPath);
            }
            using (GraphicsPath path = CreateRoundedRect(bounds, radius))
            {
                using (SolidBrush background = new SolidBrush(fill))
                {
                    graphics.FillPath(background, path);
                }
                using (Pen border = new Pen(borderColor, 1f))
                {
                    graphics.DrawPath(border, path);
                }
            }
        }

        private static Size MeasurePillText(Graphics graphics, string text, Font font)
        {
            return TextRenderer.MeasureText(graphics, text, font, new Size(4000, 4000),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        private static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            GraphicsPath path = new GraphicsPath();
            if (diameter <= 0f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
