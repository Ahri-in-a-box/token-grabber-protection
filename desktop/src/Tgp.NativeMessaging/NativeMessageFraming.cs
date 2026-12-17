using System.Buffers.Binary;
using System.Text.Json;
using Tgp.Core;

namespace Tgp.NativeMessaging;

/// <summary>
/// Encodage du protocole Native Messaging de Chrome : chaque message est un
/// préfixe de longueur de 4 octets en <b>little-endian</b> suivi du corps JSON
/// encodé en UTF-8.
/// <para>100% portable : opère sur des <see cref="Stream"/> injectables.</para>
/// </summary>
public static class NativeMessageFraming
{
    /// <summary>
    /// Garde-fou d'allocation. Chrome plafonne à 1 Mo les messages envoyés par
    /// l'hôte natif ; on tolère plus large mais on refuse l'absurde.
    /// </summary>
    public const int MaxMessageBytes = 64 * 1024 * 1024;

    /// <summary>Sérialise puis encadre un message en octets (préfixe + JSON UTF-8).</summary>
    public static byte[] Encode<T>(T message, JsonSerializerOptions? options = null)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(message, options ?? TgpJson.Options);
        var framed = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(framed.AsSpan(0, 4), payload.Length);
        payload.CopyTo(framed, 4);
        return framed;
    }

    /// <summary>
    /// Variante non générique : sérialise selon le <b>type d'exécution</b> de
    /// l'objet. Indispensable pour les hiérarchies polymorphes (ex.
    /// <c>DesktopCommand</c>) où le type statique de l'appelant n'exposerait que
    /// les propriétés de la classe de base.
    /// </summary>
    public static byte[] Encode(object message, JsonSerializerOptions? options = null)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(
            message, message.GetType(), options ?? TgpJson.Options);
        var framed = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(framed.AsSpan(0, 4), payload.Length);
        payload.CopyTo(framed, 4);
        return framed;
    }

    /// <summary>Écrit un message encadré, sérialisé selon son type d'exécution.</summary>
    public static async Task WriteMessageAsync(
        Stream output, object message, JsonSerializerOptions? options, CancellationToken ct)
    {
        byte[] framed = Encode(message, options);
        await output.WriteAsync(framed, ct).ConfigureAwait(false);
        await output.FlushAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Décode un bloc encadré (préfixe + JSON) en un objet de type <typeparamref name="T"/>.</summary>
    public static T? Decode<T>(ReadOnlySpan<byte> framed, JsonSerializerOptions? options = null)
    {
        if (framed.Length < 4)
            throw new InvalidDataException("Message tronqué : préfixe de longueur manquant.");

        int length = BinaryPrimitives.ReadInt32LittleEndian(framed[..4]);
        if (length < 0 || length > framed.Length - 4)
            throw new InvalidDataException($"Longueur de message invalide : {length}.");

        return JsonSerializer.Deserialize<T>(framed.Slice(4, length), options ?? TgpJson.Options);
    }

    /// <summary>Écrit un message encadré sur le flux de sortie.</summary>
    public static async Task WriteMessageAsync<T>(
        Stream output, T message, JsonSerializerOptions? options = null, CancellationToken ct = default)
    {
        byte[] framed = Encode(message, options);
        await output.WriteAsync(framed, ct).ConfigureAwait(false);
        await output.FlushAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Lit le prochain message encadré. Renvoie son corps JSON (octets UTF-8),
    /// ou <c>null</c> à la fin du flux (fermeture propre côté extension).
    /// </summary>
    public static async Task<byte[]?> ReadMessageAsync(Stream input, CancellationToken ct = default)
    {
        byte[] header = new byte[4];
        int read = await ReadExactlyOrEofAsync(input, header, ct).ConfigureAwait(false);
        if (read == 0) return null;               // EOF propre.
        if (read < 4) throw new InvalidDataException("Préfixe de longueur incomplet.");

        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length < 0 || length > MaxMessageBytes)
            throw new InvalidDataException($"Longueur de message invalide : {length}.");

        byte[] payload = new byte[length];
        if (length > 0)
        {
            int got = await ReadExactlyOrEofAsync(input, payload, ct).ConfigureAwait(false);
            if (got < length)
                throw new InvalidDataException("Corps de message tronqué.");
        }
        return payload;
    }

    /// <summary>
    /// Lit jusqu'à remplir <paramref name="buffer"/>. Renvoie le nombre d'octets
    /// lus ; 0 si le flux est fermé avant le moindre octet (EOF propre).
    /// </summary>
    private static async Task<int> ReadExactlyOrEofAsync(Stream input, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await input.ReadAsync(buffer.AsMemory(total), ct).ConfigureAwait(false);
            if (n == 0) break;
            total += n;
        }
        return total;
    }
}
