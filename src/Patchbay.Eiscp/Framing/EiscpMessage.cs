namespace Patchbay.Eiscp.Framing;

internal record EiscpMessage(string Code, string Parameter)
{
    public const int CodeLength = 3;

    public static EiscpMessage Parse(string body)
    {
        if (body.Length < CodeLength)
            return new EiscpMessage(body, "");

        return new EiscpMessage(
            body[..CodeLength],
            body[CodeLength..]);
    }
}
