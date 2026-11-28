namespace Telly.Tests;

public class FocusPolicyTests
{
    [Fact]
    public void Keeps_the_keyboard_inside_telly() => Assert.True(FocusPolicy.MayReclaim(minimized: false, tellyActive: true));

    // Regression: after "Ouvrir l'Assistance rapide", Telly took the keyboard back and the code could not be typed or pasted.
    [Fact]
    public void Never_takes_it_from_another_app() => Assert.False(FocusPolicy.MayReclaim(minimized: false, tellyActive: false));

    [Fact]
    public void Never_takes_it_while_minimized() => Assert.False(FocusPolicy.MayReclaim(minimized: true, tellyActive: true));
}
