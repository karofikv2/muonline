using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using Android.Util;
using Android.Views;
using Client.Data.Texture;
using Client.Main;
using Client.Main.Content;
using Client.Main.Controls.UI;
using System;
using System.IO;
using AndroidGameActivity = Microsoft.Xna.Framework.AndroidGameActivity;

namespace MuAndroid
{
    [Activity(
        Label = "@string/app_name",
        MainLauncher = true,
        Icon = "@mipmap/ic_launcher",
        AlwaysRetainTaskState = true,
        LaunchMode = LaunchMode.SingleInstance,
        ScreenOrientation = ScreenOrientation.Landscape,
        // Every change that is not listed here makes Android recreate the activity, which ends the running game:
        // folding, unfolding and rotating a foldable also change the layout, the smallest width and the density.
        ConfigurationChanges =
            ConfigChanges.Orientation |
            ConfigChanges.Keyboard |
            ConfigChanges.KeyboardHidden |
            ConfigChanges.Navigation |
            ConfigChanges.Touchscreen |
            ConfigChanges.ScreenSize |
            ConfigChanges.SmallestScreenSize |
            ConfigChanges.ScreenLayout |
            ConfigChanges.Density |
            ConfigChanges.FontScale |
            ConfigChanges.LayoutDirection |
            ConfigChanges.Locale |
            ConfigChanges.UiMode)]
    public class MainActivity : AndroidGameActivity
    {
        private Client.Main.MuGame _game;
        private View _view;

        /// <summary>
        /// Gets the current MainActivity instance.
        /// </summary>
        public static MainActivity Instance { get; private set; }

        /// <summary>
        /// Actual screen width in pixels (set before game creation).
        /// </summary>
        public static int ScreenWidth { get; private set; }

        /// <summary>
        /// Actual screen height in pixels (set before game creation).
        /// </summary>
        public static int ScreenHeight { get; private set; }

        const int RequestWrite = 101;

        private void RequestLegacyWritePermission()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.M &&
                Build.VERSION.SdkInt <= BuildVersionCodes.P &&
                CheckSelfPermission(Manifest.Permission.WriteExternalStorage)
                    != Permission.Granted)
            {
                RequestPermissions(
                    new[] { Manifest.Permission.WriteExternalStorage },
                    RequestWrite);
            }
        }

        /// <summary>
        /// Gets the real screen size, accounting for navigation bars, notches, etc.
        /// </summary>
        private void DetermineScreenSize()
        {
            try
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.R) // Android 11+
                {
                    var windowMetrics = WindowManager.CurrentWindowMetrics;
                    var bounds = windowMetrics.Bounds;
                    ScreenWidth = bounds.Width();
                    ScreenHeight = bounds.Height();
                }
                else
                {
                    var displayMetrics = new DisplayMetrics();

                    // Try to get real metrics (includes nav bar, status bar areas)
                    if (Build.VERSION.SdkInt >= BuildVersionCodes.JellyBeanMr1)
                    {
                        WindowManager.DefaultDisplay.GetRealMetrics(displayMetrics);
                    }
                    else
                    {
                        WindowManager.DefaultDisplay.GetMetrics(displayMetrics);
                    }

                    ScreenWidth = displayMetrics.WidthPixels;
                    ScreenHeight = displayMetrics.HeightPixels;
                }

                // Ensure landscape orientation (width > height)
                if (ScreenHeight > ScreenWidth)
                {
                    (ScreenWidth, ScreenHeight) = (ScreenHeight, ScreenWidth);
                }

                Android.Util.Log.Info("MuAndroid", $"Screen size determined: {ScreenWidth}x{ScreenHeight}");
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("MuAndroid", $"Failed to determine screen size: {ex.Message}");
                // Fallback
                ScreenWidth = 1920;
                ScreenHeight = 1080;
            }
        }

        private static string EnsureAndroidConfig()
        {
            var ctx = Application.Context!;
            var dst = Path.Combine(ctx.FilesDir!.AbsolutePath, "appsettings.json");

            if (!File.Exists(dst))
            {
                try
                {
                    using var src = ctx.Assets!.Open("appsettings.json");
                    using var trg = File.Create(dst);
                    src.CopyTo(trg);
                }
                catch (Exception copyEx)
                {
                    Android.Util.Log.Error("MuGame", "Cannot copy appsettings.json: " + copyEx);
                }
            }
            return dst;
        }

        private static string SaveCrashLog(string text)
        {
            var ctx = Application.Context!;
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var name = $"MuAndroid_crash_{stamp}.txt";
            var dirPath = Android.OS.Environment
                            .GetExternalStoragePublicDirectory(
                                Android.OS.Environment.DirectoryDownloads)
                            .AbsolutePath;
            var filePath = Path.Combine(dirPath, name);

            try
            {
                Directory.CreateDirectory(dirPath);
                File.AppendAllText(filePath, text + System.Environment.NewLine);
                return filePath;
            }
            catch
            {
                if (!OperatingSystem.IsAndroidVersionAtLeast(29))
                {
                    return "FAILED";
                }

                var values = new ContentValues();
                values.Put(MediaStore.IMediaColumns.DisplayName, name);
                values.Put(MediaStore.IMediaColumns.MimeType, "text/plain");
                values.Put(MediaStore.IMediaColumns.RelativePath,
                           Android.OS.Environment.DirectoryDownloads);

                var uri = ctx.ContentResolver!
                               .Insert(MediaStore.Downloads.ExternalContentUri, values);

                if (uri == null)
                {
                    return "FAILED";
                }

                using var stream = ctx.ContentResolver.OpenOutputStream(uri)!;
                using var sw = new StreamWriter(stream);
                sw.Write(text);

                return $"/storage/emulated/0/Download/{name}";
            }
        }

        /// <summary>
        /// Leaves the current loading step with the system, which hands it back with the exit record. A native crash
        /// or a low-memory kill never reaches the managed crash handler.
        /// </summary>
        private void ReportLoadStage(string stage)
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(30))
                return;

            Android.Util.Log.Info("MuLoad", stage);
            try
            {
                byte[] state = System.Text.Encoding.UTF8.GetBytes(stage);
                if (state.Length > 128)
                    Array.Resize(ref state, 128);
                (GetSystemService(ActivityService) as ActivityManager)?.SetProcessStateSummary(state);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("MuAndroid", $"Load stage not recorded: {ex.Message}");
            }
        }

        /// <summary>How the last runs of the game ended, according to Android.</summary>
        private string DescribePreviousExits()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(30))
                return string.Empty;

            var text = new System.Text.StringBuilder("=== Previous exits ===\n");
            try
            {
                var manager = GetSystemService(ActivityService) as ActivityManager;
                var exits = manager?.GetHistoricalProcessExitReasons(PackageName, 0, 4);
                if (exits == null)
                    return string.Empty;

                int crashedPid = 0;
                foreach (var exit in exits)
                {
                    // An exit with a failure code is how the .NET runtime ends the process after a native crash.
                    if (crashedPid == 0 && ((int)exit.Reason is 4 or 5 or 6 || ((int)exit.Reason == 1 && exit.Status != 0)))
                        crashedPid = exit.Pid;

                    var time = DateTimeOffset.FromUnixTimeMilliseconds(exit.Timestamp).ToLocalTime();
                    byte[] state = exit.GetProcessStateSummary();
                    text.Append($"{time:yyyy-MM-dd HH:mm:ss} reason={exit.Reason} status={exit.Status} pss={exit.Pss / 1024}MB rss={exit.Rss / 1024}MB\n")
                        .Append($"  description: {exit.Description}\n")
                        .Append($"  load stage: {(state == null ? "-" : System.Text.Encoding.UTF8.GetString(state))}\n")
                        .Append(ReadExitTrace(exit));
                }

                if (crashedPid != 0)
                    text.Append($"=== System log of the crashed run (pid {crashedPid}) ===\n").Append(ReadSystemLog(crashedPid));
            }
            catch (Exception ex)
            {
                text.Append($"Not available: {ex.Message}\n");
            }

            return text.ToString();
        }

        /// <summary>
        /// The last lines the crashed process left in the Android log, which an app may read for its own processes.
        /// The .NET runtime writes the native and managed stack of a crash there.
        /// </summary>
        private static string ReadSystemLog(int pid)
        {
            const int maxLines = 700;
            try
            {
                using var process = Java.Lang.Runtime.GetRuntime()!.Exec(new[] { "logcat", "-d", "-v", "threadtime", "-t", "20000" });
                using var reader = new StreamReader(process!.InputStream!);
                var lines = new System.Collections.Generic.Queue<string>();
                string wanted = pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
                while (reader.ReadLine() is { } line)
                {
                    // threadtime: date time pid tid level tag: message
                    string[] parts = line.Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 4 || parts[2] != wanted)
                        continue;

                    lines.Enqueue(line);
                    if (lines.Count > maxLines)
                        lines.Dequeue();
                }

                return lines.Count == 0 ? "(nothing left)\n" : string.Join('\n', lines) + "\n";
            }
            catch (Exception ex)
            {
                return $"not readable: {ex.Message}\n";
            }
        }

        /// <summary>Readable parts of the trace Android keeps for a crash (a native one is stored in a binary format).</summary>
        [System.Runtime.Versioning.SupportedOSPlatform("android30.0")]
        private static string ReadExitTrace(ApplicationExitInfo exit)
        {
            const int maxLength = 12000;
            try
            {
                using var stream = exit.TraceInputStream;
                if (stream == null)
                    return string.Empty;

                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                var text = new System.Text.StringBuilder();
                var word = new System.Text.StringBuilder();
                foreach (byte b in memory.ToArray())
                {
                    if (b >= 32 && b < 127)
                    {
                        word.Append((char)b);
                        continue;
                    }

                    if (word.Length >= 5)
                        text.Append("    ").Append(word).Append('\n');
                    word.Clear();
                    if (text.Length > maxLength)
                        break;
                }

                return text.ToString();
            }
            catch (Exception ex)
            {
                return $"  trace not readable: {ex.Message}\n";
            }
        }

        private void ApplyAndroidDefaults()
        {
            Constants.DRAW_GRASS = false;
            Constants.ENABLE_DYNAMIC_LIGHTS = false;
            Constants.ENABLE_DYNAMIC_LIGHTING_SHADER = true;
            Constants.ENABLE_TERRAIN_GPU_LIGHTING = false;
            Constants.OPTIMIZE_FOR_INTEGRATED_GPU = true;
            Constants.ENABLE_LOW_QUALITY_IN_LOGIN_SCENE = true;
            Constants.ENABLE_ITEM_MATERIAL_SHADER = true;
            Constants.ENABLE_MONSTER_MATERIAL_SHADER = true;
            Constants.ENABLE_WEAPON_TRAIL = false;
            Constants.HIGH_QUALITY_TEXTURES = false;
            Constants.RENDER_SCALE = 0.75f;
            Constants.DYNAMIC_LIGHT_UPDATE_FPS = 30;
            Constants.FOV_SCALE = 0.8f;
        }

        protected override void OnCreate(Bundle bundle)
        {
            base.OnCreate(bundle);
            MuGame.PlatformLoggerProvider = new AndroidLogcatLoggerProvider();
            Constants.SETTINGS_PATH = EnsureAndroidConfig();
            TextFieldControl.ControlType = typeof(AndroidTextFieldControl);

            ApplyAndroidDefaults();
            Instance = this;
            AndroidKeyboard.Activity = this;

            TextureLoader.Instance.CustomDecompressFunction = (textureInfo) =>
            {
                byte[] decompressedData = null;

                if (textureInfo.Format == TextureSurfaceFormat.Dxt1)
                    decompressedData = DxtDecoder.DecompressDXT1(textureInfo.Data, textureInfo.Width, textureInfo.Height);
                else if (textureInfo.Format == TextureSurfaceFormat.Dxt3)
                    decompressedData = DxtDecoder.DecompressDXT3(textureInfo.Data, textureInfo.Width, textureInfo.Height);
                else if (textureInfo.Format == TextureSurfaceFormat.Dxt5)
                    decompressedData = DxtDecoder.DecompressDXT5(textureInfo.Data, textureInfo.Width, textureInfo.Height);
                else
                    throw new NotSupportedException("Unsupported DXT format for decompression.");

                return decompressedData;
            };

            // Set window flags that don't require InsetsController
            Window.AddFlags(WindowManagerFlags.KeepScreenOn);
            Window.AddFlags(WindowManagerFlags.Fullscreen);
            RequestLegacyWritePermission();

            // IMPORTANT: Determine screen size BEFORE creating the game
            DetermineScreenSize();

            // Global crash handler
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                var exception = (Exception)e.ExceptionObject;
                var msg = $"=== UNHANDLED EXCEPTION ===\n" +
                         $"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                         $"Message: {exception.Message}\n" +
                         $"Type: {exception.GetType().FullName}\n" +
                         $"Load stage: {Client.Main.MuGame.LoadStage}\n" +
                         $"Stack Trace:\n{exception.StackTrace}\n";

                if (exception.InnerException != null)
                {
                    msg += $"\nInner Exception:\n{exception.InnerException}\n";
                }

                var path = SaveCrashLog(msg);
                Android.Util.Log.Error("MuAndroidCrash", $"CRASH! Saved to: {path}\n{msg}");
            };

            try
            {
                var startMsg = $"=== MuAndroid Starting ===\n" +
                              $"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                              $"Game Version: {PackageManager?.GetPackageInfo(PackageName!, (PackageInfoFlags)0)?.VersionName}\n" +
                              $"Android Version: {Build.VERSION.SdkInt}\n" +
                              $"Device: {Build.Manufacturer} {Build.Model}\n" +
                              $"Screen: {ScreenWidth}x{ScreenHeight}\n";
                SaveCrashLog(startMsg + DescribePreviousExits());
                Client.Main.MuGame.LoadStageChanged = ReportLoadStage;
                Client.Main.MuGame.LoadTrace = text => Android.Util.Log.Info("MuLoad", text);

                _game = new Client.Main.MuGame();

                if (!Directory.Exists(Client.Main.Constants.DataPath))
                    Directory.CreateDirectory(Client.Main.Constants.DataPath);

                _view = (View)_game.Services.GetService(typeof(View));
                SetContentView(_view);

                // IMPORTANT: Configure immersive mode AFTER SetContentView
                // This ensures the DecorView is fully initialized
                HideSystemUI();

                _game.Run();

                // Not while playing: only on the server, login and character screens.
                AppUpdater.Start(
                    this,
                    () => Client.Main.MuGame.AppSettings?.ConnectServerHost,
                    () => Client.Main.MuGame.Instance?.ActiveScene is Client.Main.Scenes.ServerConfigScene or Client.Main.Scenes.LoginScene or Client.Main.Scenes.SelectCharacterScene);
            }
            catch (Exception ex)
            {
                var msg = $"=== STARTUP EXCEPTION ===\n" +
                         $"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                         $"Exception during startup:\n{ex}\n";
                var path = SaveCrashLog(msg);
                Android.Util.Log.Error("MuAndroidCrash", $"Startup failed! Saved to: {path}\n{msg}");
                throw;
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            // The game keeps its services in static fields, which are disposed with it. Android may keep the process
            // and create the next activity in it, where the game cannot start again: end the process instead.
            Process.KillProcess(Process.MyPid());
        }

        /// <summary>
        /// Configures immersive fullscreen mode. Must be called after SetContentView.
        /// </summary>
        private void HideSystemUI()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                Window.SetDecorFitsSystemWindows(false);

                // Try to get controller from view first, then window
                var controller = _view?.WindowInsetsController ?? Window.InsetsController;

                if (controller != null)
                {
                    controller.Hide(WindowInsets.Type.SystemBars());
                    controller.SystemBarsBehavior =
                        (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
                }
            }
            else
            {
#pragma warning disable CS0618 // Obsolete for newer Android versions
                Window.DecorView.SystemUiVisibility = (StatusBarVisibility)(
                    SystemUiFlags.ImmersiveSticky |
                    SystemUiFlags.Fullscreen |
                    SystemUiFlags.HideNavigation |
                    SystemUiFlags.LayoutStable |
                    SystemUiFlags.LayoutHideNavigation |
                    SystemUiFlags.LayoutFullscreen);
#pragma warning restore CS0618
            }
        }

        public override void OnRequestPermissionsResult(int req, string[] p, Permission[] res)
            => base.OnRequestPermissionsResult(req, p, res);

        /// <summary>
        /// Intercept key events from soft keyboard and forward to AndroidKeyboard.
        /// </summary>
        public override bool OnKeyDown(Keycode keyCode, KeyEvent e)
        {
            // Convert Android Keycode to character
            char character = GetCharacterFromKeyEvent(keyCode, e);

            // Convert Android Keycode to MonoGame Keys
            var mgKey = ConvertToMonoGameKeys(keyCode);

            // Debug logging
            Android.Util.Log.Debug("MainActivity", $"OnKeyDown: keyCode={keyCode}, char='{character}' (0x{(int)character:X2}), mgKey={mgKey}");

            // Raise event for TextFieldControl
            AndroidKeyboard.RaiseTextInput(character, mgKey);

            // Let the base handle system keys (back, home, etc.)
            return base.OnKeyDown(keyCode, e);
        }

        private static char GetCharacterFromKeyEvent(Keycode keyCode, KeyEvent e)
        {
            // Handle special keys first (they don't return valid unicode chars)
            switch (keyCode)
            {
                case Keycode.Del:
                    return '\b';        // Backspace (ASCII 8)
                case Keycode.Enter:
                    return '\r';        // Enter (ASCII 13)
                case Keycode.Space:
                    return ' ';         // Space (ASCII 32)
            }

            // Use KeyCharacterMap to get the actual character for regular keys
            var unicodeChar = e.GetUnicodeChar(e.MetaState);
            if (unicodeChar > 0 && unicodeChar < 127) // Valid ASCII
            {
                return (char)unicodeChar;
            }

            return '\0'; // Unknown/unsupported key
        }

        private Microsoft.Xna.Framework.Input.Keys ConvertToMonoGameKeys(Keycode keyCode)
        {
            return keyCode switch
            {
                Keycode.A => Microsoft.Xna.Framework.Input.Keys.A,
                Keycode.B => Microsoft.Xna.Framework.Input.Keys.B,
                Keycode.C => Microsoft.Xna.Framework.Input.Keys.C,
                Keycode.D => Microsoft.Xna.Framework.Input.Keys.D,
                Keycode.E => Microsoft.Xna.Framework.Input.Keys.E,
                Keycode.F => Microsoft.Xna.Framework.Input.Keys.F,
                Keycode.G => Microsoft.Xna.Framework.Input.Keys.G,
                Keycode.H => Microsoft.Xna.Framework.Input.Keys.H,
                Keycode.I => Microsoft.Xna.Framework.Input.Keys.I,
                Keycode.J => Microsoft.Xna.Framework.Input.Keys.J,
                Keycode.K => Microsoft.Xna.Framework.Input.Keys.K,
                Keycode.L => Microsoft.Xna.Framework.Input.Keys.L,
                Keycode.M => Microsoft.Xna.Framework.Input.Keys.M,
                Keycode.N => Microsoft.Xna.Framework.Input.Keys.N,
                Keycode.O => Microsoft.Xna.Framework.Input.Keys.O,
                Keycode.P => Microsoft.Xna.Framework.Input.Keys.P,
                Keycode.Q => Microsoft.Xna.Framework.Input.Keys.Q,
                Keycode.R => Microsoft.Xna.Framework.Input.Keys.R,
                Keycode.S => Microsoft.Xna.Framework.Input.Keys.S,
                Keycode.T => Microsoft.Xna.Framework.Input.Keys.T,
                Keycode.U => Microsoft.Xna.Framework.Input.Keys.U,
                Keycode.V => Microsoft.Xna.Framework.Input.Keys.V,
                Keycode.W => Microsoft.Xna.Framework.Input.Keys.W,
                Keycode.X => Microsoft.Xna.Framework.Input.Keys.X,
                Keycode.Y => Microsoft.Xna.Framework.Input.Keys.Y,
                Keycode.Z => Microsoft.Xna.Framework.Input.Keys.Z,
                Keycode.Num0 => Microsoft.Xna.Framework.Input.Keys.D0,
                Keycode.Num1 => Microsoft.Xna.Framework.Input.Keys.D1,
                Keycode.Num2 => Microsoft.Xna.Framework.Input.Keys.D2,
                Keycode.Num3 => Microsoft.Xna.Framework.Input.Keys.D3,
                Keycode.Num4 => Microsoft.Xna.Framework.Input.Keys.D4,
                Keycode.Num5 => Microsoft.Xna.Framework.Input.Keys.D5,
                Keycode.Num6 => Microsoft.Xna.Framework.Input.Keys.D6,
                Keycode.Num7 => Microsoft.Xna.Framework.Input.Keys.D7,
                Keycode.Num8 => Microsoft.Xna.Framework.Input.Keys.D8,
                Keycode.Num9 => Microsoft.Xna.Framework.Input.Keys.D9,
                Keycode.Space => Microsoft.Xna.Framework.Input.Keys.Space,
                Keycode.Del => Microsoft.Xna.Framework.Input.Keys.Back,
                Keycode.Enter => Microsoft.Xna.Framework.Input.Keys.Enter,
                _ => Microsoft.Xna.Framework.Input.Keys.None
            };
        }
    }
}
