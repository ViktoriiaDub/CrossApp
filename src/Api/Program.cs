using Scalar.AspNetCore;
using Core.Abstractions;
using Core.Storage;
using Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

// Реєстрація сховища через DI
builder.Services.AddSingleton<ILibraryStore>( //повідомлення DI, що коли будь-якому обробнику маршруту знадобиться ILibraryStore,
    _ => new InMemoryLibraryStore());// йому потрібно надати спільний екземпляр InMemoryLibraryStore

builder.Services.Configure<RouteHandlerOptions>(options =>
{
    options.ThrowOnBadRequest = false;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () =>
    TypedResults.Ok(new { status = "ok" }));

// Реєстрація маршрутів бібліотеки
app.MapBooks();

app.Run();