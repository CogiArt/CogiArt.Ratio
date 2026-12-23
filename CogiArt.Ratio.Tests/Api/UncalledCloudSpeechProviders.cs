// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// A test double of the library's cloud speech providers: one provider holds a key and has an address at a host that does not exist,
/// so the library can name the host without any test ever reaching a real service.
/// </summary>
/// <param name="providerId">The provider that counts as stored, switched on and keyed</param>
internal sealed class UncalledCloudSpeechProviders(string providerId) : ICloudSpeechProviderSource
{
    internal const string Host = "cloud.invalid";
    private const string Address = "https://" + Host + "/v1/";

    public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal) { providerId });

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken) =>
        Task.FromResult<HttpClient?>(new HttpClient { BaseAddress = new Uri(Address) });
}
