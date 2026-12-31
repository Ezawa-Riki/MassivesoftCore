// Evaluates numeric item expressions using a small arithmetic grammar.

using System.Globalization;
using System.Text.RegularExpressions;

namespace MassivesoftCore.Editing;

/// <summary>Parses one expression with built-in functions and caller-supplied numeric references.</summary>
/// <param name="text">Expression to evaluate once.</param>
/// <param name="read">Resolves a reference token in the current property context.</param>
internal sealed partial class Formula(string text, Func<string, double> read)
{
    /// <summary>Zero-based offset of the next unread character.</summary>
    private int position;

    /// <summary>Active expression levels, including parentheses and function arguments.</summary>
    private int depth;

    /// <summary>Matches a decimal or scientific literal at the current offset.</summary>
    [GeneratedRegex(@"\G(?:\d+(?:\.\d*)?|\.\d+)(?:[Ee][+-]?\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    /// <summary>Matches a dollar-prefixed item or value reference with optional property selectors.</summary>
    [GeneratedRegex(@"\G\$(?:[A-Za-z_]\w*|\[[0-9a-fA-F]{24}\])(?:\.[A-Za-z_]\w*(?:\[[^\[\]]+\])?)*")]
    private static partial Regex Reference();

    /// <summary>Parses the entire input and rejects oversized expressions, trailing tokens and non-finite results.</summary>
    public double Evaluate()
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
            throw new FormatException("Expected 1 to 1024 characters.");
        double value = Sum();
        Skip();
        if (position != text.Length) throw Error();
        return Finite(value);
    }

    /// <summary>Reports the current character position using one-based numbering.</summary>
    private FormatException Error() => new($"Invalid expression at position {position + 1}.");

    /// <summary>Rejects infinities and NaN before they propagate to another operation.</summary>
    private static double Finite(double value) =>
        double.IsFinite(value) ? value : throw new ArithmeticException("Non-finite result or division by zero.");

    /// <summary>Advances past whitespace between tokens.</summary>
    private void Skip()
    {
        while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
    }

    /// <summary>Consumes the requested character if it follows any whitespace.</summary>
    private bool Take(char c)
    {
        Skip();
        if (position >= text.Length || text[position] != c) return false;
        position++;
        return true;
    }

    /// <summary>Evaluates addition and subtraction over products and enforces the nesting limit.</summary>
    private double Sum()
    {
        if (++depth > 32) throw new FormatException("Expression nested too deeply.");
        double value = Product();
        while (true)
        {
            if (Take('+')) value = Finite(value + Product());
            else if (Take('-')) value = Finite(value - Product());
            else break;
        }
        depth--;
        return value;
    }

    /// <summary>Evaluates multiplication, division and remainder from left to right before addition.</summary>
    private double Product()
    {
        double value = Atom();
        while (true)
        {
            if (Take('*')) value = Finite(value * Atom());
            else if (Take('/')) value = Finite(value / Atom());
            else if (Take('%')) value = Finite(value % Atom());
            else return value;
        }
    }

    /// <summary>Applies unary signs to a number, reference, parenthesized sum or supported function call.</summary>
    private double Atom()
    {
        int sign = 1;
        while (Take('-') || Take('+'))
            if (text[position - 1] == '-') sign = -sign;

        if (Take('('))
        {
            double value = Sum();
            if (!Take(')')) throw Error();
            return sign * value;
        }

        var number = Number().Match(text, position);
        if (number.Success)
        {
            position += number.Length;
            return sign * Finite(double.Parse(number.Value, CultureInfo.InvariantCulture));
        }
        var token = Reference().Match(text, position);
        if (token.Success)
        {
            position += token.Length;
            return sign * Finite(read(token.Value));
        }

        int start = position;
        while (position < text.Length && char.IsAsciiLetter(text[position])) position++;
        string name = text[start..position];
        if (name.Length == 0 || !Take('(')) throw Error();
        List<double> args = [Sum()];
        while (Take(',')) args.Add(Sum());
        if (!Take(')')) throw Error();
        return sign * Finite((name, args) switch
        {
            ("min", [var a, var b]) => Math.Min(a, b),
            ("max", [var a, var b]) => Math.Max(a, b),
            ("clamp", [var x, var lo, var hi]) => Math.Clamp(x, lo, hi),
            ("abs", [var x]) => Math.Abs(x),
            ("round", [var x]) => Math.Round(x, MidpointRounding.AwayFromZero),
            ("round", [var x, var digits]) when digits == Math.Truncate(digits) && digits is >= 0 and <= 15
                => Math.Round(x, (int)digits, MidpointRounding.AwayFromZero),
            ("floor", [var x]) => Math.Floor(x),
            ("ceil", [var x]) => Math.Ceiling(x),
            ("pow", [var x, var y]) => Math.Pow(x, y),
            ("sqrt", [var x]) => Math.Sqrt(x),
            _ => throw new FormatException($"Unknown function or invalid arguments: {name}")
        });
    }
}
