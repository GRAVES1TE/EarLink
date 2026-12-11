using System.Security.Cryptography;
using EarLink.Bluetooth.Irk;

namespace EarLink.Tests;

public sealed class IrkRpaResolverTests
{
    [Fact]
    public void Matches_ValidRpaGeneratedFromIrk_ReturnsTrue()
    {
        // Формируем валидный RPA по Bluetooth Core Spec ah(k, r)
        byte[] irk = Convert.FromHexString("EC0234A357C8AD05341010A60A397D9B");
        byte[] prand = [0x40, 0x12, 0x34]; // старшие 2 бита = 0b01 -> RPA

        byte[] plaintext = new byte[16];
        plaintext[13] = prand[0];
        plaintext[14] = prand[1];
        plaintext[15] = prand[2];

        byte[] hashBlock = new byte[16];
        using (var aes = Aes.Create())
        {
            aes.Key = irk;
            aes.EncryptEcb(plaintext, hashBlock, PaddingMode.None);
        }

        ulong rpa =
            ((ulong)prand[0] << 40) |
            ((ulong)prand[1] << 32) |
            ((ulong)prand[2] << 24) |
            ((ulong)hashBlock[13] << 16) |
            ((ulong)hashBlock[14] << 8) |
            hashBlock[15];

        Assert.True(IrkRpaResolver.IsResolvablePrivateAddress(rpa));
        Assert.True(IrkRpaResolver.Matches(rpa, irk));
        Assert.False(IrkRpaResolver.Matches(rpa ^ 1UL, irk));

        // Проверяем обратный порядок байт (little-endian из реестра Windows)
        byte[] reversedIrk = irk.Reverse().ToArray();
        Assert.True(IrkRpaResolver.MatchesAnyByteOrder(rpa, reversedIrk, out bool wasReversed));
        Assert.True(wasReversed);
    }

    [Fact]
    public void IsResolvablePrivateAddress_NonRpaPrefix_ReturnsFalse()
    {
        // Старшие два бита = 0b11 (Static Random Address), не RPA
        Assert.False(IrkRpaResolver.IsResolvablePrivateAddress(0xC01122334455UL));
        Assert.False(IrkRpaResolver.IsResolvablePrivateAddress(0x001122334455UL));
    }
}
