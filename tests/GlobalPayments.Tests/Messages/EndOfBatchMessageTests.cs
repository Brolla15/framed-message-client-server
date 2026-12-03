using GlobalPayments.Server.Messages;

namespace GlobalPayments.Tests.Messages;

public class EndOfBatchMessageTests
{
    [TestCase("END", true, TestName = "Matches_EnglishSampleClosingMessage_IsEndOfBatch")]
    [TestCase("KRAJ", true, TestName = "Matches_CroatianSampleClosingMessage_IsEndOfBatch")]
    [TestCase("end", false, TestName = "Matches_LowercaseEnd_IsNotEndOfBatch")]
    [TestCase("ENDX", false, TestName = "Matches_EndWithExtraCharacter_IsNotEndOfBatch")]
    [TestCase("PAYMENT|12345|100.50|HRK", false, TestName = "Matches_Transaction_IsNotEndOfBatch")]
    public void Matches_DecodedMessage_TellsWhetherItClosesTheBatch(string decodedMessage, bool expectedToCloseBatch)
    {
        var closesBatch = EndOfBatchMessage.Matches(decodedMessage);

        closesBatch.Should().Be(expectedToCloseBatch);
    }
}
