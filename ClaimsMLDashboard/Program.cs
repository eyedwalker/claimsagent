using ClaimsMLDashboard.Components;
using ClaimsMLDashboard.Services;
using ClaimsMLFramework.Application.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Add Controllers for API endpoints
builder.Services.AddControllers();

// Add CORS for browser extension
builder.Services.AddCors(options =>
{
    options.AddPolicy("BrowserExtension", policy =>
    {
        policy.WithOrigins("https://pm-ci.eyefinity.com")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
    
    // Add a permissive policy for development
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Add custom services
builder.Services.AddSingleton<ExtractionStatusService>();
builder.Services.AddSingleton<MLModelService>();
builder.Services.AddSingleton<CarrierStatsService>();
builder.Services.AddScoped<OrderPricingService>();

var app = builder.Build();

// CORS must be the very first middleware
app.UseCors("AllowAll");

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Map API controllers
app.MapControllers();

app.Run();
