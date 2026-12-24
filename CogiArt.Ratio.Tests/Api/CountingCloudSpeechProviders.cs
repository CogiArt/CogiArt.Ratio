// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Speech.Cloud;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// A test double of the library's cloud speech providers: one provider holds a key and has an address at a host that does not exist.
/// Its client never leaves the process; it counts the requests that would have gone out and answers each with a transcript.
/// </summary>
/// <param name="providerId">The provider that counts as stored, switched on and keyed</param>
internal sealed class CountingCloudSpeechProviders(string providerId) : HttpMessageHandler, ICloudSpeechProviderSource
{
    internal const string Host = "cloud.invalid";
    internal const string Transcript = "invented words";
    private const string Address = "https://" + Host + "/v1/";
    private const string Answer = "{\"text\":\"" + Transcript + "\"}";

    private int _calls;

    internal int Calls => _calls;

    public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal) { providerId });

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken) =>
        Task.FromResult<HttpClient?>(new HttpClient(this, disposeHandler: false) { BaseAddress = new Uri(Address) });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Answer, Encoding.UTF8, MediaTypeNames.Application.Json),
        });
    }
}
