using FixTrack.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddFixTrackApiBehavior();
builder.Services.AddFixTrackPersistence();
builder.Services.AddFixTrackAiService();
builder.Services.AddFixTrackAlerts();
builder.Services.AddFixTrackAuth();
builder.Services.AddFixTrackRateLimiting();
builder.Services.AddFixTrackOpenApi();
var app = builder.Build();
app.UseFixTrackErrorHandling();
app.MapFixTrackOpenApi();
app.UseFixTrackAuth();
app.UseRateLimiter();
await app.InitializeDatabaseAsync();
// Every controller action needs a signed-in user unless it says [AllowAnonymous] (login, public tracking).
// Not a global fallback policy: that would also turn unknown URLs (404) and wrong methods (405) into 401.
app.MapControllers().RequireAuthorization();
app.MapHealth();
app.MapGreeting();
app.Run();
