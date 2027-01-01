using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Net;
using Android.OS;
using Android.Provider;
using Android.Widget;
using Client.Main.Core.Utilities;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MuAndroid
{
    /// <summary>
    /// Offers a newer build of the app when the player's own server has one, downloads it from there and installs it
    /// over this one. The question only appears outside the game world, so it never interrupts a fight.
    /// </summary>
    public sealed class AppUpdater
    {
        private const string Tag = "MuUpdate";
        private const string PackageFolder = "app-update";
        private const string SettingsName = "app-update";
        private const string UseSystemInstaller = "system-installer";
        private const long PendingMs = 3 * 60 * 1000;

        private static AppUpdater _current;

        private readonly Activity _activity;
        private readonly Func<string> _host;
        private readonly Func<bool> _mayAsk;
        private readonly AppUpdateSource _source;
        private readonly long _versionCode;
        private int _declined;
        private AppUpdate _update;
        private string _package;
        private bool _busy;
        private AlertDialog _progress;

        private AppUpdater(Activity activity, Func<string> host, Func<bool> mayAsk, string key)
        {
            _activity = activity;
            _host = host;
            _mayAsk = mayAsk;
            _source = new AppUpdateSource(key);
            _versionCode = activity.PackageManager!.GetPackageInfo(activity.PackageName!, (PackageInfoFlags)0)!.LongVersionCode;
        }

        /// <param name="host">Address of the server, null while the settings are not loaded.</param>
        /// <param name="mayAsk">Whether a question may be shown right now.</param>
        public static void Start(Activity activity, Func<string> host, Func<bool> mayAsk, string key = AppUpdateSource.ServerKey)
        {
            try
            {
                _current = new AppUpdater(activity, host, mayAsk, key);
                _ = Task.Run(_current.WatchAsync);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn(Tag, $"Updates are off: {ex}");
            }
        }

        private string Folder => FolderOf(_activity);

        internal static string FolderOf(Context context) => Path.Combine(context.CacheDir!.AbsolutePath, PackageFolder);

        private async Task WatchAsync()
        {
            CleanUp();
            while (!_activity.IsDestroyed)
            {
                var pause = TimeSpan.FromSeconds(3);
                try
                {
                    string host = _host();
                    if (!string.IsNullOrWhiteSpace(host) && !_busy && _mayAsk() && !IsInstalling())
                    {
                        var update = await _source.FindAsync(host, (int)_versionCode, CancellationToken.None).ConfigureAwait(false);
                        pause = TimeSpan.FromMinutes(5);
                        if (update != null && update.VersionCode != _declined && !_busy)
                        {
                            while (!_mayAsk())
                                await Task.Delay(1000).ConfigureAwait(false);
                            _busy = true;
                            _activity.RunOnUiThread(() => Guard(() => Ask(update)));
                        }
                    }
                }
                catch (Exception ex)
                {
                    // The computer is off or runs an older server: try again a bit later.
                    Android.Util.Log.Info(Tag, $"No answer: {ex.Message}");
                    pause = TimeSpan.FromSeconds(30);
                }

                await Task.Delay(pause).ConfigureAwait(false);
            }
        }

        /// <summary>Removes what an earlier update left behind.</summary>
        private void CleanUp()
        {
            try
            {
                if (Directory.Exists(Folder))
                {
                    foreach (string file in Directory.GetFiles(Folder))
                    {
                        // File names start with the version code they contain.
                        if (!long.TryParse(Path.GetFileName(file).Split('-')[0], out long code) || code <= _versionCode)
                            File.Delete(file);
                    }
                }

                var installer = _activity.PackageManager!.PackageInstaller;
                foreach (var session in installer.MySessions)
                {
                    // The player may open the game again while Android still checks or asks: never cancel that one.
                    if (!IsPending(session))
                        installer.AbandonSession(session.SessionId);
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn(Tag, $"Clean-up: {ex.Message}");
            }
        }

        /// <summary>An installation which was handed over to Android moments ago and has no result yet.</summary>
        private static bool IsPending(PackageInstaller.SessionInfo session)
            => OperatingSystem.IsAndroidVersionAtLeast(30) && session.IsCommitted &&
               DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - session.CreatedMillis < PendingMs;

        private bool IsInstalling()
        {
            foreach (var session in _activity.PackageManager!.PackageInstaller.MySessions)
            {
                if (IsPending(session))
                    return true;
            }

            return false;
        }

        private void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error(Tag, ex.ToString());
                _busy = false;
            }
        }

        private AlertDialog.Builder NewDialog(string title, string text)
            => new AlertDialog.Builder(_activity, Android.Resource.Style.ThemeDeviceDefaultDialogAlert)
                .SetTitle(title)!
                .SetMessage(text)!
                .SetCancelable(false)!;

        private void Ask(AppUpdate update)
        {
            var text = new System.Text.StringBuilder();
            foreach (string note in update.Notes)
                text.Append("• ").Append(note).Append('\n');
            text.Append($"\nTải {update.Size / 1_000_000} MB từ máy tính của anh, xong tự cài đè. Nhân vật không ảnh hưởng.");
            if ((_activity.GetSystemService(Context.ConnectivityService) as ConnectivityManager)?.IsActiveNetworkMetered == true)
                text.Append("\nĐang dùng mạng di động, sẽ tốn dung lượng.");

            NewDialog($"Có bản mới {update.Version}", text.ToString().Trim())
                .SetPositiveButton("Cập nhật", (_, _) => Guard(() => Begin(update)))!
                .SetNegativeButton("Để sau", (_, _) => Later(update))!
                .Show();
        }

        private void Later(AppUpdate update)
        {
            _declined = update.VersionCode;
            _busy = false;
        }

        private void Begin(AppUpdate update)
        {
            if (_activity.PackageManager!.CanRequestPackageInstalls())
            {
                _ = DownloadAsync(update);
                return;
            }

            NewDialog("Cho phép cài một lần", "Bật công tắc \"Cho phép từ nguồn này\" cho MuMono rồi quay lại game. Nếu game tự đóng thì mở lại và bấm Cập nhật lần nữa.")
                .SetPositiveButton("Mở cài đặt", (_, _) => Guard(() => _ = AskPermissionAsync(update)))!
                .SetNegativeButton("Để sau", (_, _) => Later(update))!
                .Show();
        }

        private async Task AskPermissionAsync(AppUpdate update)
        {
            try
            {
                _activity.StartActivity(new Intent(Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse("package:" + _activity.PackageName)));
                await Task.Delay(1500);

                // Wait for the player to come back from the settings.
                while (!_activity.IsDestroyed && !_activity.HasWindowFocus)
                    await Task.Delay(500);
                Begin(update);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error(Tag, ex.ToString());
                Fail(ex.Message);
            }
        }

        /// <summary>Runs on the UI thread; the transfer itself does not.</summary>
        private async Task DownloadAsync(AppUpdate update)
        {
            using var cancel = new CancellationTokenSource();
            try
            {
                _update = update;
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, $"{update.VersionCode}-{update.Sha256[..12]}.apk");

                var bar = new ProgressBar(_activity, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000 };
                int edge = (int)(24 * _activity.Resources!.DisplayMetrics!.Density);
                bar.SetPadding(edge, edge / 2, edge, 0);
                _progress = NewDialog($"Đang tải bản {update.Version}", "Đang kết nối…")
                    .SetView(bar)!
                    .SetNegativeButton("Hủy", (_, _) => cancel.Cancel())!
                    .Show();

                long shown = -1;
                await Task.Run(() => _source.DownloadAsync(update, path, done =>
                {
                    long step = done * 100 / update.Size;
                    if (step == Interlocked.Exchange(ref shown, step))
                        return;
                    _activity.RunOnUiThread(() =>
                    {
                        bar.Progress = (int)(done * 1000 / update.Size);
                        _progress?.SetMessage($"{done / 1_000_000} / {update.Size / 1_000_000} MB");
                    });
                }, cancel.Token));

                _progress?.GetButton((int)DialogButtonType.Negative)!.Enabled = false;
                _progress?.SetMessage("Đang cài, chờ khoảng nửa phút. Máy hỏi thì bấm Cập nhật. Cài xong game tự đóng, lúc đó hãy mở lại.");
                _package = path;
                if (PrefersSystemInstaller)
                {
                    CloseProgress();
                    OpenSystemInstaller();
                    return;
                }

                await Task.Run(() => Install(path));
            }
            catch (System.OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                CloseProgress();
                Later(update);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error(Tag, ex.ToString());
                CloseProgress();
                Fail(ex is IOException ? "Mất kết nối với máy tính. Phần đã tải vẫn giữ, lần sau tải tiếp." : ex.Message);
            }
        }

        private void CloseProgress()
        {
            _progress?.Dismiss();
            _progress = null;
        }

        private void Fail(string text)
            => _activity.RunOnUiThread(() => Guard(() =>
            {
                CloseProgress();
                _busy = true;
                var dialog = NewDialog("Chưa cập nhật được", text);
                if (_update is { } update)
                {
                    // The package is still there, so this goes straight to the installation.
                    dialog.SetPositiveButton("Cài tiếp", (_, _) => Guard(() => Begin(update)));
                    dialog.SetNegativeButton("Để sau", (_, _) => Later(update));
                }
                else
                {
                    dialog.SetPositiveButton("Đóng", (_, _) => _busy = false);
                }

                dialog.Show();
            }));

        private ISharedPreferences Preferences => _activity.GetSharedPreferences(SettingsName, FileCreationMode.Private)!;

        /// <summary>
        /// Some phones cancel an installation which an app runs by itself. Once that has happened, the package is handed
        /// to the installer of the phone instead, the same one that opens for a downloaded file.
        /// </summary>
        private bool PrefersSystemInstaller => Preferences.GetBoolean(
            UseSystemInstaller,
            string.Equals(Build.Manufacturer, "samsung", StringComparison.OrdinalIgnoreCase));

        private void OpenSystemInstaller()
        {
            var view = new Intent(Intent.ActionView);
            view.SetDataAndType(AppUpdateProvider.UriFor(_activity, _package), AppUpdateProvider.PackageType);
            view.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
            _activity.StartActivity(view);
            Report("system installer opened");

            // Seen only by somebody who comes back without installing.
            var update = _update;
            NewDialog("Cài bản mới", "Bấm Cập nhật trong bảng cài đặt của máy. Cài xong thì mở lại game.")
                .SetPositiveButton("Mở lại bảng cài", (_, _) => Guard(OpenSystemInstaller))!
                .SetNegativeButton("Để sau", (_, _) => Later(update))!
                .Show();
        }

        /// <summary>Tells the server why an installation failed, which only Android knows.</summary>
        private void Report(string text)
        {
            string host = _host();
            if (!string.IsNullOrWhiteSpace(host))
                _ = Task.Run(() => _source.ReportAsync(host, (int)_versionCode, text, CancellationToken.None));
        }

        private void Install(string path)
        {
            var installer = _activity.PackageManager!.PackageInstaller;
            var options = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
            options.SetAppPackageName(_activity.PackageName);
            options.SetSize(new FileInfo(path).Length);
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
                options.SetRequireUserAction((int)PackageInstallUserAction.NotRequired);

            int id = installer.CreateSession(options);
            using var session = installer.OpenSession(id);
            using (var package = File.OpenRead(path))
            using (var target = session.OpenWrite("app", 0, package.Length))
            {
                package.CopyTo(target, 1 << 16);
                session.Fsync(target);
            }

            // The system fills in the result, so the intent has to be mutable; it only reaches our own receiver.
            var flags = PendingIntentFlags.UpdateCurrent;
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
                flags |= PendingIntentFlags.Mutable;
            var result = PendingIntent.GetBroadcast(_activity, id, new Intent(_activity, typeof(AppUpdateReceiver)), flags)!;
            session.Commit(result.IntentSender);
        }

        internal static void Installed(Context context, Intent intent)
        {
            int status = intent.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure);
            string message = intent.GetStringExtra(PackageInstaller.ExtraStatusMessage);
            Android.Util.Log.Info(Tag, $"Install status {status}: {message}");
            if (status != (int)PackageInstallStatus.PendingUserAction)
                _current?.Report($"{status} {message}");
            switch ((PackageInstallStatus)status)
            {
                case PackageInstallStatus.PendingUserAction:
#pragma warning disable CA1422, CS0618 // The replacement needs Android 13.
                    if (intent.GetParcelableExtra(Intent.ExtraIntent) is Intent question)
#pragma warning restore CA1422, CS0618
                    {
                        question.AddFlags(ActivityFlags.NewTask);
                        context.StartActivity(question);
                    }

                    break;
                case PackageInstallStatus.Success:
                    break;
                default:
                    if (_current is { } updater)
                    {
                        updater.Preferences.Edit()!.PutBoolean(UseSystemInstaller, true)!.Apply();
                        updater.Fail($"Máy không cho app tự cài. Bấm Cài tiếp để mở bảng cài đặt của máy. ({message})");
                    }

                    break;
            }
        }
    }

    [BroadcastReceiver(Enabled = true, Exported = false)]
    public sealed class AppUpdateReceiver : BroadcastReceiver
    {
        public override void OnReceive(Context context, Intent intent)
        {
            if (context != null && intent != null)
                AppUpdater.Installed(context, intent);
        }
    }

    /// <summary>Lets the installer of the phone read the downloaded package, and nothing else.</summary>
    [ContentProvider(new[] { "${applicationId}.appupdate" }, Exported = false, GrantUriPermissions = true)]
    public sealed class AppUpdateProvider : ContentProvider
    {
        public const string PackageType = "application/vnd.android.package-archive";

        public static Android.Net.Uri UriFor(Context context, string path)
            => new Android.Net.Uri.Builder().Scheme("content")!.Authority(context.PackageName + ".appupdate")!.AppendPath(Path.GetFileName(path))!.Build()!;

        private Java.IO.File Find(Android.Net.Uri uri)
        {
            string name = uri?.LastPathSegment;
            if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name) || !name.EndsWith(".apk", StringComparison.Ordinal))
                throw new Java.IO.FileNotFoundException();
            var file = new Java.IO.File(Path.Combine(AppUpdater.FolderOf(Context), name));
            return file.Exists() ? file : throw new Java.IO.FileNotFoundException();
        }

        public override bool OnCreate() => true;

        public override string GetType(Android.Net.Uri uri) => PackageType;

        public override ParcelFileDescriptor OpenFile(Android.Net.Uri uri, string mode)
            => ParcelFileDescriptor.Open(Find(uri), ParcelFileMode.ReadOnly);

        public override Android.Database.ICursor Query(Android.Net.Uri uri, string[] projection, string selection, string[] selectionArgs, string sortOrder)
        {
            var file = Find(uri);
            var cursor = new Android.Database.MatrixCursor(new[] { IOpenableColumns.DisplayName, IOpenableColumns.Size });
            cursor.AddRow(new Java.Lang.Object[] { file.Name, Java.Lang.Long.ValueOf(file.Length()) });
            return cursor;
        }

        public override Android.Net.Uri Insert(Android.Net.Uri uri, ContentValues values) => throw new NotSupportedException();

        public override int Update(Android.Net.Uri uri, ContentValues values, string selection, string[] selectionArgs) => throw new NotSupportedException();

        public override int Delete(Android.Net.Uri uri, string selection, string[] selectionArgs) => throw new NotSupportedException();
    }
}
