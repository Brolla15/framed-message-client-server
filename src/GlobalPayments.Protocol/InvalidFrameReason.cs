namespace GlobalPayments.Protocol;

/// <summary>
/// Which framing rule was broken, so callers and tests can tell the cases apart without reading the message text.
/// </summary>
public enum InvalidFrameReason
{
    TruncatedHeader,
    TruncatedPayload,
    ZeroLengthPayload,
    PayloadTooLong,
}
