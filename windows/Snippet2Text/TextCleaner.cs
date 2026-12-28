namespace Snippet2Text;

/// <summary>
/// Letters-and-numbers mode: drop everything that is not a letter,
/// number, or underscore. Hyphens, spaces, and punctuation go away.
/// "sample-213213-000-323*111" becomes "sample213213000323111".
/// </summary>
internal static class TextCleaner
{
    public static string Apply(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character) || character == '_')
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    public static void Verify()
    {
        Expect("sample-213213-000-323*111", "sample213213000323111");
        Expect("Hello, world!", "Helloworld");
        Expect("café 12", "café12");
        Expect("a_b-c", "a_bc");
        Expect("line1\nline2", "line1line2");
        Expect("  --  ", "");
    }

    private static void Expect(string input, string expected)
    {
        var actual = Apply(input);
        if (actual != expected)
        {
            throw new InvalidOperationException($"Cleaner expected \"{expected}\" but got \"{actual}\".");
        }
    }
}
