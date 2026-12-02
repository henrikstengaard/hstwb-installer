using System.Security.Cryptography;

namespace HstWbInstaller.Core.Tests;

/// <summary>
/// Directory for the files of a test, which is deleted afterwards.
/// </summary>
public sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("hstwb-installer-").FullName;

    public string GetPath(params string[] names) => System.IO.Path.Combine([Path, .. names]);

    public string Write(byte[] bytes, params string[] names)
    {
        var path = GetPath(names);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string Write(string text, params string[] names) => Write(System.Text.Encoding.UTF8.GetBytes(text), names);

    public static string GetMd5(byte[] bytes) => Convert.ToHexStringLower(MD5.HashData(bytes));

    public void Dispose() => Directory.Delete(Path, true);
}
