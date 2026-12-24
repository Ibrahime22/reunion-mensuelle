using System.Security.Cryptography;
using System.Text;

namespace ReunionMensuelle.Core;

/// <summary>
/// Codes à 6 chiffres qui changent toutes les 30 secondes (RFC 6238), comme Google Authenticator ou Microsoft Authenticator.
/// </summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string NouveauSecret() => Base32(RandomNumberGenerator.GetBytes(20));

    public static string Adresse(string secret, string compte, string emetteur) =>
        $"otpauth://totp/{Uri.EscapeDataString(emetteur)}:{Uri.EscapeDataString(compte)}?secret={secret}&issuer={Uri.EscapeDataString(emetteur)}&algorithm=SHA1&digits=6&period=30";

    public static long Compteur(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds() / 30;

    public static string Code(string secret, long compteur)
    {
        Span<byte> message = stackalloc byte[8];
        for (var i = 7; i >= 0; i--, compteur >>= 8) message[i] = (byte)(compteur & 0xFF);
        var h = HMACSHA1.HashData(DepuisBase32(secret), message);
        var o = h[^1] & 0x0F;
        var n = ((h[o] & 0x7F) << 24 | h[o + 1] << 16 | h[o + 2] << 8 | h[o + 3]) % 1_000_000;
        return n.ToString("000000", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Le compteur du code s'il est valable (période en cours, précédente ou suivante) et pas déjà utilisé, sinon null.</summary>
    public static long? Verifier(string secret, string code, DateTime utc, long dernierUtilise)
    {
        var donne = new string((code ?? "").Where(char.IsAsciiDigit).ToArray());
        if (donne.Length != 6) return null;
        var t = Compteur(utc);
        for (var k = t - 1; k <= t + 1; k++)
            if (k > dernierUtilise && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(secret, k)), Encoding.ASCII.GetBytes(donne)))
                return k;
        return null;
    }

    private static string Base32(byte[] octets)
    {
        var s = new StringBuilder();
        for (int i = 0, bits = 0, valeur = 0; i < octets.Length; i++)
        {
            valeur = valeur << 8 | octets[i];
            for (bits += 8; bits >= 5; bits -= 5) s.Append(Alphabet[valeur >> (bits - 5) & 31]);
            if (i == octets.Length - 1 && bits > 0) s.Append(Alphabet[valeur << (5 - bits) & 31]);
        }
        return s.ToString();
    }

    private static byte[] DepuisBase32(string texte)
    {
        var resultat = new List<byte>();
        int valeur = 0, bits = 0;
        foreach (var c in texte.ToUpperInvariant().TrimEnd('='))
        {
            var i = Alphabet.IndexOf(c);
            if (i < 0) continue;
            valeur = valeur << 5 | i;
            bits += 5;
            if (bits >= 8) { resultat.Add((byte)(valeur >> (bits - 8) & 0xFF)); bits -= 8; }
        }
        return [.. resultat];
    }
}
