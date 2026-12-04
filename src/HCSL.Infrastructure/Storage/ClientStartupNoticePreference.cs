namespace HCSL.Infrastructure.Storage;

public static class ClientStartupNoticePreference
{
    private const string Revision = "1";
    private static string Marker => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HCSL", "preferences", "client-startup-notice-v" + Revision);

    public static bool IsAcknowledged() => File.Exists(Marker);

    public static void Acknowledge()
    {
        var path = Marker;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var marker = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }
}
