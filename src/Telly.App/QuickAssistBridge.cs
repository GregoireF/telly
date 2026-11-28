using System.Diagnostics;
using System.Windows.Automation;

namespace Telly;

/// <summary>
/// Writes the code typed in Telly's six boxes into Quick Assist, through Windows UI Automation (the accessibility
/// interface screen readers use): the helper reads the code on the phone, the viewer types or pastes it once, in
/// Telly's big boxes, and Quick Assist receives it without a click in its own small window
/// (docs/adr/0006-quick-assist-bridge.md).
/// </summary>
static class QuickAssistBridge
{
    public enum Result { Sent, Written, NotFound }

    // Quick Assist 2.0's automation ids; any lone edit box and a button named like "Soumettre" otherwise.
    const string PasscodeBox = "passcode-input-field";
    const string PasscodeSubmit = "passcode-submit-button";
    static readonly string[] SubmitWords = ["envoyer", "soumettre", "valider", "continuer", "submit"];

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for Quick Assist's code box, writes <paramref name="code"/> into it and
    /// presses its submit button. Runs off the UI thread (UI Automation calls block).
    /// </summary>
    public static Result EnterCode(string code, TimeSpan timeout)
    {
        var end = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < end)
        {
            foreach (var p in Process.GetProcessesByName("QuickAssist"))
            {
                try
                {
                    if (p.MainWindowHandle == IntPtr.Zero) continue;
                    var root = AutomationElement.FromHandle(p.MainWindowHandle);
                    var box = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, PasscodeBox))
                        ?? root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
                    if (box is null || !box.TryGetCurrentPattern(ValuePattern.Pattern, out var v) || ((ValuePattern)v).Current.IsReadOnly) continue;
                    box.SetFocus();
                    ((ValuePattern)v).SetValue(code);
                    Thread.Sleep(400); // let the page enable its button
                    if (root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, PasscodeSubmit)) is { Current.IsEnabled: true } submit
                        && submit.TryGetCurrentPattern(InvokePattern.Pattern, out var press))
                    {
                        ((InvokePattern)press).Invoke();
                        return Result.Sent;
                    }
                    var buttons = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                    foreach (AutomationElement b in buttons)
                    {
                        var name = b.Current.Name.ToLowerInvariant();
                        if (b.Current.IsEnabled && SubmitWords.Any(name.Contains) && b.TryGetCurrentPattern(InvokePattern.Pattern, out var inv))
                        {
                            ((InvokePattern)inv).Invoke();
                            return Result.Sent;
                        }
                    }
                    return Result.Written;
                }
                // The window closed or changed under us: look again on the next round.
                catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                finally { p.Dispose(); }
            }
            Thread.Sleep(700);
        }
        return Result.NotFound;
    }
}
