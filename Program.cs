using Microsoft.EntityFrameworkCore;
using SimplePasskeys.Data;
using Fido2NetLib;
using Fido2NetLib.Development;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();

// Add memory cache for challenge storage
builder.Services.AddMemoryCache();

// Configure Entity Framework with SQLite
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") 
        ?? "Data Source=passkeys.db"));

// Add Fido2 services - configure for localhost development  
builder.Services.AddScoped<IFido2>(provider =>
    new Fido2(new Fido2Configuration
    {
        ServerDomain = "localhost",
        ServerName = "Simple Passkeys Demo",
        Origins = new HashSet<string> { "http://localhost:5000" },
        TimestampDriftTolerance = 300000 // 5 minutes
    }));

// Add API documentation
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Simple Passkeys API", Version = "v1" });
});

// Add CORS for development
builder.Services.AddCors(options =>
{
    options.AddPolicy("DevPolicy", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline
// Enable Swagger for demo purposes (normally only in Development)
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Simple Passkeys API v1");
    c.RoutePrefix = "swagger"; // Serve Swagger UI at /swagger
});

if (app.Environment.IsDevelopment())
{
    app.UseCors("DevPolicy");
}

app.UseHttpsRedirection();

// Configure default files (index.html) - must come before UseStaticFiles
app.UseDefaultFiles();
app.UseStaticFiles(); // Enable serving static files

app.UseRouting();
app.UseAuthorization();
app.MapControllers();

// Ensure database is created
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    context.Database.EnsureCreated();
}

app.Run();
