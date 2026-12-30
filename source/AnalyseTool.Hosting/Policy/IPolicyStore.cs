using System.Security;
using Microsoft.Win32;

namespace AnalyseTool.Hosting.Policy;

/// <summary>Where the rules of an organization are kept: the registry in Revit, a dictionary in tests.</summary>
public interface IPolicyStore
{
    /// <summary>Reads a switch.</summary>
    /// <param name="machine"><see langword="true" /> — set for the computer, <see langword="false" /> — for the user.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns><see langword="null" /> when it is not set.</returns>
    bool? GetSwitch(bool machine, string name);

    /// <summary>Reads a list; empty when it is not set.</summary>
    /// <param name="machine"><see langword="true" /> — set for the computer, <see langword="false" /> — for the user.</param>
    /// <param name="name">The name of the list.</param>
    IReadOnlyList<string> GetList(bool machine, string name);
}

/// <summary>
///     The registry keys that GPO and Intune write: <c>HKLM</c> and <c>HKCU\SOFTWARE\Policies\AnalyseTool</c>. Only
///     administrators can write there. A switch is a DWORD of the key; a list is a subkey with one string value per entry.
/// </summary>
public sealed class RegistryPolicyStore : IPolicyStore
{
    /// <summary>The key under <c>HKLM</c> and <c>HKCU</c>.</summary>
    public const string KeyPath = @"SOFTWARE\Policies\AnalyseTool";

    /// <inheritdoc />
    public bool? GetSwitch(bool machine, string name)
    {
        return Read(machine, KeyPath, key => key.GetValue(name) switch
        {
            int number => number != 0,
            string text when int.TryParse(text, out var number) => number != 0,
            _ => (bool?)null
        });
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetList(bool machine, string name)
    {
        return Read<IReadOnlyList<string>>(machine, $@"{KeyPath}\{name}", key => key.GetValueNames()
            // The names are 1, 2, … 10: in the order of the administrator, not of the alphabet
            .OrderBy(value => int.TryParse(value, out var number) ? number : int.MaxValue)
            .ThenBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(value => key.GetValue(value) as string)
            .OfType<string>()
            .ToList()) ?? [];
    }

    private static T? Read<T>(bool machine, string path, Func<RegistryKey, T?> read)
    {
        try
        {
            // The 64-bit view: Revit is a 64-bit process, and so is what writes the policies
            using var hive = RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
            using var key = hive.OpenSubKey(path);
            return key is null ? default : read(key);
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return default;
        }
    }
}
