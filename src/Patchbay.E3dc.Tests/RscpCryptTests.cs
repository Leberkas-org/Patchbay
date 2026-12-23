using Patchbay.E3dc.Protocol;
using Xunit;

namespace Patchbay.E3dc.Tests;

public class RscpCryptTests
{
    [Fact]
    public void Key_is_password_padded_with_0xFF_to_32_bytes()
    {
        var key = RscpCrypt.DeriveKey("abc");
        Assert.Equal(32, key.Length);
        Assert.Equal((byte)'a', key[0]);
        Assert.Equal((byte)'b', key[1]);
        Assert.Equal((byte)'c', key[2]);
        Assert.All(key[3..].ToArray(), b => Assert.Equal(0xFF, b));
    }

    [Fact]
    public void Key_truncates_at_32_bytes()
    {
        var longPassword = new string('x', 40);
        var key = RscpCrypt.DeriveKey(longPassword);
        Assert.Equal(32, key.Length);
    }

    [Fact]
    public void Encrypt_then_decrypt_roundtrips()
    {
        var crypt = new RscpCrypt("testpassword");
        var plaintext = new byte[64];
        for (int i = 0; i < plaintext.Length; i++) plaintext[i] = (byte)(i & 0xFF);

        var encrypted = crypt.Encrypt(plaintext);
        Assert.NotEqual(plaintext, encrypted);
        Assert.Equal(64, encrypted.Length);

        var decrypted = crypt.Decrypt(encrypted);
        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Encrypt_pads_to_32_byte_boundary()
    {
        var crypt = new RscpCrypt("test");
        var plaintext = new byte[10];
        var encrypted = crypt.Encrypt(plaintext);
        Assert.Equal(0, (encrypted.Length % 32));
    }

    [Fact]
    public void Separate_encrypt_decrypt_instances_with_same_key_roundtrip()
    {
        var encryptor = new RscpCrypt("shared");
        var decryptor = new RscpCrypt("shared");

        var plaintext = new byte[64];
        new Random(42).NextBytes(plaintext);

        var encrypted = encryptor.Encrypt(plaintext);
        var decrypted = decryptor.Decrypt(encrypted);
        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void IV_chains_across_multiple_encryptions()
    {
        var crypt1 = new RscpCrypt("test");
        var crypt2 = new RscpCrypt("test");

        var block1 = new byte[32];
        var block2 = new byte[32];
        block1[0] = 0xAA;
        block2[0] = 0xBB;

        var enc1 = crypt1.Encrypt(block1);
        var enc2 = crypt1.Encrypt(block2);

        var enc1b = crypt2.Encrypt(block1);
        var enc2b = crypt2.Encrypt(block2);

        Assert.Equal(enc1b, enc1);
        Assert.Equal(enc2b, enc2);
    }
}
