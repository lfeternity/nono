using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace NoNoStandalone
{
    // Native OCR libraries and their allocators stay loaded until process exit.
    // Run one request at a time outside the resident desktop process.
    internal static class OcrWorker
    {
        public const string ScreenMode = "--ocr-worker-screen";
        public const string ClipboardMode = "--ocr-worker-clipboard";
        private const string ResultPrefix = "NONO_OCR_RESULT:";
        private static readonly SemaphoreSlim Slot = new SemaphoreSlim(1);
        private static readonly CancellationTokenSource Shutdown = new CancellationTokenSource();
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static List<ScreenTextBlock> RecognizeScreen(Bitmap image, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using (MemoryStream encoded = new MemoryStream())
            {
                image.Save(encoded, ImageFormat.Png);
                return Run<ScreenBlock[]>(ScreenMode, encoded.GetBuffer(), (int)encoded.Length, token)
                    .Select(block => block.ToScreenBlock()).ToList();
            }
        }

        public static ClipboardOcrResult RecognizeClipboard(string path)
        {
            try
            {
                byte[] input = Utf8.GetBytes(path);
                return Run<ClipboardOcrResult>(ClipboardMode, input, input.Length, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                return new ClipboardOcrResult { Error = "OCR 服务已经停止。" };
            }
            catch (Exception ex)
            {
                ProgramLog.Write("Clipboard OCR worker", ex);
                return new ClipboardOcrResult { Error = "图片文字识别进程未返回结果。" };
            }
        }

        public static void Stop()
        {
            Shutdown.Cancel();
            if (Slot.Wait(1500)) Slot.Release();
        }

        private static T Run<T>(string mode, byte[] input, int length, CancellationToken token)
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(token, Shutdown.Token))
            {
                Slot.Wait(linked.Token);
                try
                {
                    linked.Token.ThrowIfCancellationRequested();
                    var start = new ProcessStartInfo(Application.ExecutablePath, mode)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Utf8,
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                    };
                    using (Process worker = Process.Start(start))
                    {
                        if (worker == null) throw new InvalidOperationException("OCR 进程未启动。");
                        Task<string> output = worker.StandardOutput.ReadToEndAsync();
                        Task<string> error = worker.StandardError.ReadToEndAsync();
                        Task send = Task.Run(async delegate
                        {
                            using (Stream pipe = worker.StandardInput.BaseStream)
                            {
                                await pipe.WriteAsync(input, 0, length).ConfigureAwait(false);
                            }
                        });
                        try
                        {
                            Stopwatch elapsed = Stopwatch.StartNew();
                            while (!worker.WaitForExit(50))
                            {
                                linked.Token.ThrowIfCancellationRequested();
                                if (elapsed.Elapsed > TimeSpan.FromMinutes(3))
                                    throw new TimeoutException("本地 OCR 进程响应超时。");
                            }

                            linked.Token.ThrowIfCancellationRequested();
                            if (worker.ExitCode != 0)
                                throw new InvalidOperationException("本地 OCR 进程退出代码：" + worker.ExitCode);

                            send.GetAwaiter().GetResult();
                            string result = output.GetAwaiter().GetResult().Split('\n')
                                .LastOrDefault(line => line.StartsWith(ResultPrefix, StringComparison.Ordinal));
                            if (result == null) throw new InvalidOperationException("本地 OCR 进程未返回结果。");
                            return Serializer().Deserialize<T>(result.Substring(ResultPrefix.Length));
                        }
                        finally
                        {
                            if (!worker.HasExited)
                            {
                                try
                                {
                                    worker.Kill();
                                    worker.WaitForExit(1000);
                                }
                                catch (InvalidOperationException) { }
                            }
                            // On cancellation the pending pipe I/O may fail as the child exits.
                            ObserveFault(send);
                            ObserveFault(output);
                            ObserveFault(error);
                        }
                    }
                }
                finally
                {
                    Slot.Release();
                }
            }
        }

        private static void ObserveFault(Task task)
        {
            task.ContinueWith(completed => GC.KeepAlive(completed.Exception),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public static int RunChild(string mode)
        {
            try
            {
                object result;
                using (Stream input = Console.OpenStandardInput())
                {
                    if (mode == ScreenMode)
                    {
                        using (MemoryStream encoded = new MemoryStream())
                        {
                            input.CopyTo(encoded);
                            encoded.Position = 0;
                            using (Bitmap image = new Bitmap(encoded))
                            using (PaddleScreenOcrEngine engine = new PaddleScreenOcrEngine())
                            {
                                result = engine.Recognize(image, CancellationToken.None)
                                    .Select(ScreenBlock.FromScreenBlock).ToArray();
                            }
                        }
                    }
                    else
                    {
                        using (StreamReader reader = new StreamReader(input, Utf8))
                        {
                            result = ClipboardImageOcrService.RecognizeFile(reader.ReadToEnd());
                        }
                    }
                }

                using (StreamWriter writer = new StreamWriter(Console.OpenStandardOutput(), Utf8))
                {
                    writer.WriteLine();
                    writer.WriteLine(ResultPrefix + Serializer().Serialize(result));
                }
                return 0;
            }
            catch (Exception ex)
            {
                ProgramLog.Write("OCR worker", ex);
                return 13;
            }
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        }

        private sealed class ScreenBlock
        {
            public string Id;
            public string Text;
            public string Source;
            public float Confidence;
            public int[] Bounds;
            public float[][] Polygon;

            public static ScreenBlock FromScreenBlock(ScreenTextBlock block)
            {
                Rectangle bounds = block.Bounds;
                return new ScreenBlock
                {
                    Id = block.Id,
                    Text = block.Text,
                    Source = block.Source,
                    Confidence = block.Confidence,
                    Bounds = new[] { bounds.X, bounds.Y, bounds.Width, bounds.Height },
                    Polygon = (block.Polygon ?? new PointF[0]).Select(p => new[] { p.X, p.Y }).ToArray()
                };
            }

            public ScreenTextBlock ToScreenBlock()
            {
                return new ScreenTextBlock
                {
                    Id = Id,
                    Text = Text,
                    Source = Source,
                    Confidence = Confidence,
                    Bounds = new Rectangle(Bounds[0], Bounds[1], Bounds[2], Bounds[3]),
                    Polygon = Polygon.Select(p => new PointF(p[0], p[1])).ToArray()
                };
            }
        }

        public static int SelfTest()
        {
            string report = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NoNo-OcrWorker.selftest.log");
            string path = Path.Combine(Path.GetTempPath(), "nono-ocr-worker-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (Bitmap sample = new Bitmap(680, 100))
                using (Graphics graphics = Graphics.FromImage(sample))
                using (Font font = new Font("Segoe UI", 38F))
                {
                    graphics.Clear(Color.White);
                    graphics.DrawString("NoNo OCR Test", font, Brushes.Black, 12F, 12F);
                    sample.Save(path, ImageFormat.Png);
                    List<ScreenTextBlock> screen = RecognizeScreen(sample, CancellationToken.None);
                    ClipboardOcrResult clipboard = RecognizeClipboard(path);
                    bool screenOk = screen.Any(block => block.Text.IndexOf("OCR", StringComparison.OrdinalIgnoreCase) >= 0
                        && block.Bounds.Width > 0 && block.Polygon.Length >= 4);
                    bool clipboardOk = clipboard.Success
                        && clipboard.Text.IndexOf("OCR", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool nativeLoaded = false;
                    using (Process parent = Process.GetCurrentProcess())
                    {
                        foreach (ProcessModule module in parent.Modules)
                        {
                            if (module.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase)
                                || module.ModuleName.Equals("OpenCvSharpExtern.dll", StringComparison.OrdinalIgnoreCase))
                                nativeLoaded = true;
                        }
                    }
                    using (var cancelled = new CancellationTokenSource())
                    {
                        cancelled.Cancel();
                        bool cancellationObserved = false;
                        try { RecognizeScreen(sample, cancelled.Token); }
                        catch (OperationCanceledException) { cancellationObserved = true; }
                        File.WriteAllText(report, "Screen text and geometry: " + screenOk
                            + "\r\nClipboard text: " + clipboardOk
                            + "\r\nParent native OCR loaded: " + nativeLoaded
                            + "\r\nCancellation: " + cancellationObserved + "\r\n", Utf8);
                        return screenOk && clipboardOk && !nativeLoaded && cancellationObserved ? 0 : 13;
                    }
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(report, ex.ToString(), Utf8);
                return 13;
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
