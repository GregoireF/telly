namespace Telly.Tests;

public class AssistCodeTests
{
    [Fact]
    public void Typed_letters_and_digits_fill_the_six_boxes_in_upper_case()
    {
        var code = "";
        foreach (var c in "1ba9xz7") code = AssistCode.Add(code, c);
        Assert.Equal("1BA9XZ", code); // the 7th is ignored
        Assert.True(AssistCode.IsComplete(code));
    }

    [Fact]
    public void Other_keys_are_ignored_and_back_removes_one() =>
        Assert.Equal("1B", AssistCode.Back(AssistCode.Add(AssistCode.Add(AssistCode.Add(AssistCode.Add("", '1'), '-'), 'b'), 'A')));

    [Theory]
    [InlineData("1ba9xz", "1BA9XZ")]
    [InlineData(" 1BA 9XZ\n", "1BA9XZ")]
    [InlineData("Code : 1BA9XZ", "1BA9XZ")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void A_pasted_code_keeps_its_letters_and_digits(string? pasted, string expected) =>
        Assert.Equal(expected, AssistCode.FromPaste(pasted));
}
