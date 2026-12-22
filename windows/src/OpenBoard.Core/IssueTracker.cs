namespace OpenBoard.Core;

/// Links from a work item's issue key to the issue in an outside tracker such as Jira.
public static class IssueTracker
{
    /// The address of an issue: the tracker's address from Settings, `/browse/`, and the key. So
    /// `https://jira.example.com` and `EVMP-1` give `https://jira.example.com/browse/EVMP-1`.
    /// Null when there is no key, or no tracker address that is an http or https one.
    public static string? Link(string? trackerUrl, string? issueKey)
    {
        var key = (issueKey ?? "").Trim();
        var root = Normalized(trackerUrl);
        if (key.Length == 0 || root.Length == 0) return null;
        if (!Uri.TryCreate(root, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return null;
        return $"{root}/browse/{Uri.EscapeDataString(key)}";
    }

    /// A tracker address as it is saved: trimmed, without the slashes at its end.
    public static string Normalized(string? trackerUrl) => (trackerUrl ?? "").Trim().TrimEnd('/');
}
