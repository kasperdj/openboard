using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace OpenBoard.Core;

/// An email dragged out of the new Outlook for Windows: what a work item made from it needs.
public sealed record DroppedEmail(string Subject, string ItemId, string Link);

/// Reads what the new Outlook for Windows puts on a drag, and makes the link that opens the email
/// again.
///
/// The new Outlook is Outlook on the web in a WebView, so a dragged email is not a file: it arrives
/// in Chromium's custom-data format, a pickle of (type, value) pairs. Outlook writes one pair (the
/// type was `maillistrow` and, for another drag, a name starting with `mu`) whose value is JSON with
/// the dragged rows in parallel arrays: `subjects`, `itemIds`, `latestItemIds`, `mailboxInfos`.
/// There is no sender, date, or body. None of this is documented by Microsoft, so every reader here
/// answers "no emails" rather than fail when the shape is not the one it knows.
public static class OutlookDrop
{
    /// The clipboard format name Chromium registers for custom drag data.
    public const string Format = "Chromium Web Custom MIME Data Format";

    // Outlook on the web for work and school accounts. Its old address, outlook.office.com, still
    // answers but sends the browser to the new one by way of a sign-in page that drops the path, so
    // a link there opens the inbox, not the message.
    private const string WorkHost = "outlook.cloud.microsoft";
    private const string OldWorkHost = "outlook.office.com";
    private const string PersonalHost = "outlook.live.com";
    private const string ReadPath = "/mail/deeplink/read/";
    private const int MaxPairs = 64;
    private const int MaxTitleLength = 200;

    /// The emails in a drag's custom data; empty when it holds none this reader understands.
    public static List<DroppedEmail> Parse(ReadOnlySpan<byte> pickle)
    {
        var emails = new List<DroppedEmail>();
        foreach (var value in Values(pickle)) emails.AddRange(Emails(value));
        return emails;
    }

    /// The address that opens an email in Outlook on the web. A work or school mailbox
    /// (`Office365`, and the default when the drag doesn't say) is on outlook.cloud.microsoft; any other
    /// provider is taken to be a personal one on outlook.live.com.
    public static string Link(string itemId, string? mailboxProvider = null)
    {
        var work = string.IsNullOrWhiteSpace(mailboxProvider) || mailboxProvider.Equals("Office365", StringComparison.OrdinalIgnoreCase);
        return $"https://{(work ? WorkHost : PersonalHost)}{ReadPath}{Uri.EscapeDataString(itemId)}";
    }

    /// Whether a link's target is one `Link` made (now, or with the old work address), so the app
    /// can show it as an email.
    public static bool IsEmailLink(string? target) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (IsHost(uri, WorkHost) || IsHost(uri, OldWorkHost) || IsHost(uri, PersonalHost))
        && uri.AbsolutePath.StartsWith(ReadPath, StringComparison.OrdinalIgnoreCase)
        && uri.AbsolutePath.Length > ReadPath.Length;

    /// The address to open for a stored email link: links saved with the old work address go to the
    /// new one, where they open the message. Anything else comes back as it is.
    public static string Openable(string link)
    {
        if (!IsEmailLink(link) || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || !IsHost(uri, OldWorkHost)) return link;
        return new UriBuilder(uri) { Host = WorkHost }.Uri.AbsoluteUri;
    }

    private static bool IsHost(Uri uri, string host) => uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase);

    /// A work item title from an email subject: one line, trimmed, never empty.
    public static string Title(string? subject)
    {
        var words = (subject ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var title = string.Join(' ', words);
        if (title.Length == 0) return "(no subject)";
        return title.Length <= MaxTitleLength ? title : title[..(MaxTitleLength - 1)].TrimEnd() + "…";
    }

    /// The value of every pair in the pickle: a payload size, a pair count, then for each pair two
    /// UTF-16 strings, each a character count and its characters padded to four bytes.
    private static List<string> Values(ReadOnlySpan<byte> pickle)
    {
        var values = new List<string>();
        var offset = 4;
        if (!TryCount(pickle, ref offset, out var pairs) || pairs > MaxPairs) return values;
        for (var pair = 0; pair < pairs; pair++)
        {
            if (!TryText(pickle, ref offset, out _) || !TryText(pickle, ref offset, out var value)) break;
            values.Add(value);
        }
        return values;
    }

    private static bool TryCount(ReadOnlySpan<byte> bytes, ref int offset, out int count)
    {
        count = 0;
        if (offset < 0 || offset > bytes.Length - 4) return false;
        var read = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4));
        if (read > int.MaxValue / 2) return false;
        count = (int)read;
        offset += 4;
        return true;
    }

    private static bool TryText(ReadOnlySpan<byte> bytes, ref int offset, out string text)
    {
        text = "";
        if (!TryCount(bytes, ref offset, out var characters)) return false;
        var size = characters * 2;
        if (size > bytes.Length - offset) return false;
        text = Encoding.Unicode.GetString(bytes.Slice(offset, size));
        offset += size;
        if (offset % 4 != 0) offset += 4 - offset % 4;
        return true;
    }

    private static List<DroppedEmail> Emails(string value)
    {
        var emails = new List<DroppedEmail>();
        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return emails;
            var ids = Texts(root, "itemIds");
            // In a conversation row the newest message has its own id; that is the one to open.
            var latest = Texts(root, "latestItemIds");
            var subjects = Texts(root, "subjects");
            var provider = Provider(root);
            for (var index = 0; index < ids.Count; index++)
            {
                var id = index < latest.Count && latest[index].Length > 0 ? latest[index] : ids[index];
                if (id.Length == 0) continue;
                var subject = index < subjects.Count ? subjects[index] : "";
                emails.Add(new DroppedEmail(Title(subject), id, Link(id, provider)));
            }
        }
        catch (JsonException)
        {
            // Not JSON: some other page's drag data.
        }
        return emails;
    }

    private static List<string> Texts(JsonElement root, string name)
    {
        var texts = new List<string>();
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array) return texts;
        foreach (var item in array.EnumerateArray())
        {
            texts.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : "");
        }
        return texts;
    }

    private static string? Provider(JsonElement root)
    {
        if (root.TryGetProperty("mailboxInfos", out var infos) && infos.ValueKind == JsonValueKind.Array)
        {
            foreach (var info in infos.EnumerateArray())
            {
                if (ProviderOf(info) is { } provider) return provider;
            }
        }
        if (root.TryGetProperty("itemData", out var data) && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("mailboxInfo", out var single))
        {
            return ProviderOf(single);
        }
        return null;
    }

    private static string? ProviderOf(JsonElement info) =>
        info.ValueKind == JsonValueKind.Object
        && info.TryGetProperty("mailboxProvider", out var provider)
        && provider.ValueKind == JsonValueKind.String
            ? provider.GetString()
            : null;
}
