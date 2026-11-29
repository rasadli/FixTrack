using FixTrack.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddFixTrackApiBehavior();
builder.Services.AddFixTrackPersistence();
builder.Services.AddFixTrackOpenApi();
var app = builder.Build();
await app.InitializeDatabaseAsync();
app.UseFixTrackErrorHandling();
app.MapFixTrackOpenApi();
app.MapControllers();
app.MapHealth();
app.MapGreeting();
app.Run();
