using System.Net;
using EventPhotoFinder.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public class TrustedProxyTests
{
    [Theory]
    [InlineData("127.0.0.1", "203.0.113.7|https")]
    [InlineData("192.0.2.1", "192.0.2.1|http")]
    public async Task OnlyConfiguredProxyCanChangeClientIpAndScheme(string peer,string expected)
    {
        var trust=new TrustedProxyOptions{Enabled=true,KnownProxies=["127.0.0.1"]};
        using var server=new TestServer(new WebHostBuilder().ConfigureServices(s=>s.Configure<ForwardedHeadersOptions>(trust.Apply))
            .Configure(app=>{
                app.Use(async(context,next)=>{context.Connection.RemoteIpAddress=IPAddress.Parse(peer);await next();});
                app.UseForwardedHeaders();
                app.Run(context=>Microsoft.AspNetCore.Http.HttpResponseWritingExtensions.WriteAsync(context.Response,context.Connection.RemoteIpAddress+"|"+context.Request.Scheme));
            }));
        using var client=server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For","203.0.113.7");client.DefaultRequestHeaders.Add("X-Forwarded-Proto","https");
        Assert.Equal(expected,await client.GetStringAsync("/"));
    }
}
