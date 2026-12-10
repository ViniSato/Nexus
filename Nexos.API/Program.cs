using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.OpenApi;
using Nexos.API.Health;
using Nexos.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

string? portValue = Environment.GetEnvironmentVariable("PORT");
if (portValue is not null)
{
    if (!int.TryParse(
            portValue,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out int port)
        || port is < 1 or > 65535)
    {
        throw new InvalidOperationException("PORT must be a valid TCP port between 1 and 65535.");
    }

    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Nexos API",
        Version = "v1"
    });
});
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();
if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program
{
}
