using System.Buffers.Binary;

namespace ConverterV2.NativePlanning;

internal sealed class CmykIccToneCurve
{
    private const int MaximumCurveEntries = 65_536;

    private readonly Kind _kind;
    private readonly double _gamma;
    private readonly double _a;
    private readonly double _b;
    private readonly double _c;
    private readonly double _d;
    private readonly double _e;
    private readonly double _f;
    private readonly double[]? _table;
    private readonly int _parametricType;

    private CmykIccToneCurve(
        Kind kind,
        double gamma = 1.0,
        double a = 0.0,
        double b = 0.0,
        double c = 0.0,
        double d = 0.0,
        double e = 0.0,
        double f = 0.0,
        double[]? table = null,
        int parametricType = 0)
    {
        _kind = kind;
        _gamma = gamma;
        _a = a;
        _b = b;
        _c = c;
        _d = d;
        _e = e;
        _f = f;
        _table = table;
        _parametricType = parametricType;
    }

    public static bool TryParse(
        ReadOnlySpan<byte> tag,
        out CmykIccToneCurve? curve)
    {
        curve = null;
        if (tag.Length < 12)
        {
            return false;
        }
        if (tag[..4].SequenceEqual("curv"u8))
        {
            return TryParseCurve(
                tag,
                out curve);
        }
        if (tag[..4].SequenceEqual("para"u8))
        {
            return TryParseParametric(
                tag,
                out curve);
        }
        return false;
    }

    public double Evaluate(double input)
    {
        var x = Math.Clamp(input, 0.0, 1.0);
        var value = _kind switch
        {
            Kind.Identity => x,
            Kind.Gamma =>
                x <= 0.0
                    ? 0.0
                    : Math.Pow(x, _gamma),
            Kind.Table => EvaluateTable(x),
            Kind.Parametric =>
                EvaluateParametric(x),
            _ => 0.0
        };
        return double.IsFinite(value)
            ? Math.Clamp(value, 0.0, 1.0)
            : 0.0;
    }

    private static bool TryParseCurve(
        ReadOnlySpan<byte> tag,
        out CmykIccToneCurve? curve)
    {
        curve = null;
        var count =
            BinaryPrimitives.ReadUInt32BigEndian(
                tag.Slice(8, 4));
        if (count == 0)
        {
            curve = new CmykIccToneCurve(
                Kind.Identity);
            return true;
        }
        if (count == 1)
        {
            if (tag.Length < 14)
            {
                return false;
            }
            var gamma =
                BinaryPrimitives.ReadUInt16BigEndian(
                    tag.Slice(12, 2)) /
                256.0;
            if (!(gamma > 0.0) ||
                !double.IsFinite(gamma))
            {
                return false;
            }
            curve = Math.Abs(gamma - 1.0) <= 1e-9
                ? new CmykIccToneCurve(Kind.Identity)
                : new CmykIccToneCurve(
                    Kind.Gamma,
                    gamma);
            return true;
        }
        if (count > MaximumCurveEntries)
        {
            return false;
        }
        var entryCount = (int)count;
        var requiredBytes = 12L + (entryCount * 2L);
        if (requiredBytes > tag.Length)
        {
            return false;
        }
        var table = new double[entryCount];
        for (var index = 0; index < entryCount; index++)
        {
            table[index] =
                BinaryPrimitives.ReadUInt16BigEndian(
                    tag.Slice(
                        12 + (index * 2),
                        2)) /
                65535.0;
        }
        curve = new CmykIccToneCurve(
            Kind.Table,
            table: table);
        return true;
    }

    private static bool TryParseParametric(
        ReadOnlySpan<byte> tag,
        out CmykIccToneCurve? curve)
    {
        curve = null;
        if (tag.Length < 12)
        {
            return false;
        }
        var functionType =
            BinaryPrimitives.ReadUInt16BigEndian(
                tag.Slice(8, 2));
        var parameterCount = functionType switch
        {
            0 => 1,
            1 => 3,
            2 => 4,
            3 => 5,
            4 => 7,
            _ => 0
        };
        if (parameterCount == 0 ||
            tag.Length < 12 + (parameterCount * 4))
        {
            return false;
        }
        Span<double> parameters =
            stackalloc double[parameterCount];
        for (var index = 0;
             index < parameterCount;
             index++)
        {
            parameters[index] =
                BinaryPrimitives.ReadInt32BigEndian(
                    tag.Slice(
                        12 + (index * 4),
                        4)) /
                65536.0;
        }
        var gamma = parameters[0];
        if (!(gamma > 0.0) ||
            !double.IsFinite(gamma))
        {
            return false;
        }
        if (functionType == 0)
        {
            curve = new CmykIccToneCurve(
                Kind.Gamma,
                gamma);
            return true;
        }
        var a = parameters[1];
        var b = parameters[2];
        if (!(a > 0.0) ||
            !double.IsFinite(b))
        {
            return false;
        }
        if (functionType is 1 or 2)
        {
            var c =
                functionType == 2
                    ? parameters[3]
                    : 0.0;
            var white = a + b;
            if (!double.IsFinite(white) ||
                white < 0.0 ||
                !double.IsFinite(c))
            {
                return false;
            }
            curve = new CmykIccToneCurve(
                Kind.Parametric,
                gamma,
                a,
                b,
                c,
                parametricType: functionType);
            return true;
        }
        var slope = parameters[3];
        var breakpoint = parameters[4];
        var offset = functionType == 4
            ? parameters[5]
            : 0.0;
        var lowOffset = functionType == 4
            ? parameters[6]
            : 0.0;
        if (!(slope >= 0.0) ||
            breakpoint is < 0.0 or > 1.0 ||
            !double.IsFinite(offset) ||
            !double.IsFinite(lowOffset) ||
            (a * breakpoint) + b < 0.0 ||
            a + b < 0.0)
        {
            return false;
        }
        curve = new CmykIccToneCurve(
            Kind.Parametric,
            gamma,
            a,
            b,
            slope,
            breakpoint,
            offset,
            lowOffset,
            parametricType: functionType);
        return true;
    }

    private double EvaluateTable(double x)
    {
        var table = _table!;
        var last = table.Length - 1;
        var position = x * last;
        var index = (int)position;
        if (index >= last)
        {
            return table[last];
        }
        var fraction = position - index;
        return table[index] +
            ((table[index + 1] - table[index]) *
             fraction);
    }

    private double EvaluateParametric(double x)
    {
        switch (_parametricType)
        {
            case 0:
                return Math.Pow(x, _gamma);
            case 1:
                return x >= -_b / _a
                    ? Math.Pow(
                        (_a * x) + _b,
                        _gamma)
                    : 0.0;
            case 2:
                return (x >= -_b / _a
                    ? Math.Pow(
                        (_a * x) + _b,
                        _gamma)
                    : 0.0) + _c;
            case 3:
                return x >= _d
                    ? Math.Pow(
                        (_a * x) + _b,
                        _gamma)
                    : _c * x;
            case 4:
                return x >= _d
                    ? Math.Pow(
                        (_a * x) + _b,
                        _gamma) + _e
                    : (_c * x) + _f;
            default:
                return 0.0;
        }
    }

    private enum Kind
    {
        Identity,
        Gamma,
        Table,
        Parametric
    }
}
