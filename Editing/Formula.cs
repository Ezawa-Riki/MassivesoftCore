using System.Globalization;
using System.Text.RegularExpressions;

namespace MassivesoftCore.Editing;

// Parse only numbers, template references and a fixed set of arithmetic functions.
internal sealed partial class Formula(string text, Func<string, double> read)
{
    private int position;
    private int depth;

    [GeneratedRegex(@"\G(?:\d+(?:\.\d*)?|\.\d+)(?:[Ee][+-]?\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex(@"\G\$(?:[A-Za-z_]\w*|\[[0-9a-fA-F]{24}\])(?:\.[A-Za-z_]\w*(?:\[[^\[\]]+\])?)*")]
    private static partial Regex Reference();

    public double Evaluate()
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
            throw new FormatException("Expected 1 to 1024 characters.");
        double value = Sum();
        Skip();
        if (position != text.Length) throw Error();
        return Finite(value);
    }

    private FormatException Error() => new($"Invalid expression at position {position + 1}.");

    private static double Finite(double value) =>
        double.IsFinite(value) ? value : throw new ArithmeticException("Non-finite result or division by zero.");

    private void Skip()
    {
        while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
    }

    private bool Take(char c)
    {
        Skip();
        if (position >= text.Length || text[position] != c) return false;
        position++;
        return true;
    }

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
