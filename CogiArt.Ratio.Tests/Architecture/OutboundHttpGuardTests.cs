// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// No Ratio file opens an outbound connection of its own: Ratio builds no HTTP client. Only the listed files of CogiArt.Common may
/// name an HTTP type, each by its exact path, never by a suffix or a folder. The lists were set by this scan at the submodule pin 42e5db8
/// and checked again at 46753af against the library README section 7 list: <see cref="LibraryCallers"/> build or send a request (the model clients of the LLM area, the
/// provider discovery and model list, the model sync observer, the answer size cap, the provider factory, the cloud speech bridge, the
/// speech clients, and the McpClient area's one sender <c>McpClient/Remote/RemoteMcpServerClient.cs</c> with its two pass-through
/// DelegatingHandlers: <c>McpClientSessionEndHandler.cs</c>, which bounds the session-ending DELETE to 2 s, and, since 46753af,
/// <c>McpClientCallSendHandler.cs</c>, which only marks when a tool call's body begins to go out, for OutcomeUnknown), <see cref="LibraryTypeNamers"/>
/// only name HTTP types. In Ratio the McpClient area is ON, so <c>RemoteMcpServerClient</c> is a live caller: it calls only the
/// connections the owner added (http to loopback only, no https host allowed, see <c>AreaSwitchTests</c>). The speech files are
/// callers of the Speech area, which is ON (the local Klacks.Stt client on the owner's PC, address from the configuration; the test host points it
/// to a closed loopback port). Only the callers may make a call (<c>SendAsync</c>, <c>CreateClient</c>). A new library file
/// that names an HTTP type or makes a call fails here and needs a decision. Since the submodule pin 7e96bb5, the files under
/// <c>Core/Outbound</c> and the two <c>Llm/Clients</c> files <c>OutboundAddressGuardHandlerFilter.cs</c> and <c>OutboundAddressGuardStartCheck.cs</c>
/// belong to the library's opt-in protection against private or internal targets; they only name HTTP and socket types, and Ratio does not enable it.
/// Since the submodule pin 6e22efe the linked side of AppLink is ON: <c>AppLink/Linked/AppLinkSourceClient.cs</c> is a live caller. It calls only
/// the address inside the link code the owner pasted (https, or http to this computer; no redirects, no proxy, no cookies), and after that only
/// while a link is stored. The README section 7 list of the library does not name the AppLink files (checked at 6e22efe).
/// Since the submodule pin 0674c97 <c>AppLink/SignIn/Linked/SignInSourceClient.cs</c> (the linked side of the library's shared sign-in)
/// is listed; since 5c2e30f it is live, because the owner signs in to all apps with one password: it asks the paired source about
/// the sessions opened through it, and nothing while no link with that right is stored.
/// Since the submodule pin a104c33 the sign-in's registration <c>AppLink/SignIn/Linked/SignInLinkedServiceCollectionExtensions.cs</c>
/// names the AppLink client registration (the sign-in-only side, which is off in Ratio).
/// Since the submodule pin 5c2e30f <c>AppLink/Linked/AppLinkServerHttpsHandler.cs</c> stands in front of every call to that same source:
/// https only on a server, and a call to a source of this server goes on through a client that dials loopback addresses alone
/// (<c>AppLink/Linked/AppLinkThisMachineDialer.cs</c>, which names sockets for that).
/// </summary>
[TestFixture]
public class OutboundHttpGuardTests
{
    private const string CommonApi = "../common/CogiArt.Common/CogiArt.Common.Api/";

    private static readonly string[] ForbiddenTokens =
        ["HttpClient", "HttpMessageHandler", "WebRequest", "WebClient", "TcpClient", "UdpClient", "System.Net.Sockets", "ClientWebSocket"];

    private static readonly string[] CallTokens = ["SendAsync(", "CreateClient("];

    /// <summary>
    /// The download helper of the package Tokenizers.DotNet (<c>HuggingFace.GetFileFromHub</c>: an HTTP request, no pinned revision).
    /// No file of the API may name it, the library's included.
    /// </summary>
    private static readonly string[] DownloaderTokens = ["GetFileFromHub", "HuggingFace"];

    private static readonly string[] LibraryCallers =
    [
        CommonApi + "AppLink/Linked/AppLinkServerHttpsHandler.cs",
        CommonApi + "AppLink/Linked/AppLinkSourceClient.cs",
        CommonApi + "AppLink/SignIn/Linked/SignInSourceClient.cs",
        CommonApi + "Llm/Clients/Anthropic/AnthropicLlmProviderClient.cs",
        CommonApi + "Llm/Clients/BaseHttpLlmProviderClient.cs",
        CommonApi + "Llm/Clients/DeepSeekLlmProviderClient.cs",
        CommonApi + "Llm/Clients/Gemini/GeminiLlmProviderClient.cs",
        CommonApi + "Llm/Clients/GenericOpenAiCompatibleLlmProviderClient.cs",
        CommonApi + "Llm/Clients/MistralLlmProviderClient.cs",
        CommonApi + "Llm/Clients/OpenAiCompatibleLlmProviderClient.cs",
        CommonApi + "Llm/Clients/OpenAiLlmProviderClient.cs",
        CommonApi + "Llm/Clients/ResponseObservingHandler.cs",
        CommonApi + "Llm/Clients/ResponseSizeCapHandler.cs",
        CommonApi + "Llm/Discovery/ConnectivityProbeLlmProviderClient.cs",
        CommonApi + "Llm/Providers/LlmProviderFactory.cs",
        CommonApi + "Llm/Sync/ModelEndpointLlmProviderClient.cs",
        CommonApi + "LlmSpeech/StoredKeyCloudSpeechProviderClient.cs",
        CommonApi + "McpClient/Remote/McpClientCallSendHandler.cs",
        CommonApi + "McpClient/Remote/McpClientSessionEndHandler.cs",
        CommonApi + "McpClient/Remote/RemoteMcpServerClient.cs",
        CommonApi + "Speech/Cleanup/LocalCleanupClient.cs",
        CommonApi + "Speech/Cloud/CloudSttClient.cs",
        CommonApi + "Speech/Stt/LocalSttApiKeyHandler.cs",
        CommonApi + "Speech/Stt/LocalSttClient.cs",
        CommonApi + "Speech/Synthesis/LocalTtsClient.cs",
    ];

    private static readonly string[] LibraryTypeNamers =
    [
        CommonApi + "AppLink/Linked/AppLinkHttpClientNames.cs",
        CommonApi + "AppLink/Linked/AppLinkHttpClientSetup.cs",
        CommonApi + "AppLink/Linked/AppLinkLinkedServiceCollectionExtensions.cs",
        CommonApi + "AppLink/Linked/AppLinkThisMachineDialer.cs",
        CommonApi + "AppLink/SignIn/Linked/SignInLinkedServiceCollectionExtensions.cs",
        CommonApi + "Auth/Throttle/AuthThrottleCounters.cs",
        CommonApi + "Core/Http/CappedContentReader.cs",
        CommonApi + "Core/Outbound/KcAddressRanges.cs",
        CommonApi + "Core/Outbound/KcCheckedConnector.cs",
        CommonApi + "Core/Outbound/KcOutboundAddressGuard.cs",
        CommonApi + "Core/Outbound/KcOutboundAddressGuardOptions.cs",
        CommonApi + "Core/Outbound/KcOutboundAddressRule.cs",
        CommonApi + "Core/Tokens/KcClientAddress.cs",
        CommonApi + "Hosting/KcHostingConfigurationCheck.cs",
        CommonApi + "Llm/Clients/ILlmHttpClientCustomizer.cs",
        CommonApi + "Llm/Clients/LlmHttpClientLimits.cs",
        CommonApi + "Llm/Clients/LlmHttpClientNames.cs",
        CommonApi + "Llm/Clients/LlmHttpClientSetup.cs",
        CommonApi + "Llm/Clients/LlmStreamDeadline.cs",
        CommonApi + "Llm/Clients/NoLlmHttpClientCustomizer.cs",
        CommonApi + "Llm/Clients/OutboundAddressGuardHandlerFilter.cs",
        CommonApi + "Llm/Clients/OutboundAddressGuardStartCheck.cs",
        CommonApi + "Llm/LlmServiceCollectionExtensions.cs",
        CommonApi + "McpClient/Address/McpClientConnectRule.cs",
        CommonApi + "McpClient/McpClientServiceCollectionExtensions.cs",
        CommonApi + "McpClient/Remote/McpClientHttpClientNames.cs",
        CommonApi + "McpClient/Remote/McpClientHttpClientSetup.cs",
        CommonApi + "Speech/Cleanup/LocalCleanupContract.cs",
        CommonApi + "Speech/Cleanup/LocalCleanupHttpClientSetup.cs",
        CommonApi + "Speech/Cloud/ICloudSpeechProviderSource.cs",
        CommonApi + "Speech/Cloud/NoCloudSpeechProviders.cs",
        CommonApi + "Speech/SpeechServiceCollectionExtensions.cs",
        CommonApi + "Speech/Stt/LocalSttContract.cs",
        CommonApi + "Speech/Stt/LocalSttHttpClientSetup.cs",
        CommonApi + "Speech/Stt/SpeechAnswerReader.cs",
    ];

    [Test]
    public void No_api_file_outside_the_listed_library_files_names_an_outbound_connection()
    {
        SourceTokenScan.ScanApi(ForbiddenTokens, [.. LibraryCallers, .. LibraryTypeNamers]).ShouldBeEmpty();
    }

    [Test]
    public void Only_the_listed_library_callers_make_a_call()
    {
        SourceTokenScan.ScanApi(CallTokens, LibraryCallers).ShouldBeEmpty();
    }

    [Test]
    public void No_api_file_calls_the_downloader_of_the_tokenizer_package() =>
        SourceTokenScan.ScanApi(DownloaderTokens, []).ShouldBeEmpty();

    [TestCase("await HuggingFace.GetFileFromHub(model, file, folder);", "GetFileFromHub")]
    [TestCase("using static Tokenizers.DotNet.HuggingFace;", "HuggingFace")]
    public void The_guard_detects_the_downloader(string source, string expected) =>
        SourceTokenScan.Find(source, "Infrastructure/Embedding/Other.cs", DownloaderTokens, []).ShouldContain(expected);

    [Test]
    public void The_listed_library_files_exist()
    {
        foreach (var file in LibraryCallers.Concat(LibraryTypeNamers))
        {
            File.Exists(Path.Combine(RepositoryPaths.ApiRoot(), file)).ShouldBeTrue(file);
        }
    }

    [TestCase("services.AddHttpClient();", "HttpClient")]
    [TestCase("using var client = new HttpClient();", "HttpClient")]
    [TestCase("var socket = new TcpClient();", "TcpClient")]
    public void The_guard_detects_an_outbound_client_in_a_ratio_file(string source, string expected)
    {
        SourceTokenScan.Find(source, "Application/Services/Other.cs", ForbiddenTokens, [.. LibraryCallers, .. LibraryTypeNamers]).ShouldContain(expected);
    }

    [Test]
    public void Ratio_code_may_not_use_an_http_client()
    {
        SourceTokenScan.Find("new HttpClient()", "Infrastructure/Llm/RatioLlmTasks.cs", ForbiddenTokens, [.. LibraryCallers, .. LibraryTypeNamers])
            .ShouldContain("HttpClient");
    }

    [Test]
    public void The_guard_detects_a_new_library_file_with_an_http_client_or_a_call()
    {
        SourceTokenScan.Find("new HttpClient()", CommonApi + "Llm/Clients/OtherLlmProviderClient.cs", ForbiddenTokens, [.. LibraryCallers, .. LibraryTypeNamers])
            .ShouldContain("HttpClient");
        SourceTokenScan.Find("await base.SendAsync(request, token);", CommonApi + "Llm/Clients/LlmHttpClientSetup.cs", CallTokens, LibraryCallers)
            .ShouldContain("SendAsync(");
    }

    [Test]
    public void A_listed_file_is_matched_exactly_not_as_a_prefix()
    {
        SourceTokenScan.Find("new HttpClient()", CommonApi + "Llm/Clients/OpenAiLlmProviderClient.cs.bak/Other.cs", ForbiddenTokens, LibraryCallers)
            .ShouldContain("HttpClient");
    }
}
