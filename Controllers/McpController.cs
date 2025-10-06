using LoanReconciliationMCP.Models;
using LoanReconciliationMCP.Services;
using LoanReconciliationMCP.MCP;
using Microsoft.AspNetCore.Mvc;

namespace LoanReconciliationMCP.Controllers;

[ApiController]
[Route("api/mcp")]
public class McpController : ControllerBase
{
    private readonly ILoanMcpServer _mcpServer;
    private readonly IExcelService _excelService;
    private readonly ILogger<McpController> _logger;

    public McpController(
        ILoanMcpServer mcpServer,
        IExcelService excelService,
        ILogger<McpController> logger)
    {
        _mcpServer = mcpServer;
        _excelService = excelService;
        _logger = logger;
    }

    /// <summary>
    /// MCP Protocol: Get server information and capabilities
    /// </summary>
    [HttpGet("info")]
    [ProducesResponseType(typeof(McpServerInfo), 200)]
    public IActionResult GetServerInfo()
    {
        var info = _mcpServer.GetServerInfo();
        return Ok(info);
    }

    /// <summary>
    /// MCP Protocol: List all available tools
    /// </summary>
    [HttpGet("tools/list")]
    [ProducesResponseType(typeof(List<McpToolDefinition>), 200)]
    public IActionResult ListTools()
    {
        var tools = _mcpServer.ListTools();
        return Ok(new { tools });
    }

    /// <summary>
    /// MCP Protocol: Execute a tool
    /// </summary>
    [HttpPost("tools/call")]
    [ProducesResponseType(typeof(McpToolResponse), 200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> CallTool([FromBody] McpToolRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { error = "Tool name is required" });
        }

        try
        {
            var response = await _mcpServer.CallToolAsync(request);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling tool: {ToolName}", request.Name);
            return StatusCode(500, new McpToolResponse
            {
                IsError = true,
                Content = new List<McpContent>
                {
                    new McpContent
                    {
                        Type = "text",
                        Text = $"Error: {ex.Message}"
                    }
                }
            });
        }
    }

    /// <summary>
    /// MCP Protocol: List all available prompts
    /// </summary>
    [HttpGet("prompts/list")]
    [ProducesResponseType(typeof(List<McpPrompt>), 200)]
    public IActionResult ListPrompts()
    {
        var prompts = _mcpServer.ListPrompts();
        return Ok(new { prompts });
    }

    /// <summary>
    /// MCP Protocol: Get a specific prompt
    /// </summary>
    [HttpPost("prompts/get")]
    [ProducesResponseType(typeof(string), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetPrompt([FromBody] McpPromptRequest request)
    {
        try
        {
            var prompt = await _mcpServer.GetPromptAsync(request.Name, request.Arguments);
            return Ok(new
            {
                description = $"Prompt: {request.Name}",
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = new
                        {
                            type = "text",
                            text = prompt
                        }
                    }
                }
            });
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    /// <summary>
    /// MCP Protocol: List all available resources
    /// </summary>
    [HttpGet("resources/list")]
    [ProducesResponseType(typeof(List<McpResource>), 200)]
    public IActionResult ListResources()
    {
        var resources = _mcpServer.ListResources();
        return Ok(new { resources });
    }

    /// <summary>
    /// MCP Protocol: Read a specific resource
    /// </summary>
    [HttpPost("resources/read")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> ReadResource([FromBody] McpResourceRequest request)
    {
        try
        {
            var loans = await _excelService.LoadLoansAsync();

            object resourceData = request.Uri switch
            {
                "loan://dataset/all" => new { loans, count = loans.Count },
                "loan://dataset/mismatches" => new
                {
                    loans = loans.Where(l => l.HasMismatch).ToList(),
                    count = loans.Count(l => l.HasMismatch)
                },
                "loan://dataset/reconciled" => new
                {
                    loans = loans.Where(l => l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)).ToList(),
                    count = loans.Count(l => l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase))
                },
                "loan://dataset/unreconciled" => new
                {
                    loans = loans.Where(l => !l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)).ToList(),
                    count = loans.Count(l => !l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase))
                },
                "loan://dataset/statistics" => new
                {
                    totalLoans = loans.Count,
                    totalMismatches = loans.Count(l => l.HasMismatch),
                    reconciledCount = loans.Count(l => l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)),
                    totalServicerAmount = loans.Sum(l => l.Servicer_LoanAmount),
                    totalFNMAAmount = loans.Sum(l => l.FNMA_LoanAmount),
                    totalDifference = loans.Sum(l => Math.Abs(l.DifferenceAmount))
                },
                _ => throw new ArgumentException($"Unknown resource URI: {request.Uri}")
            };

            return Ok(new
            {
                contents = new[]
                {
                    new
                    {
                        uri = request.Uri,
                        mimeType = "application/json",
                        text = System.Text.Json.JsonSerializer.Serialize(resourceData, new System.Text.Json.JsonSerializerOptions
                        {
                            WriteIndented = true
                        })
                    }
                }
            });
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading resource: {Uri}", request.Uri);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Legacy endpoint: Get all loans (non-MCP)
    /// </summary>
    [HttpGet("loans")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> GetAllLoans()
    {
        try
        {
            var loans = await _excelService.LoadLoansAsync();
            return Ok(new
            {
                success = true,
                message = "Retrieved all loan records",
                data = loans,
                recordCount = loans.Count,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving loans");
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// Legacy endpoint: Refresh data (non-MCP)
    /// </summary>
    [HttpPost("refresh")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> RefreshData()
    {
        try
        {
            await _excelService.RefreshDataAsync();
            return Ok(new
            {
                success = true,
                message = "Data refreshed successfully",
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing data");
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }
}

// Additional request models
public class McpPromptRequest
{
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, object>? Arguments { get; set; }
}

public class McpResourceRequest
{
    public string Uri { get; set; } = string.Empty;
}