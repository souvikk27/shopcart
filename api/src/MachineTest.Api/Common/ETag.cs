namespace MachineTest.Api.Common;

public static class ETag
{
    public static string FromVersion(byte[] version) => $"\"{Convert.ToBase64String(version)}\"";

    public static bool Matches(string? header, byte[] version)
    {
        return header is not null && header.Trim().Trim('"') == Convert.ToBase64String(version);
    }
}
