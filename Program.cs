using LoanReconciliationMCP.Services;
using LoanReconciliationMCP.MCP;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Loan Reconciliation MCP Server",
        Version = "v1",
        Description = @"MCP (Model Context Protocol) Server for Excel-based loan reconciliation.

## MCP Protocol Endpoints:
- GET /api/mcp/info - Server information and capabilities
- GET /api/mcp/tools/list - List all available tools
- POST /api/mcp/tools/call - Execute a tool
- GET /api/mcp/prompts/list - List all available prompts
- POST /api/mcp/prompts/get - Get a specific prompt
- GET /api/mcp/resources/list - List all available resources
- POST /api/mcp/resources/read - Read a specific resource

## MCP Tools Available:
1. query_loans - Natural language query support
2. get_loan_by_id - Get specific loan details
3. get_mismatches - Find reconciliation mismatches
4. get_statistics - Get dataset statistics
5. reconcile_loans - Perform reconciliation analysis
6. get_top_mismatches - Get top N mismatches

## MCP Prompts:
1. reconciliation_analysis - Analyze reconciliation data
2. reconciliation_report - Generate comprehensive report
3. mismatch_investigation - Investigate specific mismatches"
    });
});

// Register custom services
builder.Services.AddSingleton<IExcelService, ExcelService>();
builder.Services.AddScoped<IQueryService, QueryService>();

// Register MCP services
builder.Services.AddScoped<IMcpToolExecutor, McpToolExecutor>();
builder.Services.AddScoped<ILoanMcpServer, LoanMcpServer>();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add logging
builder.Services.AddLogging(logging =>
{
    logging.AddConsole();
    logging.AddDebug();
    logging.SetMinimumLevel(LogLevel.Information);
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Loan Reconciliation MCP Server v1");
        c.RoutePrefix = string.Empty; // Swagger UI at root
    });
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

// Warm up the cache on startup
using (var scope = app.Services.CreateScope())
{
    var excelService = scope.ServiceProvider.GetRequiredService<IExcelService>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        await excelService.LoadLoansAsync();
        logger.LogInformation("✓ Excel data pre-loaded successfully");
        logger.LogInformation("✓ MCP Server ready at http://localhost:5000");
        logger.LogInformation("✓ Swagger UI available at http://localhost:5000");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "⚠ Failed to pre-load Excel data. Will load on first request.");
    }
}

app.Run();