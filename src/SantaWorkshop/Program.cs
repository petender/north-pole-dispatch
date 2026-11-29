using Microsoft.FluentUI.AspNetCore.Components;
using SantaWorkshop;
using SantaWorkshop.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddFluentUIComponents();
builder.Services.AddOptions<WorkshopOptions>().BindConfiguration("Workshop")
    .Validate(o => o.Mode is "Simulation" or "Foundry", "Mode must be Simulation or Foundry.")
    .Validate(o => o.Mode != "Foundry" || Uri.TryCreate(o.ProjectEndpoint, UriKind.Absolute, out var uri) && uri.Scheme == "https",
        "Foundry mode requires an HTTPS project endpoint.")
    .Validate(o => o.MaxModelCalls is > 0 and <= 10000, "Set a finite model-call budget between 1 and 10000.")
    .ValidateOnStart();
builder.Services.AddSingleton<PresenterAccess>();
builder.Services.AddSingleton<ModelBudget>();
builder.Services.AddSingleton<IAgentRuntime>(sp =>
    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<WorkshopOptions>>().Value.Mode == "Foundry"
        ? ActivatorUtilities.CreateInstance<FoundryRuntime>(sp)
        : new SimulationRuntime());
builder.Services.AddScoped<WorkshopSession>();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/error", () => Results.Problem("Workshop request failed. Inspect server logs."));
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

if (args.Contains("--smoke"))
{
    using var scope = app.Services.CreateScope();
    var session = scope.ServiceProvider.GetRequiredService<WorkshopSession>();
    session.Unlock(Environment.GetEnvironmentVariable("WORKSHOP_SMOKE_PASSWORD") ?? "");
    session.Submit(new("Alex", "gingerbread-7", WorkshopData.SampleLetter));
    foreach (var elf in Enum.GetValues<Elf>())
    {
        await session.EnableAsync(elf);
        await session.RunNextAsync();
        Console.WriteLine($"{elf}: {session.Steps[(int)elf].Status}, version {session.Steps[(int)elf].Version}");
    }
    if (session.Order?.DeliveredHouseId != "gingerbread-7") throw new InvalidOperationException("Smoke test failed destination validation.");
    Console.WriteLine($"Verified five-agent delivery: DEMO-{session.Order.Id:N}-{session.Order.DeliveredHouseId}");
    return;
}
app.Run();
