// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.McpClient;
using CogiArt.Ratio.Api.Application.Masking;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Common;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Presentation.Endpoints;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Api.Presentation.Middleware;
using CogiArt.Ratio.Api.Presentation.Security;
using Microsoft.EntityFrameworkCore;

if (KcKeyRingCheckCommandLine.IsRequested(args))
{
    // First of all: it answers for a release that is not installed yet and must write nothing.
    return await KcKeyRingCheckCommandLine.RunAsync(args, RatioKeyRingCheck.Configure, Console.Out);
}

var isWindowsService = WindowsServiceHosting.IsWindowsService();
var builder = WebApplication.CreateBuilder(WindowsServiceHosting.CreateOptions(args, isWindowsService, AppContext.BaseDirectory));
builder.Services.AddRatioWindowsService();
var secretsDirectory = Environment.GetEnvironmentVariable(SecretFilesConfiguration.DirectoryVariable);
WindowsServiceStartCheck.ThrowIfSecretsDirectoryRelative(secretsDirectory, isWindowsService);
builder.Configuration.AddRatioSecretFiles(secretsDirectory);
WindowsServiceStartCheck.ThrowIfUnfit(builder.Configuration, secretsDirectory, isWindowsService);

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddRatioDatabase(builder.Configuration);
builder.Services.AddRatioDatabaseHealth();
builder.Services.AddRatioProxyHealth(RatioHostingMode.Read(builder.Configuration) == KcHostingMode.Server);
builder.Services.AddRatioDataProtection(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddCogiArtCommon<RatioDbContext>(options =>
{
    RatioCommonSettings.Apply(options, builder.Configuration);
    RatioHostingSettings.Apply(options, builder.Configuration);
});
builder.Services.AddCogiArtCommonSignInLinked<RatioDbContext>();
builder.Services.AddEarlierSessionCookie();
builder.Services.AddRatioOrchestration(builder.Configuration);
builder.Services.AddRatioMemory();
builder.Services.AddRatioOpenItems();
builder.Services.AddRatioLongTurnReading();
builder.Services.AddRatioPromises();
builder.Services.AddRatioHabits();
builder.Services.AddRatioDraftSteps();
builder.Services.AddCogiArtCommonAboutMeReader([.. RatioAboutMe.Requested]);
builder.Services.AddCogiArtCommonLlmMasking<RatioMaskValues>().AddCogiArtCommonHouseMaskValues();
builder.Services.AddScoped<IKcConfirmSource, OwnerConfirmationEndpoint>();

var app = builder.Build();
if (KcOwnerCommandLine.IsRequested(args))
{
    return await KcOwnerCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
}

if (KcAppConnectionCommandLine.IsRequested(args))
{
    return await KcAppConnectionCommandLine.RunAsync(app.Services, args, Console.In, Console.Out, Console.Error);
}

if (KcPairingCommandLine.IsRequested(args))
{
    return await KcPairingCommandLine.RunAsync(app.Services, args, Console.In, Console.Out, Console.Error);
}

if (!EF.IsDesignTime)
{
    await using var startupScope = app.Services.CreateAsyncScope();
    await startupScope.ServiceProvider.GetRequiredService<RatioDbContext>().Database.MigrateAsync();
    await startupScope.ServiceProvider.GetRequiredService<VectorDatabaseStart>().RunAsync();
    await startupScope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
}

var uiFiles = app.FindUiFiles();

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseMiddleware<RequestGuardMiddleware>();
app.UseRatioUiFiles(uiFiles);
app.UseAuthentication();
app.UseEarlierSessionCookie();
app.UseAuthorization();
app.MapRatioHealth();
app.MapRatioCommon();
app.MapRatioRuns();
app.MapRatioReadiness();
OwnerConfirmationEndpoint.MapRatioOwnerConfirmation(app);
app.MapRatioMemory();
app.MapRatioLongTurns();
app.MapRatioConnectionSwitches();
app.MapRatioPromises();
app.MapRatioHabits();
app.MapRatioActionRecord();
app.MapRatioOpenItems();
app.MapRatioFallbacks(uiFiles);

await app.RunAsync();
return 0;
