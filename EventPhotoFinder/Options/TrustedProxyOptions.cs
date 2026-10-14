using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace EventPhotoFinder.Options;

public sealed class TrustedProxyOptions
{
    public bool Enabled { get; set; }
    public string[] KnownProxies { get; set; } = [];
    public bool IsValid() => !Enabled || KnownProxies.Length > 0 && KnownProxies.All(ip => IPAddress.TryParse(ip, out _));
    public void Apply(ForwardedHeadersOptions headers)
    {
        if (!Enabled) return;
        if (!IsValid()) throw new InvalidOperationException("TrustedProxy: khai báo IP proxy tin cậy trước khi bật.");
        headers.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        headers.ForwardLimit = 1;
        headers.KnownNetworks.Clear();
        headers.KnownProxies.Clear();
        foreach (var ip in KnownProxies) headers.KnownProxies.Add(IPAddress.Parse(ip));
    }
}
