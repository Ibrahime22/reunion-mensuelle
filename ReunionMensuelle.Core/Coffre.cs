using System.Security.Cryptography;
using System.Text;

namespace ReunionMensuelle.Core;

/// <summary>
/// Chiffre les sauvegardes qui quittent le serveur (AES-256-GCM, clé tirée d'une phrase secrète).
/// Sans la phrase, une copie volée est illisible. Format : « TSAV1 » | sel (16) | nonce (12) | étiquette (16) | données.
/// </summary>
public static class Coffre
{
    private static readonly byte[] Signature = "TSAV1"u8.ToArray();
    private const int Iterations = 210_000;

    public static bool EstChiffre(byte[] donnees) => donnees.AsSpan().StartsWith(Signature);

    public static byte[] Chiffrer(byte[] donnees, string phrase)
    {
        var sel = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var chiffre = new byte[donnees.Length];
        var etiquette = new byte[16];
        using (var aes = new AesGcm(Cle(phrase, sel), 16)) aes.Encrypt(nonce, donnees, chiffre, etiquette, Signature);
        return [.. Signature, .. sel, .. nonce, .. etiquette, .. chiffre];
    }

    public static byte[] Dechiffrer(byte[] donnees, string phrase)
    {
        if (!EstChiffre(donnees) || donnees.Length < 49) throw new ErreurMetier("Ce fichier n'est pas une sauvegarde chiffrée.");
        var (sel, nonce, etiquette) = (donnees[5..21], donnees[21..33], donnees[33..49]);
        var clair = new byte[donnees.Length - 49];
        try
        {
            using var aes = new AesGcm(Cle(phrase, sel), 16);
            aes.Decrypt(nonce, donnees[49..], etiquette, clair, Signature);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new ErreurMetier("Cette sauvegarde a été chiffrée avec une autre phrase secrète, ou le fichier est abîmé.");
        }
        return clair;
    }

    private static byte[] Cle(string phrase, byte[] sel) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(phrase), sel, Iterations, HashAlgorithmName.SHA256, 32);
}
