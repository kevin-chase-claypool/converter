namespace ConverterV2.NativePlanning;

/// <summary>
/// Python-compatible MT19937 stream for migration seeds and point sampling.
/// </summary>
internal sealed class PythonMersenneTwister
{
    private const int StateSize = 624;
    private const int MiddleWord = 397;
    private const uint InitialSeed = 19650218U;
    private const uint MatrixA = 0x9908B0DFU;
    private const uint UpperMask = 0x80000000U;
    private const uint LowerMask = 0x7FFFFFFFU;

    private readonly uint[] state = new uint[StateSize];
    private int index = StateSize;

    public PythonMersenneTwister(long seed)
    {
        var magnitude =
            seed < 0
                ? (ulong)(-(seed + 1)) + 1UL
                : (ulong)seed;
        Span<uint> key = stackalloc uint[2];
        var keyLength = 0;
        do
        {
            key[keyLength++] = (uint)(magnitude & uint.MaxValue);
            magnitude >>= 32;
        }
        while (magnitude != 0UL);
        InitializeByArray(key[..keyLength]);
    }

    public uint NextUInt32()
    {
        if (index >= StateSize)
        {
            Twist();
        }
        var value = state[index++];
        value ^= value >> 11;
        value ^= (value << 7) & 0x9D2C5680U;
        value ^= (value << 15) & 0xEFC60000U;
        return value ^ (value >> 18);
    }

    public double NextDouble()
    {
        var high = NextUInt32() >> 5;
        var low = NextUInt32() >> 6;
        return ((high * 67108864.0) + low) *
            (1.0 / 9007199254740992.0);
    }

    public double Uniform(double minimum, double maximum)
    {
        return minimum + ((maximum - minimum) * NextDouble());
    }

    private void InitializeByArray(ReadOnlySpan<uint> key)
    {
        Initialize(InitialSeed);
        var i = 1;
        var j = 0;
        for (var remaining = Math.Max(StateSize, key.Length);
             remaining > 0;
             remaining--)
        {
            var previous = state[i - 1];
            state[i] = unchecked(
                (state[i] ^
                 ((previous ^ (previous >> 30)) * 1664525U)) +
                key[j] +
                (uint)j);
            i++;
            j++;
            if (i >= StateSize)
            {
                state[0] = state[StateSize - 1];
                i = 1;
            }
            if (j >= key.Length)
            {
                j = 0;
            }
        }
        for (var remaining = StateSize - 1;
             remaining > 0;
             remaining--)
        {
            var previous = state[i - 1];
            state[i] = unchecked(
                (state[i] ^
                 ((previous ^ (previous >> 30)) * 1566083941U)) -
                (uint)i);
            i++;
            if (i >= StateSize)
            {
                state[0] = state[StateSize - 1];
                i = 1;
            }
        }
        state[0] = 0x80000000U;
    }

    private void Initialize(uint seed)
    {
        state[0] = seed;
        for (var i = 1; i < StateSize; i++)
        {
            var previous = state[i - 1];
            state[i] = unchecked(
                (1812433253U *
                 (previous ^ (previous >> 30))) +
                (uint)i);
        }
    }

    private void Twist()
    {
        for (var i = 0; i < StateSize; i++)
        {
            var next =
                (i + 1) % StateSize;
            var middle =
                (i + MiddleWord) % StateSize;
            var value =
                (state[i] & UpperMask) |
                (state[next] & LowerMask);
            state[i] =
                state[middle] ^
                (value >> 1) ^
                ((value & 1U) != 0U
                    ? MatrixA
                    : 0U);
        }
        index = 0;
    }
}
