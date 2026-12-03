using GlobalPayments.Server.Messages;

namespace GlobalPayments.Tests.Messages;

public class TransactionRecordTests
{
    [Test]
    public void TryParse_PaymentFromAsciiSample_GivesItsFourFields()
    {
        var isTransaction = TransactionRecord.TryParse("PAYMENT|12345|100.50|HRK", out var payment, out _);

        isTransaction.Should().BeTrue();
        payment!.TransactionType.Should().Be("PAYMENT");
        payment.TransactionId.Should().Be("12345");
        payment.Amount.Should().Be(100.50m);
        payment.Currency.Should().Be("HRK");
    }

    [Test]
    public void TryParse_CroatianLettersInTransactionId_AreAccepted()
    {
        var isTransaction = TransactionRecord.TryParse("UPLATA|ČĆŽŠĐ|100.50|HRK", out var uplata, out _);

        isTransaction.Should().BeTrue();
        uplata!.TransactionId.Should().Be("ČĆŽŠĐ");
    }

    [Test]
    [SetCulture("hr-HR")]
    public void TryParse_OnCroatianCulture_ReadsDotAsDecimalSeparator()
    {
        var isTransaction = TransactionRecord.TryParse("STORNO|žćčšđ|42.00|EUR", out var storno, out _);

        isTransaction.Should().BeTrue();
        storno!.Amount.Should().Be(42.00m);
    }

    [Test]
    public void TryParse_AmountWithTwoDecimals_KeepsBothDecimalPlaces()
    {
        TransactionRecord.TryParse("REFUND|98765|42.00|EUR", out var refund, out _);

        refund!.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be("42.00");
    }

    [TestCase("PAYMENT|12345|100.50", TransactionRejection.WrongFieldCount, TestName = "TryParse_ThreeFields_IsRejectedForFieldCount")]
    [TestCase("PAYMENT|12345|100.50|HRK|X", TransactionRejection.WrongFieldCount, TestName = "TryParse_FiveFields_IsRejectedForFieldCount")]
    [TestCase("END", TransactionRejection.WrongFieldCount, TestName = "TryParse_EndOfBatchMessage_IsRejectedForFieldCount")]
    [TestCase("|12345|100.50|HRK", TransactionRejection.TransactionTypeNotAlphanumeric, TestName = "TryParse_EmptyTransactionType_IsRejected")]
    [TestCase("PAY MENT|12345|100.50|HRK", TransactionRejection.TransactionTypeNotAlphanumeric, TestName = "TryParse_SpaceInTransactionType_IsRejected")]
    [TestCase("PAYMENT||100.50|HRK", TransactionRejection.TransactionIdNotAlphanumeric, TestName = "TryParse_EmptyTransactionId_IsRejected")]
    [TestCase("PAYMENT|12\u000045|100.50|HRK", TransactionRejection.TransactionIdNotAlphanumeric, TestName = "TryParse_NulCharacterInTransactionId_IsRejectedBeforeReachingPostgreSql")]
    [TestCase("PAYMENT|12345|abc|HRK", TransactionRejection.AmountNotDecimal, TestName = "TryParse_AmountNotANumber_IsRejected")]
    [TestCase("PAYMENT|12345|100,50|HRK", TransactionRejection.AmountNotDecimal, TestName = "TryParse_AmountWithDecimalComma_IsRejected")]
    [TestCase("PAYMENT|12345|1,000.50|HRK", TransactionRejection.AmountNotDecimal, TestName = "TryParse_AmountWithThousandsSeparator_IsRejected")]
    [TestCase("PAYMENT|12345||HRK", TransactionRejection.AmountNotDecimal, TestName = "TryParse_EmptyAmount_IsRejected")]
    [TestCase("PAYMENT|12345|100.50|HR", TransactionRejection.CurrencyNotThreeAlphanumericCharacters, TestName = "TryParse_TwoLetterCurrency_IsRejected")]
    [TestCase("PAYMENT|12345|100.50|HRKX", TransactionRejection.CurrencyNotThreeAlphanumericCharacters, TestName = "TryParse_FourLetterCurrency_IsRejected")]
    [TestCase("PAYMENT|12345|100.50|ČĆŽ", TransactionRejection.CurrencyNotThreeAlphanumericCharacters, TestName = "TryParse_NonAsciiCurrency_IsRejected")]
    public void TryParse_InvalidMessage_IsRejectedWithReason(string decodedMessage, TransactionRejection expectedRejection)
    {
        var isTransaction = TransactionRecord.TryParse(decodedMessage, out _, out var rejection);

        isTransaction.Should().BeFalse();
        rejection.Should().Be(expectedRejection);
    }
}
