using System.Net;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class InfoControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Get_ReturnsVersionTable()
    {
        var response = await factory.CreateClient().GetAsync("/api/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lines = (await response.Content.ReadAsStringAsync()).Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Assembly", lines[0]);
        Assert.Contains("Assemblyversion", lines[0]);
        Assert.Contains("Fileversion", lines[0]);
        Assert.Contains("Productversion", lines[0]);
        Assert.StartsWith("WissididomApi", lines[1]);
    }
}
