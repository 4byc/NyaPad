namespace NyaPad.Tests;

sealed class TempFolder : IDisposable
{
    readonly string path = Directory.CreateTempSubdirectory("nyapad-test-").FullName;
    public string File(string name) => Path.Combine(path, name);
    public void Dispose() => Directory.Delete(path, recursive: true);
}
