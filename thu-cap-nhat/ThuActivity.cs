using Android.App; using Android.OS; using Android.Widget;
namespace MuAndroid;
[Activity(Label = "ThuCapNhat", MainLauncher = true, Exported = true)]
public class ThuActivity : Activity
{
    protected override void OnCreate(Bundle b)
    {
        base.OnCreate(b);
        SetContentView(new TextView(this) { Text = "BAN " + PackageManager!.GetPackageInfo(PackageName!, 0)!.VersionName });
        AppUpdater.Start(this, () => "10.0.2.2", () => true, Khoa.CongKhai);
    }
}
