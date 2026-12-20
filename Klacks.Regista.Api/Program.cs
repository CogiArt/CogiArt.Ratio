// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Common.Api.Auth.Maintenance;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Infrastructure.Common;
using Klacks.Regista.Api.Infrastructure.Persistence;
using Klacks.Regista.Api.Infrastructure.Persistence.Memory;
using Klacks.Regista.Api.Infrastructure.Security;
using Klacks.Regista.Api.Presentation.Endpoints;
using Klacks.Regista.Api.Presentation.Hosting;
using Klacks.Regista.Api.Presentation.Middleware;
using Klacks.Regista.Api.Presentation.Security;
using Microsoft.EntityFrameworkCore;

var isWindowsService = WindowsServiceHosting.IsWindowsService();
var builder = WebApplication.CreateBuilder(WindowsServiceHosting.CreateOptions(args, isWindowsService, AppContext.BaseDirectory));
builder.Services.AddRegistaWindowsService();
var secretsDirectory = Environment.GetEnvironmentVariable(SecretFilesConfiguration.DirectoryVariable);
WindowsServiceStartCheck.ThrowIfSecretsDirectoryRelative(secretsDirectory, isWindowsService);
builder.Configuration.AddRegistaSecretFiles(secretsDirectory);
WindowsServiceStartCheck.ThrowIfUnfit(builder.Configuration, secretsDirectory, isWindowsService);

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddRegistaDatabase(builder.Configuration);
builder.Services.AddRegistaDatabaseHealth();
builder.Services.AddRegistaDataProtection(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddKlacksCommon<RegistaDbContext>(options => RegistaCommonSettings.Apply(options, builder.Configuration));
builder.Services.AddRegistaOrchestration(builder.Configuration);
builder.Services.AddRegistaMemory();

var app = builder.Build();
if (KcOwnerCommandLine.IsRequested(args))
{
    return await KcOwnerCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
}

if (!EF.IsDesignTime)
{
    await using var startupScope = app.Services.CreateAsyncScope();
    await startupScope.ServiceProvider.GetRequiredService<RegistaDbContext>().Database.MigrateAsync();
    await startupScope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
}

var uiFiles = app.FindUiFiles();

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseMiddleware<RequestGuardMiddleware>();
app.UseRegistaUiFiles(uiFiles);
app.UseAuthentication();
app.UseAuthorization();
app.MapRegistaHealth();
app.MapRegistaCommon();
app.MapRegistaRuns();
app.MapRegistaOwnerConfirmation();
app.MapRegistaMemory();
app.MapRegistaFallbacks(uiFiles);

await app.RunAsync();
return 0;
