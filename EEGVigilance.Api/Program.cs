using EEGVigilance.Api.SeedData;
using EEGVigilance.Repositories;
using MongoDB.Driver;

var isSeedCommand = args.Any(argument => argument.StartsWith("--seed-", StringComparison.Ordinal));
var builder = WebApplication.CreateBuilder(isSeedCommand ? Array.Empty<string>() : args);

if (isSeedCommand)
{
    return await SeedDataImporter.RunCommandAsync(args, builder.Configuration, builder.Environment.ContentRootPath);
}

var connectionString = builder.Configuration["MongoSettings:ConnectionString"];
var databaseName = builder.Configuration["MongoSettings:Database"];

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("MongoSettings:ConnectionString must be configured.");
}

if (string.IsNullOrWhiteSpace(databaseName))
{
    throw new InvalidOperationException("MongoSettings:Database must be configured.");
}

var mongoClient = new MongoClient(connectionString);
builder.Services.AddSingleton<IMongoClient>(mongoClient);
builder.Services.AddSingleton<IMongoDatabase>(mongoClient.GetDatabase(databaseName));
builder.Services.AddEegVigilanceRepositories();
builder.Services.AddControllers();
builder.Services.AddResponseCompression();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddPolicy("DevelopmentSwagger", policy =>
    policy.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "EEGVigilance API v1"));
    app.UseCors("DevelopmentSwagger");
}
else
{
    app.UseHttpsRedirection();
}

app.UseResponseCompression();
app.MapControllers();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching", "perro", "gato"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

await app.RunAsync();
return 0;

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
