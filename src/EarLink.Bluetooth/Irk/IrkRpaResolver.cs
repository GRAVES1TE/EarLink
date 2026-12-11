using System.Security.Cryptography;

namespace EarLink.Bluetooth.Irk;

/// <summary>
/// Проверка BLE Resolvable Private Address (RPA) по Bluetooth Core Specification (Vol 3, Part H, 2.2.2):
/// hash == ah(IRK, prand) mod 2^24, где ah(k, r) = AES-128-ECB(k, 0^104 || r).
/// </summary>
public static class IrkRpaResolver
{
    /// <summary>
    /// Проверяет, является ли 48-битный BLE-адрес Resolvable Private Address (старшие два бита == 0b01).
    /// </summary>
    public static bool IsResolvablePrivateAddress(ulong bleAddress)
    {
        byte msb = (byte)((bleAddress >> 40) & 0xFF);
        return (msb & 0xC0) == 0x40;
    }

    /// <summary>
    /// Проверяет совпадение BLE-адреса с 16-байтным IRK в стандартном big-endian порядке спецификации Bluetooth.
    /// </summary>
    public static bool Matches(ulong bleAddress, ReadOnlySpan<byte> irkBigEndian)
    {
        if (irkBigEndian.Length != 16 || !IsResolvablePrivateAddress(bleAddress))
            return false;

        // prand — старшие 24 бита адреса (байты 5, 4, 3); hash — младшие 24 бита (байты 2, 1, 0).
        Span<byte> plaintext = stackalloc byte[16];
        plaintext.Clear();
        plaintext[13] = (byte)((bleAddress >> 40) & 0xFF);
        plaintext[14] = (byte)((bleAddress >> 32) & 0xFF);
        plaintext[15] = (byte)((bleAddress >> 24) & 0xFF);

        Span<byte> encrypted = stackalloc byte[16];
        using var aes = Aes.Create();
        aes.Key = irkBigEndian.ToArray();
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        aes.EncryptEcb(plaintext, encrypted, PaddingMode.None);

        byte expected2 = (byte)((bleAddress >> 16) & 0xFF);
        byte expected1 = (byte)((bleAddress >> 8) & 0xFF);
        byte expected0 = (byte)(bleAddress & 0xFF);

        return encrypted[13] == expected2
            && encrypted[14] == expected1
            && encrypted[15] == expected0;
    }

    /// <summary>
    /// Проверяет IRK в обоих порядках байт (big-endian и reversed/little-endian, как иногда хранит Windows BTHPORT).
    /// </summary>
    public static bool MatchesAnyByteOrder(ulong bleAddress, ReadOnlySpan<byte> irk16Bytes, out bool wasReversed)
    {
        wasReversed = false;
        if (irk16Bytes.Length != 16)
            return false;

        if (Matches(bleAddress, irk16Bytes))
            return true;

        Span<byte> reversed = stackalloc byte[16];
        for (int i = 0; i < 16; i++)
            reversed[i] = irk16Bytes[15 - i];

        if (Matches(bleAddress, reversed))
        {
            wasReversed = true;
            return true;
        }

        return false;
    }
}
