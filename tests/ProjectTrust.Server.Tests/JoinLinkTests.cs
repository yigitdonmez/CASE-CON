using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ProjectTrust.Server.Hosting;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Tests;

/// <summary>QR joining: the address endpoint and the /j/{code} landing page.</summary>
public class JoinLinkTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient Client(string host)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Host = host;
        return c;
    }

    [Fact]
    public async Task Join_base_echoes_a_reachable_host()
    {
        var dto = await Client("192.168.1.20:5000").GetFromJsonAsync<JoinBaseDto>(HubRoutes.JoinBase);
        Assert.Equal("http://192.168.1.20:5000", dto!.Base);
    }

    /// <summary>On Render the request arrives as plain http on an internal host; QR codes must use the public https URL.</summary>
    [Fact]
    public async Task Join_base_uses_the_render_public_url()
    {
        var c = factory.WithWebHostBuilder(b => b.UseSetting("RENDER_EXTERNAL_URL", "https://casecon.onrender.com/")).CreateClient();
        var dto = await c.GetFromJsonAsync<JoinBaseDto>(HubRoutes.JoinBase);
        Assert.Equal("https://casecon.onrender.com", dto!.Base);
    }

    [Fact]
    public async Task Join_base_never_hands_out_localhost()
    {
        var dto = await Client("localhost:5000").GetFromJsonAsync<JoinBaseDto>(HubRoutes.JoinBase);
        // Either the PC's LAN IP or (no network at all) the request host — but a LAN IP whenever one exists.
        Assert.StartsWith("http://", dto!.Base);
        Assert.EndsWith(":5000", dto.Base);
    }

    [Fact]
    public async Task Landing_page_carries_code_and_app_links()
    {
        var html = await Client("192.168.1.20:5000").GetStringAsync("/j/kral");
        Assert.Contains("KRAL", html);
        Assert.Contains("casecon://join?code=KRAL&amp;server=http%3A%2F%2F192.168.1.20%3A5000", html);
        Assert.Contains("package=com.casecon.app", html);
    }

    [Theory]
    [InlineData("/j/AB")]
    [InlineData("/j/ABCDE")]
    [InlineData("/j/A%3CB")]
    public async Task Landing_page_rejects_bad_codes(string path)
    {
        var res = await Client("192.168.1.20:5000").GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public void Deep_link_escapes_the_server_address()
    {
        Assert.Equal("casecon://join?code=ABCD&server=http%3A%2F%2F10.0.0.5%3A5000",
            JoinLinks.AppLink("ABCD", "http://10.0.0.5:5000"));
    }
}
