namespace Telly;

/// <summary>
/// When Telly may take the keyboard back to its TV window. Telly only keeps the focus inside itself:
/// it never pulls it away from another app (Quick Assist, where the code is typed or pasted), nor while it is minimized.
/// </summary>
public static class FocusPolicy
{
    /// <param name="minimized">The TV window is minimized (it steps aside for Quick Assist).</param>
    /// <param name="tellyActive">One of Telly's windows is the active window right now.</param>
    public static bool MayReclaim(bool minimized, bool tellyActive) => !minimized && tellyActive;
}
