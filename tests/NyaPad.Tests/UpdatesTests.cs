using NyaPad.Core;

namespace NyaPad.Tests;

public class UpdatesTests
{
    const string Page = "https://github.com/4byc/NyaPad/releases/tag/v1.4.0";
    static string Json(string tag, string url = Page) => $$"""{"tag_name":"{{tag}}","html_url":"{{url}}"}""";

    static async Task<Updates> After(string answer, string current = "1.3.0")
    {
        var u = new Updates(current, () => Task.FromResult(answer));
        await u.Check();
        return u;
    }

    [Theory]
    [InlineData("v1.4.0")]
    [InlineData("1.4.0")]
    public async Task A_newer_release_is_found(string tag)
    {
        var u = await After(Json(tag));
        Assert.Equal(UpdateStep.Found, u.Step);
        Assert.Equal(new Release(new Version(1, 4, 0), Page), u.Found);
    }

    [Theory]
    [InlineData("v1.3.0")]
    [InlineData("v1.2.9")]
    public async Task The_same_or_an_older_one_is_no_news(string tag)
    {
        var u = await After(Json(tag));
        Assert.Equal((UpdateStep.Current, null), (u.Step, u.Found));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"tag_name":"v1.4.0"}""")]
    [InlineData("""{"tag_name":5,"html_url":"https://github.com/4byc/NyaPad/releases/tag/v1.4.0"}""")]
    [InlineData("""{"tag_name":"nightly","html_url":"https://github.com/4byc/NyaPad/releases/tag/nightly"}""")]
    public async Task A_strange_answer_counts_as_failed(string answer)
    {
        var u = await After(answer);
        Assert.Equal((UpdateStep.Failed, null), (u.Step, u.Found));
    }

    [Theory]
    [InlineData("http://github.com/4byc/NyaPad/releases/tag/v1.4.0")]
    [InlineData("https://github.com/someone/else/releases/tag/v1.4.0")]
    [InlineData("https://github.com.evil.example/4byc/NyaPad/releases/")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    public async Task Only_our_own_release_page_is_ever_opened(string url) => Assert.Null((await After(Json("v1.4.0", url))).Found);

    [Fact]
    public async Task Without_internet_it_says_so_and_can_try_again()
    {
        var online = false;
        var log = new List<string>();
        var u = new Updates("1.3.0", () => online ? Task.FromResult(Json("v1.4.0")) : throw new HttpRequestException("offline"), log.Add);
        await u.Check();
        Assert.Equal(UpdateStep.Failed, u.Step);
        Assert.Single(log);
        online = true;
        await u.Check();
        Assert.Equal(UpdateStep.Found, u.Step);
    }

    [Fact]
    public async Task One_question_at_a_time()
    {
        var answer = new TaskCompletionSource<string>();
        var asked = 0;
        var u = new Updates("1.3.0", () => { asked++; return answer.Task; });
        var first = u.Check();
        Assert.Equal(UpdateStep.Checking, u.Step);
        await u.Check();
        answer.SetResult(Json("v1.3.0"));
        await first;
        Assert.Equal((1, UpdateStep.Current), (asked, u.Step));
    }

    [Fact]
    public void Nothing_is_asked_unless_the_user_wants_it() => Assert.False(new AppSettings().CheckUpdates);
}
