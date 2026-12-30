using System.Globalization;

namespace Nox.Core;

/// <summary>
/// Sicherer mathematischer Ausdrucksparser (Recursive Descent — kein eval, kein DataTable.Compute!).
/// Unterstützt +, -, *, /, ^, %, Klammern, pi, e sowie sqrt, sin, cos, tan, log, ln, abs.
/// </summary>
public static class NoxCalculatorEngine
{
    public static bool TryEvaluate(string expression, out double result, out string error)
    {
        result = 0;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(expression))
        {
            error = "Kein Ausdruck.";
            return false;
        }

        string cleaned = expression.Trim()
            .TrimStart('=')
            .Replace(',', '.')
            .Replace('×', '*')
            .Replace('÷', '/')
            .Replace('−', '-');

        if (cleaned.Length > 200)
        {
            error = "Ausdruck zu lang.";
            return false;
        }

        try
        {
            var parser = new Parser(cleaned);
            double value = parser.ParseExpression();
            parser.SkipWhitespace();
            if (!parser.IsAtEnd)
            {
                error = $"Unerwartetes Zeichen an Position {parser.Position + 1}.";
                return false;
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                error = "Ergebnis undefiniert (z. B. Division durch 0).";
                return false;
            }

            result = Math.Abs(value) < 1e-14 ? 0 : value;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static string FormatResult(double value) =>
        value.ToString("G12", CultureInfo.GetCultureInfo("de-DE"));

    public static double ConvertUnit(string category, string from, string to, double value)
    {
        if (category == "Temperatur")
        {
            double c = from switch
            {
                "°C" => value,
                "°F" => (value - 32.0) * 5.0 / 9.0,
                "K" => value - 273.15,
                _ => value
            };
            return to switch
            {
                "°C" => c,
                "°F" => c * 9.0 / 5.0 + 32.0,
                "K" => c + 273.15,
                _ => c
            };
        }

        Dictionary<string, double> factors = category switch
        {
            "Länge" => new() { ["mm"] = 0.001, ["cm"] = 0.01, ["m"] = 1.0, ["km"] = 1000.0, ["in"] = 0.0254, ["ft"] = 0.3048, ["mi"] = 1609.344 },
            "Gewicht" => new() { ["mg"] = 0.000001, ["g"] = 0.001, ["kg"] = 1.0, ["t"] = 1000.0, ["oz"] = 0.028349523125, ["lb"] = 0.45359237 },
            "Daten" => new() { ["B"] = 1.0, ["KB"] = 1024.0, ["MB"] = 1024.0 * 1024.0, ["GB"] = 1024.0 * 1024.0 * 1024.0, ["TB"] = 1024.0 * 1024.0 * 1024.0 * 1024.0 },
            _ => new() { ["1"] = 1.0 }
        };

        if (!factors.TryGetValue(from, out double f) || !factors.TryGetValue(to, out double t)) return value;
        return value * f / t;
    }

    private sealed class Parser(string text)
    {
        private readonly string _text = text;
        public int Position { get; private set; }
        public bool IsAtEnd => Position >= _text.Length;

        public void SkipWhitespace()
        {
            while (!IsAtEnd && char.IsWhiteSpace(_text[Position])) Position++;
        }

        public double ParseExpression()
        {
            double left = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (Match('+')) left += ParseTerm();
                else if (Match('-')) left -= ParseTerm();
                else break;
            }
            return left;
        }

        private double ParseTerm()
        {
            double left = ParsePower();
            while (true)
            {
                SkipWhitespace();
                if (Match('*')) left *= ParsePower();
                else if (Match('/'))
                {
                    double right = ParsePower();
                    if (Math.Abs(right) < 1e-18) throw new DivideByZeroException("Division durch 0.");
                    left /= right;
                }
                else if (Match('%'))
                {
                    double right = ParsePower();
                    left %= right;
                }
                else break;
            }
            return left;
        }

        private double ParsePower()
        {
            double baseVal = ParseUnary();
            SkipWhitespace();
            if (Match('^'))
            {
                double exp = ParsePower();
                return Math.Pow(baseVal, exp);
            }
            return baseVal;
        }

        private double ParseUnary()
        {
            SkipWhitespace();
            if (Match('+')) return ParseUnary();
            if (Match('-')) return -ParseUnary();
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            SkipWhitespace();
            if (Match('('))
            {
                double inner = ParseExpression();
                SkipWhitespace();
                if (!Match(')')) throw new FormatException("Schließende Klammer fehlt.");
                return inner;
            }

            if (!IsAtEnd && (char.IsDigit(_text[Position]) || _text[Position] == '.'))
            {
                int start = Position;
                while (!IsAtEnd && (char.IsDigit(_text[Position]) || _text[Position] == '.')) Position++;
                if (!double.TryParse(_text[start..Position], NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
                    throw new FormatException("Ungültige Zahl.");
                return num;
            }

            if (!IsAtEnd && char.IsLetter(_text[Position]))
            {
                int start = Position;
                while (!IsAtEnd && char.IsLetter(_text[Position])) Position++;
                string ident = _text[start..Position].ToLowerInvariant();
                if (ident == "pi") return Math.PI;
                if (ident == "e") return Math.E;

                SkipWhitespace();
                if (!Match('(')) throw new FormatException($"Unbekannter Bezeichner ‚{ident}‘.");
                double arg = ParseExpression();
                SkipWhitespace();
                if (!Match(')')) throw new FormatException($"Schließende Klammer nach ‚{ident}‘ fehlt.");

                return ident switch
                {
                    "sqrt" => Math.Sqrt(arg),
                    "sin" => Math.Sin(arg * Math.PI / 180.0),
                    "cos" => Math.Cos(arg * Math.PI / 180.0),
                    "tan" => Math.Tan(arg * Math.PI / 180.0),
                    "log" => Math.Log10(arg),
                    "ln" => Math.Log(arg),
                    "abs" => Math.Abs(arg),
                    _ => throw new FormatException($"Unbekannte Funktion ‚{ident}‘.")
                };
            }

            throw new FormatException("Ungültiger Ausdruck.");
        }

        private bool Match(char c)
        {
            if (!IsAtEnd && _text[Position] == c) { Position++; return true; }
            return false;
        }
    }
}
