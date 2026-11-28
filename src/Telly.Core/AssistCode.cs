namespace Telly;

/// <summary>
/// The Quick Assist security code typed in Telly's Aide à distance screen: 6 letters and digits (e.g. "1BA9XZ"),
/// shown in the 6 boxes, then written into Quick Assist by Telly.
/// </summary>
public static class AssistCode
{
    public const int Length = 6;

    /// <summary>Adds one typed character (letters and digits only, upper case), up to 6.</summary>
    public static string Add(string code, char c) =>
        code.Length >= Length || !char.IsAsciiLetterOrDigit(c) ? code : code + char.ToUpperInvariant(c);

    /// <summary>Removes the last character (Retour arrière).</summary>
    public static string Back(string code) => code.Length == 0 ? code : code[..^1];

    /// <summary>A pasted text ("1ba9xz", " 1BA 9XZ\n", "Code : 1BA9XZ"): its letters and digits, the last 6 if longer.</summary>
    public static string FromPaste(string? text)
    {
        var chars = (text ?? "").Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        var s = new string(chars);
        return s.Length <= Length ? s : s[^Length..];
    }

    public static bool IsComplete(string code) => code.Length == Length;
}
