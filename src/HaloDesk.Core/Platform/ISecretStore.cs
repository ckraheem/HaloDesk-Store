namespace HaloDesk.Core.Platform;

/// <summary>Keeps small secrets (the Ask AI key) encrypted for the current Windows user. Values are never logged.</summary>
public interface ISecretStore
{
    /// <summary>Reads a secret.</summary>
    /// <param name="name">Secret name, e.g. <c>ai-key</c>.</param>
    /// <returns>The value, or <see langword="null"/> if none is stored or it cannot be decrypted.</returns>
    string? Read(string name);

    /// <summary>Stores a secret, or deletes it when <paramref name="value"/> is empty.</summary>
    /// <param name="name">Secret name.</param>
    /// <param name="value">Value.</param>
    void Write(string name, string? value);
}
