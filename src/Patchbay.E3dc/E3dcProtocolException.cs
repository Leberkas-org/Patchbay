namespace Patchbay.E3dc;

/// <summary>
/// A frame from the E3DC failed its checks. Over TCP this means the RSCP key does not match the one set on the device.
/// The connection closes and does not retry; it is reported like <see cref="E3dcAuthenticationException"/>.
/// </summary>
public sealed class E3dcProtocolException(string message, Exception? inner = null) : Exception(message, inner);
