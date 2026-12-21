using System.Text;
using HaloDesk.Core.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Cryptography;

namespace HaloDesk.Platform.Windows.Security;

/// <summary>
/// <see cref="ISecretStore"/> with Windows DPAPI (<c>CryptProtectData</c>, current user): each secret is a small encrypted
/// file only this Windows account can decrypt. The folder is under <c>%LocalAppData%</c>, so secrets never roam.
/// </summary>
public sealed class DpapiSecretStore : ISecretStore
{
    /// <summary>Extra entropy, so other apps using DPAPI for the same user cannot decrypt the file by accident.</summary>
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("HaloDesk.Secrets.v1");

    private readonly string _folder;

    /// <summary>Initializes a new instance of the <see cref="DpapiSecretStore"/> class.</summary>
    /// <param name="folder">Folder for the encrypted files.</param>
    public DpapiSecretStore(string folder) => _folder = folder;

    /// <inheritdoc />
    public string? Read(string name)
    {
        var path = PathFor(name);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var plain = Unprotect(File.ReadAllBytes(path));
            return plain is null ? null : Encoding.UTF8.GetString(plain);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Write(string name, string? value)
    {
        var path = PathFor(name);
        if (string.IsNullOrEmpty(value))
        {
            File.Delete(path);
            return;
        }

        var cipher = Protect(Encoding.UTF8.GetBytes(value)) ?? throw new InvalidOperationException("Windows could not encrypt the secret.");
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(path, cipher);
    }

    private string PathFor(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Not a valid secret name.", nameof(name));
        }

        return Path.Combine(_folder, name + ".bin");
    }

    private static unsafe byte[]? Protect(byte[] data) => Transform(data, protect: true);

    private static unsafe byte[]? Unprotect(byte[] data) => Transform(data, protect: false);

    private static unsafe byte[]? Transform(byte[] data, bool protect)
    {
        fixed (byte* input = data)
        fixed (byte* entropy = Entropy)
        {
            var inBlob = new CRYPT_INTEGER_BLOB { cbData = (uint)data.Length, pbData = input };
            var entropyBlob = new CRYPT_INTEGER_BLOB { cbData = (uint)Entropy.Length, pbData = entropy };
            var outBlob = default(CRYPT_INTEGER_BLOB);
            const uint UiForbidden = 0x1; // CRYPTPROTECT_UI_FORBIDDEN
            var ok = protect
                ? PInvoke.CryptProtectData(&inBlob, null, &entropyBlob, null, null, UiForbidden, &outBlob)
                : PInvoke.CryptUnprotectData(&inBlob, null, &entropyBlob, null, null, UiForbidden, &outBlob);
            if (!ok)
            {
                return null;
            }

            try
            {
                return new ReadOnlySpan<byte>(outBlob.pbData, (int)outBlob.cbData).ToArray();
            }
            finally
            {
                PInvoke.LocalFree((HLOCAL)(nint)outBlob.pbData);
            }
        }
    }
}
