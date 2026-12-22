using System.Text;
using OpenBoard.Core;
using Xunit;

namespace OpenBoard.Core.Tests;

public class IssueTrackerTests
{
    [Fact]
    public void AnIssueKeyOpensItsIssueUnderBrowse()
    {
        Assert.Equal("https://jira.example.com/browse/EVMP-1", IssueTracker.Link("https://jira.example.com", "EVMP-1"));
        Assert.Equal("https://jira.example.com/browse/EVMP-1", IssueTracker.Link(" https://jira.example.com/ ", " EVMP-1 "));
        Assert.Equal("https://example.com/jira/browse/A%20B%2F1", IssueTracker.Link("https://example.com/jira//", "A B/1"));
    }

    [Fact]
    public void NoLinkWithoutAKeyOrAWebAddress()
    {
        Assert.Null(IssueTracker.Link("https://jira.example.com", ""));
        Assert.Null(IssueTracker.Link("https://jira.example.com", null));
        Assert.Null(IssueTracker.Link("", "EVMP-1"));
        Assert.Null(IssueTracker.Link(null, "EVMP-1"));
        Assert.Null(IssueTracker.Link("jira.example.com", "EVMP-1"));
        Assert.Null(IssueTracker.Link("file:///C:/issues", "EVMP-1"));
    }

    [Fact]
    public void TheModelReadsTheTrackerAddressFromSettings()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var model = temp.Model(settings);
        model.Destination = Destination.Project(model.Projects[0].Id);
        var task = model.Tasks[0] with { IssueKey = "EVMP-1" };
        Assert.Null(model.IssueLinkOf(task));
        settings.Set(SettingKey.IssueTrackerUrl, "https://jira.example.com");
        Assert.Equal("https://jira.example.com/browse/EVMP-1", model.IssueLinkOf(task));
        Assert.Null(model.IssueLinkOf(model.Tasks[0]));
        Assert.Contains(SettingEntry.Matching("jira"), entry => entry.Id == SettingKey.IssueTrackerUrl);
    }
}

public class OutlookDropTests
{
    /// Chromium's custom-data pickle: payload size, pair count, then each text as a character
    /// count and UTF-16 characters padded to four bytes.
    private static byte[] Pickle(params (string Type, string Value)[] pairs)
    {
        using var payload = new MemoryStream();
        payload.Write(BitConverter.GetBytes((uint)pairs.Length));
        foreach (var (type, value) in pairs)
        {
            foreach (var text in new[] { type, value })
            {
                payload.Write(BitConverter.GetBytes((uint)text.Length));
                payload.Write(Encoding.Unicode.GetBytes(text));
                while (payload.Length % 4 != 0) payload.WriteByte(0);
            }
        }
        using var pickle = new MemoryStream();
        pickle.Write(BitConverter.GetBytes((uint)payload.Length));
        payload.WriteTo(pickle);
        return pickle.ToArray();
    }

    // The shape the new Outlook for Windows put on a drag of one message, with made-up values.
    private const string OneMessage = """
        {"itemType":"maillistrow","rowKeys":["AQAAAAAAAQ0="],"tableViewId":"folderId:AAMk","tableListViewType":1,
         "subjects":["Quarterly numbers"],"haveIRM":[false],"sizes":[63945],
         "mailboxInfos":[{"type":"UserMailbox","mailboxProvider":"Office365","isExplicitLogon":false}],
         "latestItemIds":["AAkALgAA/abc+def="],"itemIds":["AAkALgAA/abc+def="],"nodeIds":[],
         "itemData":{"mailboxInfo":{"type":"UserMailbox","mailboxProvider":"Office365"}}}
        """;

    [Fact]
    public void ReadsADraggedMessage()
    {
        var emails = OutlookDrop.Parse(Pickle(("maillistrow", OneMessage)));
        var email = Assert.Single(emails);
        Assert.Equal("Quarterly numbers", email.Subject);
        Assert.Equal("AAkALgAA/abc+def=", email.ItemId);
        Assert.Equal("https://outlook.cloud.microsoft/mail/deeplink/read/AAkALgAA%2Fabc%2Bdef%3D", email.Link);
        Assert.True(OutlookDrop.IsEmailLink(email.Link));
    }

    [Fact]
    public void ReadsSeveralMessagesWhateverTheTypeIsCalled()
    {
        const string json = """{"subjects":["First","Second"],"itemIds":["id-1","id-2"],"latestItemIds":["id-1"]}""";
        var emails = OutlookDrop.Parse(Pickle(("text/plain", "not json"), ("multimaillistrows", json)));
        Assert.Equal(new[] { "First", "Second" }, emails.Select(email => email.Subject));
        Assert.Equal(new[] { "id-1", "id-2" }, emails.Select(email => email.ItemId));
    }

    [Fact]
    public void OpensTheNewestMessageOfAConversation()
    {
        const string json = """{"subjects":["Thread"],"itemIds":["conversation"],"latestItemIds":["newest"]}""";
        Assert.Equal("newest", Assert.Single(OutlookDrop.Parse(Pickle(("maillistrow", json)))).ItemId);
    }

    [Fact]
    public void AMessageWithoutASubjectStillGetsATitle()
    {
        const string json = """{"subjects":["  "],"itemIds":["id-1","id-2"]}""";
        var emails = OutlookDrop.Parse(Pickle(("maillistrow", json)));
        Assert.Equal(new[] { "(no subject)", "(no subject)" }, emails.Select(email => email.Subject));
    }

    [Fact]
    public void TitlesAreOneTrimmedLine()
    {
        Assert.Equal("Re: plan for Monday", OutlookDrop.Title("  Re: plan\r\n for\tMonday "));
        Assert.Equal("(no subject)", OutlookDrop.Title(null));
        var cut = OutlookDrop.Title(new string('a', 500));
        Assert.Equal(200, cut.Length);
        Assert.EndsWith("…", cut);
    }

    [Fact]
    public void OtherDragDataHoldsNoEmails()
    {
        Assert.Empty(OutlookDrop.Parse(Array.Empty<byte>()));
        Assert.Empty(OutlookDrop.Parse(new byte[] { 1, 2, 3 }));
        Assert.Empty(OutlookDrop.Parse(Pickle()));
        Assert.Empty(OutlookDrop.Parse(Pickle(("text/x-moz-url", "https://example.com"))));
        Assert.Empty(OutlookDrop.Parse(Pickle(("maillistrow", """["an","array"]"""))));
        Assert.Empty(OutlookDrop.Parse(Pickle(("maillistrow", """{"subjects":["No ids"]}"""))));
        Assert.Empty(OutlookDrop.Parse(Pickle(("maillistrow", """{"itemIds":[42,""]}"""))));

        // A pair count or a text length that runs past the end of the data.
        var broken = Pickle(("maillistrow", OneMessage));
        Assert.Empty(OutlookDrop.Parse(broken.AsSpan(0, broken.Length / 2)));
        Assert.Empty(OutlookDrop.Parse(new byte[] { 8, 0, 0, 0, 255, 255, 255, 255, 0, 0, 0, 0 }));
    }

    [Fact]
    public void APersonalMailboxOpensOnOutlookLive()
    {
        Assert.Equal("https://outlook.live.com/mail/deeplink/read/id", OutlookDrop.Link("id", "Outlook"));
        Assert.Equal("https://outlook.cloud.microsoft/mail/deeplink/read/id", OutlookDrop.Link("id", "office365"));
        Assert.Equal("https://outlook.cloud.microsoft/mail/deeplink/read/id", OutlookDrop.Link("id"));
    }

    [Fact]
    public void LinksSavedWithTheOldWorkAddressOpenAtTheNewOne()
    {
        const string old = "https://outlook.office.com/mail/deeplink/read/AAkALgAA%2Fabc%2Bdef%3D";
        Assert.True(OutlookDrop.IsEmailLink(old));
        Assert.Equal("https://outlook.cloud.microsoft/mail/deeplink/read/AAkALgAA%2Fabc%2Bdef%3D", OutlookDrop.Openable(old));
        const string current = "https://outlook.cloud.microsoft/mail/deeplink/read/id";
        Assert.Equal(current, OutlookDrop.Openable(current));
        Assert.Equal("https://outlook.live.com/mail/deeplink/read/id", OutlookDrop.Openable("https://outlook.live.com/mail/deeplink/read/id"));
        Assert.Equal("https://example.com/a", OutlookDrop.Openable("https://example.com/a"));
        Assert.Equal(@"C:\mail\message.eml", OutlookDrop.Openable(@"C:\mail\message.eml"));
    }

    [Fact]
    public void OnlyOutlookReadLinksAreEmailLinks()
    {
        Assert.True(OutlookDrop.IsEmailLink("https://outlook.live.com/mail/deeplink/read/id"));
        Assert.False(OutlookDrop.IsEmailLink(null));
        Assert.False(OutlookDrop.IsEmailLink(""));
        Assert.False(OutlookDrop.IsEmailLink(@"C:\mail\message.eml"));
        Assert.False(OutlookDrop.IsEmailLink("https://example.com/mail/deeplink/read/id"));
        Assert.False(OutlookDrop.IsEmailLink("http://outlook.cloud.microsoft/mail/deeplink/read/id"));
        Assert.False(OutlookDrop.IsEmailLink("https://outlook.cloud.microsoft/mail/deeplink/read/"));
        Assert.False(OutlookDrop.IsEmailLink("https://outlook.cloud.microsoft/mail/inbox"));
    }
}
