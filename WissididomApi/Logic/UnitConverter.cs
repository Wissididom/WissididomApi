namespace WissididomApi.Logic;

public static class UnitConverter
{
    private enum Kind { Length, Mass, Volume, Speed, Temperature, Data }

    /// <param name="Factor">Multiply by this to get the base unit of the kind (m, kg, l, m/s, B).</param>
    private sealed record Unit(string Symbol, Kind Kind, double Factor);

    private static readonly Dictionary<string, Unit> Units = new(StringComparer.OrdinalIgnoreCase);

    static UnitConverter()
    {
        void Add(Kind kind, double factor, string symbol, params string[] aliases)
        {
            var unit = new Unit(symbol, kind, factor);
            foreach (var name in aliases.Prepend(symbol))
                Units[name] = unit;
        }

        Add(Kind.Length, 0.001, "mm", "millimeter", "millimeters", "millimetre", "millimetres");
        Add(Kind.Length, 0.01, "cm", "centimeter", "centimeters", "centimetre", "centimetres");
        Add(Kind.Length, 1, "m", "meter", "meters", "metre", "metres");
        Add(Kind.Length, 1000, "km", "kilometer", "kilometers", "kilometre", "kilometres");
        Add(Kind.Length, 0.0254, "in", "inch", "inches", "\"");
        Add(Kind.Length, 0.3048, "ft", "foot", "feet", "'");
        Add(Kind.Length, 0.9144, "yd", "yard", "yards");
        Add(Kind.Length, 1609.344, "mi", "mile", "miles");
        Add(Kind.Length, 1852, "nmi", "nauticalmile", "nauticalmiles");

        Add(Kind.Mass, 0.000001, "mg", "milligram", "milligrams");
        Add(Kind.Mass, 0.001, "g", "gram", "grams");
        Add(Kind.Mass, 1, "kg", "kilogram", "kilograms", "kilo", "kilos");
        Add(Kind.Mass, 1000, "t", "tonne", "tonnes");
        Add(Kind.Mass, 0.028349523125, "oz", "ounce", "ounces");
        Add(Kind.Mass, 0.45359237, "lb", "lbs", "pound", "pounds");
        Add(Kind.Mass, 6.35029318, "st", "stone", "stones");

        Add(Kind.Volume, 0.001, "ml", "milliliter", "milliliters", "millilitre", "millilitres");
        Add(Kind.Volume, 0.01, "cl", "centiliter", "centiliters");
        Add(Kind.Volume, 0.1, "dl", "deciliter", "deciliters");
        Add(Kind.Volume, 1, "l", "liter", "liters", "litre", "litres");
        Add(Kind.Volume, 0.00492892159375, "tsp", "teaspoon", "teaspoons");
        Add(Kind.Volume, 0.01478676478125, "tbsp", "tablespoon", "tablespoons");
        Add(Kind.Volume, 0.0295735295625, "floz", "fluidounce", "fluidounces");
        Add(Kind.Volume, 0.2365882365, "cup", "cups");
        Add(Kind.Volume, 0.473176473, "pt", "pint", "pints");
        Add(Kind.Volume, 0.946352946, "qt", "quart", "quarts");
        Add(Kind.Volume, 3.785411784, "gal", "gallon", "gallons");

        Add(Kind.Speed, 1, "m/s", "ms", "mps");
        Add(Kind.Speed, 1 / 3.6, "km/h", "kmh", "kph");
        Add(Kind.Speed, 0.44704, "mph");
        Add(Kind.Speed, 1852 / 3600.0, "kn", "knot", "knots", "kt");

        Add(Kind.Temperature, 1, "°C", "c", "celsius", "degc");
        Add(Kind.Temperature, 1, "°F", "f", "fahrenheit", "degf");
        Add(Kind.Temperature, 1, "K", "kelvin");

        Add(Kind.Data, 1, "B", "byte", "bytes");
        Add(Kind.Data, 1e3, "kB", "kilobyte", "kilobytes");
        Add(Kind.Data, 1e6, "MB", "megabyte", "megabytes");
        Add(Kind.Data, 1e9, "GB", "gigabyte", "gigabytes");
        Add(Kind.Data, 1e12, "TB", "terabyte", "terabytes");
        Add(Kind.Data, 1024, "KiB", "kibibyte", "kibibytes");
        Add(Kind.Data, 1024.0 * 1024, "MiB", "mebibyte", "mebibytes");
        Add(Kind.Data, 1024.0 * 1024 * 1024, "GiB", "gibibyte", "gibibytes");
        Add(Kind.Data, 1024.0 * 1024 * 1024 * 1024, "TiB", "tebibyte", "tebibytes");
    }

    /// <summary>Converts a value. Returns the result and the canonical symbols of both units.</summary>
    /// <exception cref="ArgumentException">Unknown unit or incompatible units.</exception>
    public static (double Result, string From, string To) Convert(double value, string from, string to)
    {
        var fromUnit = Find(from);
        var toUnit = Find(to);
        if (fromUnit.Kind != toUnit.Kind)
            throw new ArgumentException($"Can't convert {fromUnit.Kind.ToString().ToLowerInvariant()} ({fromUnit.Symbol}) " +
                                        $"to {toUnit.Kind.ToString().ToLowerInvariant()} ({toUnit.Symbol}).");
        var result = fromUnit.Kind == Kind.Temperature
            ? FromKelvin(ToKelvin(value, fromUnit.Symbol), toUnit.Symbol)
            : value * fromUnit.Factor / toUnit.Factor;
        return (result, fromUnit.Symbol, toUnit.Symbol);
    }

    private static Unit Find(string name)
    {
        if (Units.TryGetValue(name.Trim().Replace(" ", ""), out var unit))
            return unit;
        throw new ArgumentException($"Unknown unit '{name}'.");
    }

    private static double ToKelvin(double value, string symbol) => symbol switch
    {
        "°C" => value + 273.15,
        "°F" => (value - 32) * 5 / 9 + 273.15,
        _ => value,
    };

    private static double FromKelvin(double kelvin, string symbol) => symbol switch
    {
        "°C" => kelvin - 273.15,
        "°F" => (kelvin - 273.15) * 9 / 5 + 32,
        _ => kelvin,
    };
}
