using System;
using Hagalaz.Cache;
using Hagalaz.Cache.Extensions;
using Hagalaz.ServiceDefaults;
using Hagalaz.Services.Cache.Features;
using Hagalaz.Services.Cache.Features.Rendering;
using Hagalaz.Services.Cache.Features.Shared;
using Hagalaz.Services.Cache.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Validation.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection(CacheOptions.Key));
builder.Services.AddGameCache();
builder.Services.AddCacheRendering();
builder.Services.AddOutputCache(options => options.SizeLimit = 32 * 1024 * 1024);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<CacheExceptionHandler>();

builder.Services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
builder.Services.AddOpenIddict()
    .AddValidation(options =>
    {
        var authServiceUri = builder.Configuration.GetServiceConfigurationValue("hagalaz-services-authorization", "https", "http");
        if (string.IsNullOrWhiteSpace(authServiceUri))
        {
            Console.Error.WriteLine("The authorization service URI is not configured.");
            return;
        }

        options.SetIssuer(authServiceUri);
        options.AddAudiences("cache-service-1", "hagalaz-web-app", "hagalaz-web-admin");

        var clientSecret = builder.Configuration.GetValue<string>("Security:Introspection:ClientSecret") ?? string.Empty;
        options.UseIntrospection().SetClientId("cache-service-1").SetClientSecret(clientSecret);
        options.UseSystemNetHttp();
        options.UseAspNetCore();
    });

builder.Services.AddCacheAuthorization();

var app = builder.Build();

app.UseServiceDefaults();
app.UseExceptionHandler();
app.UseOutputCache();
app.MapCacheEndpoints();

await app.RunAsync();
