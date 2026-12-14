using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class PythonMersenneTwisterTests
{
    [Theory]
    [InlineData(0L, 3626764237L, 0.8444218515250481)]
    [InlineData(1L, 577090037L, 0.13436424411240122)]
    [InlineData(3L, 1022050301L, 0.23796462709189137)]
    [InlineData(-1L, 577090037L, 0.13436424411240122)]
    [InlineData(
        1099511627776L,
        445128065L,
        0.1036394562812375)]
    public void Sequence_matches_python_random(
        long seed,
        long expectedUInt32,
        double expectedDouble)
    {
        var integerRandom =
            new PythonMersenneTwister(seed);
        var doubleRandom =
            new PythonMersenneTwister(seed);

        Assert.Equal(
            (uint)expectedUInt32,
            integerRandom.NextUInt32());
        Assert.Equal(
            expectedDouble,
            doubleRandom.NextDouble(),
            15);
    }
}
