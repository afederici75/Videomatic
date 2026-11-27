using System.Text;

namespace Videomatic.Cli;

/// <summary>Text that came from outside, made safe to put on the person's screen.</summary>
public static class Shown
{
    /// <summary>One line of it, with nothing a terminal would act on.</summary>
    public static string Line(string? text)
    {
        var line = new StringBuilder();
        foreach (var character in text ?? string.Empty)
        {
            if (character is '\n' or '\t')
            {
                line.Append(' ');
            }
            else if (!char.IsControl(character))
            {
                line.Append(character);
            }
        }

        return line.ToString();
    }
}
