namespace Patchbay.HomeConnect.OAuth;

public sealed record AuthorizationCode(string Code, string? State);
