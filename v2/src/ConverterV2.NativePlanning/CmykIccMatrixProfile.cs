using System.Buffers.Binary;

namespace ConverterV2.NativePlanning;

internal sealed class CmykIccMatrixProfile
{
    private const int HeaderBytes = 132;
    private const int SrgbSamples = 65_536;

    private static readonly double[,] SrgbD50Colorants =
    {
        {
            0.43603515625,
            0.2224884033203125,
            0.013916015625
        },
        {
            0.3851165771484375,
            0.7169036865234375,
            0.0970611572265625
        },
        {
            0.1430511474609375,
            0.06060791015625,
            0.7139129638671875
        }
    };

    private static readonly double[,] LinearSrgbToXyz =
        Transpose(SrgbD50Colorants);

    private static readonly double[,] XyzToLinearSrgb =
        Invert(LinearSrgbToXyz);

    private static readonly byte[] EncodedSrgb =
        BuildEncodedSrgbTable();

    private readonly double[] _redLinear;
    private readonly double[] _greenLinear;
    private readonly double[] _blueLinear;
    private readonly double _m00;
    private readonly double _m01;
    private readonly double _m02;
    private readonly double _m10;
    private readonly double _m11;
    private readonly double _m12;
    private readonly double _m20;
    private readonly double _m21;
    private readonly double _m22;

    private CmykIccMatrixProfile(
        CmykIccToneCurve redCurve,
        CmykIccToneCurve greenCurve,
        CmykIccToneCurve blueCurve,
        double redX,
        double redY,
        double redZ,
        double greenX,
        double greenY,
        double greenZ,
        double blueX,
        double blueY,
        double blueZ)
    {
        _redLinear = BuildDeviceLut(redCurve);
        _greenLinear = BuildDeviceLut(greenCurve);
        _blueLinear = BuildDeviceLut(blueCurve);
        var transform = Multiply(
            XyzToLinearSrgb,
            new[,]
            {
                { redX, greenX, blueX },
                { redY, greenY, blueY },
                { redZ, greenZ, blueZ }
            });
        _m00 = transform[0, 0];
        _m01 = transform[0, 1];
        _m02 = transform[0, 2];
        _m10 = transform[1, 0];
        _m11 = transform[1, 1];
        _m12 = transform[1, 2];
        _m20 = transform[2, 0];
        _m21 = transform[2, 1];
        _m22 = transform[2, 2];
    }

    public static bool TryParse(
        ReadOnlySpan<byte> profileBytes,
        out CmykIccMatrixProfile? profile)
    {
        profile = null;
        if (profileBytes.Length < HeaderBytes)
        {
            return false;
        }
        var declaredSize =
            BinaryPrimitives.ReadUInt32BigEndian(
                profileBytes[..4]);
        if (declaredSize < HeaderBytes ||
            declaredSize > (uint)profileBytes.Length)
        {
            return false;
        }
        var bytes = profileBytes[..(int)declaredSize];
        if (!bytes.Slice(36, 4).SequenceEqual("acsp"u8) ||
            !bytes.Slice(16, 4).SequenceEqual("RGB "u8) ||
            !bytes.Slice(20, 4).SequenceEqual("XYZ "u8))
        {
            return false;
        }
        var tagCount =
            BinaryPrimitives.ReadUInt32BigEndian(
                bytes.Slice(128, 4));
        var maximumTagCount =
            (uint)((bytes.Length - HeaderBytes) / 12);
        if (tagCount > maximumTagCount)
        {
            return false;
        }
        TagRange? redXyz = null;
        TagRange? greenXyz = null;
        TagRange? blueXyz = null;
        TagRange? redTrc = null;
        TagRange? greenTrc = null;
        TagRange? blueTrc = null;
        for (var index = 0; index < tagCount; index++)
        {
            var entry = bytes.Slice(
                HeaderBytes + (index * 12),
                12);
            var signature = entry[..4];
            var offset =
                BinaryPrimitives.ReadUInt32BigEndian(
                    entry.Slice(4, 4));
            var size =
                BinaryPrimitives.ReadUInt32BigEndian(
                    entry.Slice(8, 4));
            if (offset > (uint)bytes.Length ||
                size > (uint)bytes.Length - offset)
            {
                return false;
            }
            var range = new TagRange(
                (int)offset,
                (int)size);
            if (signature.SequenceEqual("rXYZ"u8))
            {
                redXyz ??= range;
            }
            else if (signature.SequenceEqual("gXYZ"u8))
            {
                greenXyz ??= range;
            }
            else if (signature.SequenceEqual("bXYZ"u8))
            {
                blueXyz ??= range;
            }
            else if (signature.SequenceEqual("rTRC"u8))
            {
                redTrc ??= range;
            }
            else if (signature.SequenceEqual("gTRC"u8))
            {
                greenTrc ??= range;
            }
            else if (signature.SequenceEqual("bTRC"u8))
            {
                blueTrc ??= range;
            }
        }
        if (redXyz is null ||
            greenXyz is null ||
            blueXyz is null ||
            redTrc is null ||
            greenTrc is null ||
            blueTrc is null)
        {
            return false;
        }
        if (!TryReadXyz(
                bytes.Slice(
                    redXyz.Value.Offset,
                    redXyz.Value.Size),
                out var redComponents) ||
            !TryReadXyz(
                bytes.Slice(
                    greenXyz.Value.Offset,
                    greenXyz.Value.Size),
                out var greenComponents) ||
            !TryReadXyz(
                bytes.Slice(
                    blueXyz.Value.Offset,
                    blueXyz.Value.Size),
                out var blueComponents) ||
            !CmykIccToneCurve.TryParse(
                bytes.Slice(
                    redTrc.Value.Offset,
                    redTrc.Value.Size),
                out var redCurve) ||
            !CmykIccToneCurve.TryParse(
                bytes.Slice(
                    greenTrc.Value.Offset,
                    greenTrc.Value.Size),
                out var greenCurve) ||
            !CmykIccToneCurve.TryParse(
                bytes.Slice(
                    blueTrc.Value.Offset,
                    blueTrc.Value.Size),
                out var blueCurve) ||
            redCurve is null ||
            greenCurve is null ||
            blueCurve is null)
        {
            return false;
        }
        profile = new CmykIccMatrixProfile(
            redCurve,
            greenCurve,
            blueCurve,
            redComponents[0],
            redComponents[1],
            redComponents[2],
            greenComponents[0],
            greenComponents[1],
            greenComponents[2],
            blueComponents[0],
            blueComponents[1],
            blueComponents[2]);
        return true;
    }

    public void TransformBgr(
        byte blue,
        byte green,
        byte red,
        out byte outputBlue,
        out byte outputGreen,
        out byte outputRed)
    {
        var linearRed = _redLinear[red];
        var linearGreen = _greenLinear[green];
        var linearBlue = _blueLinear[blue];
        outputRed = EncodeLinear(
            (_m00 * linearRed) +
            (_m01 * linearGreen) +
            (_m02 * linearBlue));
        outputGreen = EncodeLinear(
            (_m10 * linearRed) +
            (_m11 * linearGreen) +
            (_m12 * linearBlue));
        outputBlue = EncodeLinear(
            (_m20 * linearRed) +
            (_m21 * linearGreen) +
            (_m22 * linearBlue));
    }

    private static bool TryReadXyz(
        ReadOnlySpan<byte> tag,
        out double[] components)
    {
        components = [];
        if (tag.Length < 20 ||
            !tag[..4].SequenceEqual("XYZ "u8))
        {
            return false;
        }
        var values = new double[3];
        for (var index = 0; index < 3; index++)
        {
            var fixedValue =
                BinaryPrimitives.ReadInt32BigEndian(
                    tag.Slice(8 + (index * 4), 4));
            var value = fixedValue / 65536.0;
            if (!double.IsFinite(value) ||
                Math.Abs(value) > 16.0)
            {
                return false;
            }
            values[index] = value;
        }
        components = values;
        return true;
    }

    private static double[] BuildDeviceLut(
        CmykIccToneCurve curve)
    {
        var values = new double[256];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = Math.Clamp(
                curve.Evaluate(index / 255.0),
                0.0,
                1.0);
        }
        return values;
    }

    private static byte EncodeLinear(double value)
    {
        if (!(value > 0.0))
        {
            return 0;
        }
        if (value >= 1.0)
        {
            return 255;
        }
        var sample = (int)(
            (value * (SrgbSamples - 1)) +
            0.5);
        return EncodedSrgb[
            Math.Clamp(
                sample,
                0,
                SrgbSamples - 1)];
    }

    private static byte[] BuildEncodedSrgbTable()
    {
        var table = new byte[SrgbSamples];
        for (var index = 0; index < table.Length; index++)
        {
            var linear =
                index / (double)(SrgbSamples - 1);
            var encoded =
                linear <= 0.0031308
                    ? 12.92 * linear
                    : (1.055 *
                       Math.Pow(linear, 1.0 / 2.4)) -
                      0.055;
            table[index] = (byte)Math.Clamp(
                (int)Math.Floor(
                    (encoded * 255.0) +
                    0.5),
                0,
                255);
        }
        return table;
    }

    private static double[,] Multiply(
        double[,] left,
        double[,] right)
    {
        var result = new double[3, 3];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0;
                 column < 3;
                 column++)
            {
                result[row, column] =
                    (left[row, 0] * right[0, column]) +
                    (left[row, 1] * right[1, column]) +
                    (left[row, 2] * right[2, column]);
            }
        }
        return result;
    }

    private static double[,] Transpose(
        double[,] matrix)
    {
        var result = new double[3, 3];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0;
                 column < 3;
                 column++)
            {
                result[row, column] =
                    matrix[column, row];
            }
        }
        return result;
    }

    private static double[,] Invert(
        double[,] matrix)
    {
        var determinant =
            (matrix[0, 0] *
             ((matrix[1, 1] * matrix[2, 2]) -
              (matrix[1, 2] * matrix[2, 1]))) -
            (matrix[0, 1] *
             ((matrix[1, 0] * matrix[2, 2]) -
              (matrix[1, 2] * matrix[2, 0]))) +
            (matrix[0, 2] *
             ((matrix[1, 0] * matrix[2, 1]) -
              (matrix[1, 1] * matrix[2, 0])));
        return new[,]
        {
            {
                ((matrix[1, 1] * matrix[2, 2]) -
                 (matrix[1, 2] * matrix[2, 1])) /
                determinant,
                ((matrix[0, 2] * matrix[2, 1]) -
                 (matrix[0, 1] * matrix[2, 2])) /
                determinant,
                ((matrix[0, 1] * matrix[1, 2]) -
                 (matrix[0, 2] * matrix[1, 1])) /
                determinant
            },
            {
                ((matrix[1, 2] * matrix[2, 0]) -
                 (matrix[1, 0] * matrix[2, 2])) /
                determinant,
                ((matrix[0, 0] * matrix[2, 2]) -
                 (matrix[0, 2] * matrix[2, 0])) /
                determinant,
                ((matrix[0, 2] * matrix[1, 0]) -
                 (matrix[0, 0] * matrix[1, 2])) /
                determinant
            },
            {
                ((matrix[1, 0] * matrix[2, 1]) -
                 (matrix[1, 1] * matrix[2, 0])) /
                determinant,
                ((matrix[0, 1] * matrix[2, 0]) -
                 (matrix[0, 0] * matrix[2, 1])) /
                determinant,
                ((matrix[0, 0] * matrix[1, 1]) -
                 (matrix[0, 1] * matrix[1, 0])) /
                determinant
            }
        };
    }

    private readonly record struct TagRange(
        int Offset,
        int Size);
}
