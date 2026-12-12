using System.Globalization;

namespace WissididomApi.Logic;

/// <summary>
/// Evaluates arithmetic expressions with a small recursive-descent parser. It only knows numbers,
/// operators and a fixed set of functions and constants, so it can't run arbitrary code.
/// Length and nesting depth are capped so a crafted expression can't exhaust the stack.
/// </summary>
public class MathEvaluator
{
    public const int MaxLength = 256;
    private const int MaxDepth = 32;

    private static readonly Dictionary<string, double> Constants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pi"] = Math.PI,
        ["e"] = Math.E,
        ["tau"] = Math.Tau,
    };

    private static readonly Dictionary<string, (int MinArgs, int MaxArgs, Func<double[], double> Fn)> Functions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["sqrt"] = (1, 1, a => Math.Sqrt(a[0])),
            ["cbrt"] = (1, 1, a => Math.Cbrt(a[0])),
            ["abs"] = (1, 1, a => Math.Abs(a[0])),
            ["round"] = (1, 2, a => Math.Round(a[0], a.Length > 1 ? (int)Math.Clamp(a[1], 0, 15) : 0, MidpointRounding.AwayFromZero)),
            ["floor"] = (1, 1, a => Math.Floor(a[0])),
            ["ceil"] = (1, 1, a => Math.Ceiling(a[0])),
            ["sin"] = (1, 1, a => Math.Sin(a[0])),
            ["cos"] = (1, 1, a => Math.Cos(a[0])),
            ["tan"] = (1, 1, a => Math.Tan(a[0])),
            ["asin"] = (1, 1, a => Math.Asin(a[0])),
            ["acos"] = (1, 1, a => Math.Acos(a[0])),
            ["atan"] = (1, 1, a => Math.Atan(a[0])),
            ["ln"] = (1, 1, a => Math.Log(a[0])),
            ["log"] = (1, 2, a => a.Length > 1 ? Math.Log(a[0], a[1]) : Math.Log10(a[0])),
            ["exp"] = (1, 1, a => Math.Exp(a[0])),
            ["min"] = (1, 16, a => a.Min()),
            ["max"] = (1, 16, a => a.Max()),
        };

    private readonly string _text;
    private int _pos;
    private int _depth;

    private MathEvaluator(string text) => _text = text;

    /// <exception cref="FormatException">The expression is invalid.</exception>
    /// <exception cref="ArgumentException">The result is not a finite number (e.g. division by zero).</exception>
    public static double Evaluate(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            throw new FormatException("Please specify an expression.");
        if (expression.Length > MaxLength)
            throw new FormatException($"The expression must not be longer than {MaxLength} characters.");
        var evaluator = new MathEvaluator(expression);
        var result = evaluator.ParseExpression();
        evaluator.SkipWhitespace();
        if (evaluator._pos < expression.Length)
            throw new FormatException($"Unexpected '{expression[evaluator._pos]}' at position {evaluator._pos + 1}.");
        if (!double.IsFinite(result))
            throw new ArgumentException("The result is not a finite number. Did you divide by zero?");
        return result;
    }

    // expression := term (('+' | '-') term)*
    private double ParseExpression()
    {
        Enter();
        var value = ParseTerm();
        while (true)
        {
            if (Accept('+')) value += ParseTerm();
            else if (Accept('-')) value -= ParseTerm();
            else break;
        }
        _depth--;
        return value;
    }

    // term := unary (('*' | '/' | '%') unary)*
    private double ParseTerm()
    {
        var value = ParseUnary();
        while (true)
        {
            if (Accept('*') || Accept('×')) value *= ParseUnary();
            else if (Accept('/') || Accept('÷')) value /= ParseUnary();
            else if (Accept('%')) value %= ParseUnary();
            else break;
        }
        return value;
    }

    // unary := ('+' | '-') unary | power
    private double ParseUnary()
    {
        Enter();
        double value;
        if (Accept('-')) value = -ParseUnary();
        else if (Accept('+')) value = ParseUnary();
        else value = ParsePower();
        _depth--;
        return value;
    }

    // power := primary ('^' unary)?   (right-associative, so 2^3^2 = 2^9)
    private double ParsePower()
    {
        var value = ParsePrimary();
        return Accept('^') ? Math.Pow(value, ParseUnary()) : value;
    }

    // primary := number | constant | function '(' args ')' | '(' expression ')'
    private double ParsePrimary()
    {
        SkipWhitespace();
        if (_pos >= _text.Length)
            throw new FormatException("Unexpected end of expression.");
        if (Accept('('))
        {
            var value = ParseExpression();
            Expect(')');
            return value;
        }
        var c = _text[_pos];
        if (char.IsAsciiDigit(c) || c == '.')
            return ParseNumber();
        if (char.IsAsciiLetter(c))
        {
            var start = _pos;
            while (_pos < _text.Length && char.IsAsciiLetterOrDigit(_text[_pos])) _pos++;
            var name = _text[start.._pos];
            if (Constants.TryGetValue(name, out var constant))
                return constant;
            if (!Functions.TryGetValue(name, out var function))
                throw new FormatException($"Unknown function or constant '{name}'.");
            Expect('(');
            var args = new List<double> { ParseExpression() };
            while (Accept(',')) args.Add(ParseExpression());
            Expect(')');
            if (args.Count < function.MinArgs || args.Count > function.MaxArgs)
                throw new FormatException($"Wrong number of arguments for '{name}'.");
            return function.Fn(args.ToArray());
        }
        throw new FormatException($"Unexpected '{c}' at position {_pos + 1}.");
    }

    private double ParseNumber()
    {
        var start = _pos;
        while (_pos < _text.Length && (char.IsAsciiDigit(_text[_pos]) || _text[_pos] == '.')) _pos++;
        // optional exponent like 1e5 or 2.5E-3
        if (_pos < _text.Length && _text[_pos] is 'e' or 'E')
        {
            var save = _pos++;
            if (_pos < _text.Length && _text[_pos] is '+' or '-') _pos++;
            if (_pos < _text.Length && char.IsAsciiDigit(_text[_pos]))
                while (_pos < _text.Length && char.IsAsciiDigit(_text[_pos])) _pos++;
            else
                _pos = save; // it was the constant e, e.g. "2e" is not a number
        }
        var token = _text[start.._pos];
        if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            throw new FormatException($"'{token}' is not a valid number.");
        return value;
    }

    private void Enter()
    {
        if (++_depth > MaxDepth)
            throw new FormatException("The expression is nested too deeply.");
    }

    private void SkipWhitespace()
    {
        while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
    }

    private bool Accept(char c)
    {
        SkipWhitespace();
        if (_pos < _text.Length && _text[_pos] == c)
        {
            _pos++;
            return true;
        }
        return false;
    }

    private void Expect(char c)
    {
        if (!Accept(c))
            throw new FormatException(_pos < _text.Length
                ? $"Expected '{c}' at position {_pos + 1}."
                : $"Expected '{c}' at the end of the expression.");
    }
}
