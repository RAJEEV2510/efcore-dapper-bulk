using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PlateLabelMapping.Api;
using PlateLabelMapping.Api.Data;
using PlateLabelMapping.Api.Repositories;

var builder = WebApplication.CreateBuilder(args);

// Map snake_case columns to PascalCase props for Dapper queries.
DefaultTypeMap.MatchNamesWithUnderscores = true;

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Missing connection string 'Postgres'.");

// Single shared NpgsqlDataSource: pooled connections for both EF Core and Dapper.
var dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
builder.Services.AddSingleton(dataSource);

builder.Services.AddDbContext<AppDbContext>(opts => opts.UseNpgsql(dataSource));

// Separate context for the lazy-loading demo endpoint. Lazy proxies stay scoped to
// this one context so the rest of the app can't accidentally trigger N+1 queries.
builder.Services.AddDbContext<LazyAppDbContext>(opts =>
    opts.UseNpgsql(dataSource).UseLazyLoadingProxies());

builder.Services.Configure<BulkLimitsOptions>(
    builder.Configuration.GetSection(BulkLimitsOptions.SectionName));

builder.Services.AddScoped<IPlateNumberRepository, PlateNumberRepository>();
builder.Services.AddScoped<ILabelRepository, LabelRepository>();
builder.Services.AddScoped<IBulkMappingRepository, BulkMappingRepository>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "PlateLabelMapping API",
        Version = "v1",
        Description = "CRUD + bulk-mapping showcase: EF Core for single rows, Dapper for bulk."
    });
});

var app = builder.Build();

// Apply pending migrations on startup so the demo runs against an up-to-date schema.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.MapControllers();

app.Run();
