using System.Net;
using System.Text;

namespace Elpriskollen.Tests;

/// <summary>
/// Låtsas-server för HttpClient. Svarar enligt en funktion (eller alltid samma svar)
/// och räknar anropen, så att testerna aldrig går ut på internet.
/// </summary>
public class FakeHandler(Func<Uri, (HttpStatusCode Status, string Body)> respond) : HttpMessageHandler
{
    public FakeHandler(HttpStatusCode status, string body) : this(_ => (status, body)) { }

    public Uri? LastRequestUri { get; private set; }
    public int CallCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        CallCount++;
        LastRequestUri = request.RequestUri;
        var (status, body) = respond(request.RequestUri!);
        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
    }
}
