using Microsoft.AspNetCore.Mvc;
using Scalar.AspNetCore;
using SmartWsdlKit;
using SmartWsdlKit.Bridge;
using SmartWsdlKit.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

// Register OpenAPI spec generation
builder.Services.AddOpenApi();

// Register SmartWsdlKit with IHttpClientFactory and ILogger integration
builder.Services.AddSmartWsdlKit(opts =>
{
    opts.BaseAddress = new Uri("http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso");
    opts.TargetNamespace = "http://www.oorsprong.org/websamples.countryinfo";
    opts.EnableDiagnostics = true;
    opts.EnableResilience = true;
});

// Register SoapRestBridge gateway bridge
builder.Services.AddTransient<SoapRestBridge>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Map OpenAPI specification endpoint (/openapi/v1.json)
    app.MapOpenApi();

    // Map Scalar API Reference UI (/scalar/v1)
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("SmartWsdlKit API");
        options.WithTheme(ScalarTheme.Purple);
    });
}

// 1. Get Capital City of a Country
app.MapGet("/api/country/{isoCode}/capital", async (string isoCode, SoapClient client, CancellationToken cancellationToken) =>
{
    var response = await client.Operation("CapitalCity")
        .With("sCountryISOCode", isoCode)
        .ExecuteAsync(cancellationToken);

    var result = response.ToDictionary();
    if (result.TryGetValue("CapitalCityResult", out var capital))
    {
        return Results.Ok(new { Country = isoCode.ToUpper(), Capital = capital });
    }
    return Results.NotFound();
});

// 2. SOAP-to-REST API Gateway Bridge Endpoint
app.MapPost("/api/gateway/{operationName}", async (string operationName, [FromBody] object requestBody, SoapRestBridge bridge, CancellationToken cancellationToken) =>
{
    var jsonString = System.Text.Json.JsonSerializer.Serialize(requestBody);
    var jsonResponse = await bridge.ExecuteRestRequestAsync(operationName, jsonString, cancellationToken);
    return Results.Content(jsonResponse, "application/json");
});

// 3. Inspect Last SOAP Call Diagnostics
app.MapGet("/api/country/diagnostics", (SoapClient client) =>
{
    var lastDiag = client.GetLastDiagnostic();
    if (lastDiag == null) return Results.NotFound();

    return Results.Ok(new
    {
        lastDiag.OperationName,
        lastDiag.HttpStatusCode,
        lastDiag.ExecutionTimeMs,
        Request = lastDiag.RequestXml,
        Response = lastDiag.ResponseXml
    });
});

// 4. Extract JSON Request & Response Templates for a WSDL Operation
app.MapGet("/api/wsdl/template/{operationName}", async (string operationName, CancellationToken cancellationToken) =>
{
    var wsdlUrl = "http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso?WSDL";
    var requestJson = await WsdlExplorer.GenerateJsonRequestTemplateAsync(wsdlUrl, operationName, cancellationToken);
    var responseJson = await WsdlExplorer.GenerateJsonResponseTemplateAsync(wsdlUrl, operationName, cancellationToken);

    var reqObj = System.Text.Json.JsonSerializer.Deserialize<object>(requestJson);
    var respObj = System.Text.Json.JsonSerializer.Deserialize<object>(responseJson);

    return Results.Ok(new
    {
        OperationName = operationName,
        RequestTemplate = reqObj,
        ResponseTemplate = respObj
    });
});

app.MapGet("/api/wsdl/template/{operationName}/request", async (string operationName, CancellationToken cancellationToken) =>
{
    var wsdlUrl = "http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso?WSDL";
    var jsonTemplate = await WsdlExplorer.GenerateJsonRequestTemplateAsync(wsdlUrl, operationName, cancellationToken);
    return Results.Content(jsonTemplate, "application/json");
});

app.MapGet("/api/wsdl/template/{operationName}/response", async (string operationName, CancellationToken cancellationToken) =>
{
    var wsdlUrl = "http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso?WSDL";
    var jsonTemplate = await WsdlExplorer.GenerateJsonResponseTemplateAsync(wsdlUrl, operationName, cancellationToken);
    return Results.Content(jsonTemplate, "application/json");
});

app.Run();