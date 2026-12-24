using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReunionMensuelle.Core;

/// <summary>
/// Notifications Web Push (RFC 8030, 8291, 8292) sans bibliothèque externe : le message est chiffré pour
/// l'appareil (seul lui peut le lire) et signé avec la clé VAPID du serveur.
/// </summary>
public static class Push
{
    public static string Base64Url(ReadOnlySpan<byte> octets) => Convert.ToBase64String(octets).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] DepuisBase64Url(string texte)
    {
        var t = texte.Trim().Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(t + new string('=', (4 - t.Length % 4) % 4));
    }

    /// <summary>Clé publique P-256 non compressée (65 octets : 0x04 || X || Y).</summary>
    public static byte[] ClePublique(ECParameters p) => [0x04, .. p.Q.X!, .. p.Q.Y!];

    private static ECParameters DepuisPublique(byte[] cle)
    {
        if (cle is not [0x04, ..] || cle.Length != 65) throw new ArgumentException("Clé publique P-256 attendue.");
        return new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = cle[1..33], Y = cle[33..] } };
    }

    /// <summary>
    /// Chiffre un message pour un abonnement (codage « aes128gcm », RFC 8291). p256dh et auth viennent du navigateur.
    /// La clé éphémère et le sel peuvent être imposés pour les essais.
    /// </summary>
    public static byte[] Chiffrer(byte[] message, byte[] p256dh, byte[] auth, ECDiffieHellman? ephemere = null, byte[]? sel = null)
    {
        using var serveur = ephemere ?? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var appareil = ECDiffieHellman.Create(DepuisPublique(p256dh));
        var cleServeur = ClePublique(serveur.ExportParameters(false));
        var secret = serveur.DeriveRawSecretAgreement(appareil.PublicKey);

        byte[] info = [.. "WebPush: info\0"u8, .. p256dh, .. cleServeur];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth, info);
        sel ??= RandomNumberGenerator.GetBytes(16);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, sel, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, sel, "Content-Encoding: nonce\0"u8.ToArray());

        // Un seul enregistrement : le message suivi du délimiteur 0x02 (dernier enregistrement).
        byte[] clair = [.. message, 0x02];
        var chiffre = new byte[clair.Length];
        var etiquette = new byte[16];
        using (var aes = new AesGcm(cek, 16)) aes.Encrypt(nonce, clair, chiffre, etiquette);

        const int tailleEnregistrement = 4096;
        if (clair.Length + 16 > tailleEnregistrement) throw new ArgumentException("Message trop long pour une notification.");
        byte[] entete = [.. sel, 0, 0, tailleEnregistrement >> 8 & 0xFF, tailleEnregistrement & 0xFF, (byte)cleServeur.Length, .. cleServeur];
        return [.. entete, .. chiffre, .. etiquette];
    }

    /// <summary>Déchiffre un message (côté appareil). Sert aux essais.</summary>
    public static byte[] Dechiffrer(byte[] corps, ECDiffieHellman appareil, byte[] auth)
    {
        var sel = corps[..16];
        var longueurCle = corps[20];
        var cleServeur = corps[21..(21 + longueurCle)];
        var donnees = corps[(21 + longueurCle)..];
        using var serveur = ECDiffieHellman.Create(DepuisPublique(cleServeur));
        var p256dh = ClePublique(appareil.ExportParameters(false));
        var secret = appareil.DeriveRawSecretAgreement(serveur.PublicKey);
        byte[] info = [.. "WebPush: info\0"u8, .. p256dh, .. cleServeur];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth, info);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, sel, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, sel, "Content-Encoding: nonce\0"u8.ToArray());
        var clair = new byte[donnees.Length - 16];
        using (var aes = new AesGcm(cek, 16)) aes.Decrypt(nonce, donnees[..^16], donnees[^16..], clair);
        var fin = Array.LastIndexOf(clair, (byte)0x02);
        return clair[..fin];
    }

    /// <summary>En-tête Authorization VAPID (RFC 8292) pour le service de notifications de cet abonnement.</summary>
    public static string Autorisation(ECDsa cleVapid, string endpoint, string sujet, DateTimeOffset maintenant)
    {
        var origine = new Uri(endpoint).GetLeftPart(UriPartial.Authority);
        var entete = Base64Url("""{"typ":"JWT","alg":"ES256"}"""u8);
        var corps = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = origine, ["exp"] = maintenant.AddHours(12).ToUnixTimeSeconds(), ["sub"] = sujet
        }));
        var signature = cleVapid.SignData(Encoding.ASCII.GetBytes($"{entete}.{corps}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"vapid t={entete}.{corps}.{Base64Url(signature)}, k={Base64Url(ClePublique(cleVapid.ExportParameters(false)))}";
    }
}
