namespace GlobalPayments.Tests;

public class SampleInputFileTests
{
    private const string AsciiSampleInputFromAssignment =
        "00 18 50 41 59 4D 45 4E 54 7C 31 32 33 34 35 7C 31 30 30 2E 35 30 7C 48 52 4B " +
        "00 16 52 45 46 55 4E 44 7C 39 38 37 36 35 7C 34 32 2E 30 30 7C 45 55 52 " +
        "00 03 45 4E 44";

    private const string CroatianSampleInputEncodedAsIso88592 =
        "00 17 55 50 4C 41 54 41 7C C8 C6 AE A9 D0 7C 31 30 30 2E 35 30 7C 48 52 4B " +
        "00 16 53 54 4F 52 4E 4F 7C BE E6 E8 B9 F0 7C 34 32 2E 30 30 7C 45 55 52 " +
        "00 04 4B 52 41 4A";

    /// <summary>
    /// The samples are the reference for every end-to-end check, so a copy altered by an editor or by Git line-ending
    /// conversion must be noticed here instead of showing up as a confusing protocol failure.
    /// </summary>
    [TestCase("sample-input-ascii.bin", AsciiSampleInputFromAssignment, TestName = "AsciiSampleInput_HasTheBytesFromTheAssignment")]
    [TestCase("sample-input-hr.bin", CroatianSampleInputEncodedAsIso88592, TestName = "CroatianSampleInput_IsEncodedAsIso88592")]
    public void SampleInput_HasExpectedBytes(string sampleFileName, string expectedBytesAsHex)
    {
        var sampleFilePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", sampleFileName);
        var expectedHexWithoutSpaces = expectedBytesAsHex.Replace(" ", "");
        var expectedBytes = Convert.FromHexString(expectedHexWithoutSpaces);

        var sampleBytes = File.ReadAllBytes(sampleFilePath);

        sampleBytes.Should().Equal(expectedBytes);
    }
}
