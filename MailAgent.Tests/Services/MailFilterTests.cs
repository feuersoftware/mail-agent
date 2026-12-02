using System.Text;
using FeuerSoftware.MailAgent.Services;
using MimeKit;
using Xunit;

namespace FeuerSoftware.MailAgent.Tests.Services;

public class MailFilterTests
{
    private static HeaderList Headers(string raw)
        => HeaderList.Load(new MemoryStream(Encoding.ASCII.GetBytes(raw + "\r\n")));

    [Theory]
    [InlineData("", "", "anything", "anyone@example.com")]
    [InlineData(null, null, null, null)]
    [InlineData("alarm", "", "ALARM Brand", null)]
    [InlineData("", "leitstelle.de", null, "Leitstelle <alarm@LEITSTELLE.de>")]
    [InlineData("alarm", "leitstelle.de", "Einsatz Alarm", "alarm@leitstelle.de")]
    public void Matches_case_insensitive_substring_and_empty_filter_matches_all(string? subjectFilter, string? senderFilter, string? subject, string? sender)
        => Assert.True(new MailFilter(subjectFilter, senderFilter).Matches(subject, sender));

    [Theory]
    [InlineData("alarm", "", "Teams notification", "teams@microsoft.com")]
    [InlineData("alarm", "", null, "x@y.de")]
    [InlineData("", "leitstelle.de", "Alarm", null)]
    [InlineData("alarm", "leitstelle.de", "Alarm", "other@example.com")]
    public void Matches_rejects_when_any_filter_misses(string? subjectFilter, string? senderFilter, string? subject, string? sender)
        => Assert.False(new MailFilter(subjectFilter, senderFilter).Matches(subject, sender));

    [Fact]
    public void GetSubjectAndSender_decodes_rfc2047_like_MimeMessage()
    {
        const string raw = "From: =?utf-8?q?Leitstelle_K=C3=B6ln?= <alarm@leitstelle.de>\r\nSubject: =?utf-8?q?=C3=9Cbung_Brand?=\r\n";
        var message = MimeMessage.Load(new MemoryStream(Encoding.ASCII.GetBytes(raw + "\r\nbody\r\n")));

        var (subject, sender) = MailFilter.GetSubjectAndSender(Headers(raw));

        Assert.Equal("Übung Brand", subject);
        Assert.Equal(message.Subject, subject);
        Assert.Equal(message.From[0].ToString(), sender);
        Assert.True(new MailFilter("übung", "köln").Matches(subject, sender));
    }

    [Fact]
    public void GetSubjectAndSender_without_from_header_returns_null_sender()
    {
        var (subject, sender) = MailFilter.GetSubjectAndSender(Headers("Subject: Alarm\r\n"));

        Assert.Equal("Alarm", subject);
        Assert.Null(sender);
        Assert.False(new MailFilter("", "leitstelle").Matches(subject, sender));
        Assert.True(new MailFilter("alarm", "").Matches(subject, sender));
    }

    [Fact]
    public void GetSubjectAndSender_with_unparsable_from_does_not_throw()
    {
        var (subject, sender) = MailFilter.GetSubjectAndSender(Headers("From: <<<not an address\r\nSubject: Alarm\r\n"));

        Assert.Equal("Alarm", subject);
        Assert.False(new MailFilter("", "leitstelle").Matches(subject, sender));
    }

    [Fact]
    public void GetSubjectAndSender_without_any_headers_returns_nulls()
        => Assert.Equal((null, null), MailFilter.GetSubjectAndSender(Headers("To: a@b.de\r\n")));

    [Fact]
    public void IsPastGracePeriod_only_after_grace_period_and_never_without_receive_time()
    {
        var now = DateTimeOffset.Now;

        Assert.False(MailFilter.IsPastGracePeriod(now, now));
        Assert.False(MailFilter.IsPastGracePeriod(now - MailFilter.IgnoredMailGracePeriod + TimeSpan.FromSeconds(1), now));
        Assert.True(MailFilter.IsPastGracePeriod(now - MailFilter.IgnoredMailGracePeriod - TimeSpan.FromSeconds(1), now));
        Assert.False(MailFilter.IsPastGracePeriod(null, now));
    }
}
