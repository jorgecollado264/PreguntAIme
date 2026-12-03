using PreguntAIme.Core;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(_ =>
    ProfileStore.Load(Path.Combine(AppContext.BaseDirectory, "data", "profile.json")));

var app = builder.Build();

app.MapGet("/", () => "PreguntAIme");

app.Run();
