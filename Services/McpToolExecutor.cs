using LoanReconciliationMCP.Models;
using LoanReconciliationMCP.Services;
using System.Text.Json;

namespace LoanReconciliationMCP.MCP;

public interface IMcpToolExecutor
{
    Task<McpToolResponse> ExecuteToolAsync(McpToolRequest request);
    List<McpToolDefinition> GetToolDefinitions();
}

public class McpToolDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Dictionary<string, object> InputSchema { get; set; } = new();
}

public class McpToolExecutor : IMcpToolExecutor
{
    private readonly IExcelService _excelService;
    private readonly IQueryService _queryService;
    private readonly ILogger<McpToolExecutor> _logger;

    public McpToolExecutor(
        IExcelService excelService,
        IQueryService queryService,
        ILogger<McpToolExecutor> logger)
    {
        _excelService = excelService;
        _queryService = queryService;
        _logger = logger;
    }

    public List<McpToolDefinition> GetToolDefinitions()
    {
        return new List<McpToolDefinition>
        {
            new McpToolDefinition
            {
                Name = "query_loans",
                Description = "Query loan records using natural language. Supports finding mismatches, filtering by amount, status, or loan ID.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["query"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "Natural language query (e.g., 'find mismatches', 'show loans > 1000', 'unreconciled loans')"
                        }
                    },
                    ["required"] = new[] { "query" }
                }
            },
            new McpToolDefinition
            {
                Name = "get_loan_by_id",
                Description = "Retrieve a specific loan record by its Loan ID.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["loanId"] = new Dictionary<string, object>
                        {
                            ["type"] = "string",
                            ["description"] = "The loan ID to retrieve (e.g., 'LOAN-0001')"
                        }
                    },
                    ["required"] = new[] { "loanId" }
                }
            },
            new McpToolDefinition
            {
                Name = "get_mismatches",
                Description = "Find all loans where Servicer_LoanAmount and FNMA_LoanAmount don't match, optionally filtered by a threshold.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["threshold"] = new Dictionary<string, object>
                        {
                            ["type"] = "number",
                            ["description"] = "Minimum difference amount to include (optional)"
                        }
                    }
                }
            },
            new McpToolDefinition
            {
                Name = "get_statistics",
                Description = "Get comprehensive statistics about all loan records including total counts, amounts, and reconciliation status.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>()
                }
            },
            new McpToolDefinition
            {
                Name = "reconcile_loans",
                Description = "Perform reconciliation between Servicer and FNMA loan amounts, returning all mismatches with detailed analysis.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["includeReconciled"] = new Dictionary<string, object>
                        {
                            ["type"] = "boolean",
                            ["description"] = "Include already reconciled loans in the result (default: false)"
                        }
                    }
                }
            },
            new McpToolDefinition
            {
                Name = "get_top_mismatches",
                Description = "Get the top N loans with the largest mismatches between Servicer and FNMA amounts.",
                InputSchema = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["limit"] = new Dictionary<string, object>
                        {
                            ["type"] = "integer",
                            ["description"] = "Number of top mismatches to return (default: 10)"
                        }
                    }
                }
            }
        };
    }

    public async Task<McpToolResponse> ExecuteToolAsync(McpToolRequest request)
    {
        try
        {
            _logger.LogInformation("Executing MCP tool: {ToolName}", request.Name);

            return request.Name switch
            {
                "query_loans" => await ExecuteQueryLoansAsync(request.Arguments),
                "get_loan_by_id" => await ExecuteGetLoanByIdAsync(request.Arguments),
                "get_mismatches" => await ExecuteGetMismatchesAsync(request.Arguments),
                "get_statistics" => await ExecuteGetStatisticsAsync(),
                "reconcile_loans" => await ExecuteReconcileLoansAsync(request.Arguments),
                "get_top_mismatches" => await ExecuteGetTopMismatchesAsync(request.Arguments),
                _ => CreateErrorResponse($"Unknown tool: {request.Name}")
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing tool {ToolName}", request.Name);
            return CreateErrorResponse(ex.Message);
        }
    }

    private async Task<McpToolResponse> ExecuteQueryLoansAsync(Dictionary<string, object>? args)
    {
        var query = args?.GetValueOrDefault("query")?.ToString() ?? "";
        var result = await _queryService.ProcessNaturalLanguageQueryAsync(query);

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Found {result.Records.Count} loan(s) matching: {result.QueryInterpretation}"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = new
                    {
                        records = result.Records,
                        aggregations = result.Aggregations,
                        count = result.Records.Count
                    }
                }
            }
        };
    }

    private async Task<McpToolResponse> ExecuteGetLoanByIdAsync(Dictionary<string, object>? args)
    {
        var loanId = args?.GetValueOrDefault("loanId")?.ToString();
        if (string.IsNullOrEmpty(loanId))
            return CreateErrorResponse("loanId is required");

        var loans = await _excelService.LoadLoansAsync();
        var loan = loans.FirstOrDefault(l => l.LoanID.Equals(loanId, StringComparison.OrdinalIgnoreCase));

        if (loan == null)
            return CreateErrorResponse($"Loan {loanId} not found");

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Loan {loan.LoanID} - {loan.BorrowerName}"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = loan
                }
            }
        };
    }

    private async Task<McpToolResponse> ExecuteGetMismatchesAsync(Dictionary<string, object>? args)
    {
        var threshold = args?.GetValueOrDefault("threshold") != null
            ? Convert.ToDecimal(args["threshold"])
            : 0m;

        var loans = await _excelService.LoadLoansAsync();
        var mismatches = loans
            .Where(l => Math.Abs(l.DifferenceAmount) > threshold)
            .ToList();

        var totalDiff = mismatches.Sum(l => Math.Abs(l.DifferenceAmount));
        var avgDiff = mismatches.Any() ? mismatches.Average(l => Math.Abs(l.DifferenceAmount)) : 0;

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Found {mismatches.Count} mismatches with total difference of ${totalDiff:N2}"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = new
                    {
                        mismatches,
                        summary = new
                        {
                            count = mismatches.Count,
                            totalDifference = totalDiff,
                            averageDifference = avgDiff,
                            threshold
                        }
                    }
                }
            }
        };
    }

    private async Task<McpToolResponse> ExecuteGetStatisticsAsync()
    {
        var loans = await _excelService.LoadLoansAsync();

        var stats = new
        {
            totalLoans = loans.Count,
            totalMismatches = loans.Count(l => l.HasMismatch),
            reconciledCount = loans.Count(l => l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)),
            unreconciledCount = loans.Count(l => !l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)),
            totalServicerAmount = loans.Sum(l => l.Servicer_LoanAmount),
            totalFNMAAmount = loans.Sum(l => l.FNMA_LoanAmount),
            totalDifference = loans.Sum(l => Math.Abs(l.DifferenceAmount)),
            averageLoanAmount = loans.Average(l => l.Servicer_LoanAmount),
            largestMismatch = loans.Max(l => Math.Abs(l.DifferenceAmount))
        };

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Dataset contains {stats.totalLoans} loans with {stats.totalMismatches} mismatches"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = stats
                }
            }
        };
    }

    private async Task<McpToolResponse> ExecuteReconcileLoansAsync(Dictionary<string, object>? args)
    {
        bool includeReconciled = false;
        if (args?.GetValueOrDefault("includeReconciled") is object val)
        {
            if (val is bool b)
            {
                includeReconciled = b;
            }
            else if (val is System.Text.Json.JsonElement je &&
                     (je.ValueKind == System.Text.Json.JsonValueKind.True || je.ValueKind == System.Text.Json.JsonValueKind.False))
            {
                includeReconciled = je.GetBoolean();
            }
            else if (val is string s && bool.TryParse(s, out var parsed))
            {
                includeReconciled = parsed;
            }
        }

        var loans = await _excelService.LoadLoansAsync();
        var results = includeReconciled
            ? loans
            : loans.Where(l => l.HasMismatch).ToList();

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Reconciliation complete: {results.Count(l => l.HasMismatch)} mismatches found"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = new
                    {
                        results,
                        summary = new
                        {
                            totalProcessed = results.Count,
                            mismatches = results.Count(l => l.HasMismatch),
                            reconciled = results.Count(l => !l.HasMismatch)
                        }
                    }
                }
            }
        };
    }

    private async Task<McpToolResponse> ExecuteGetTopMismatchesAsync(Dictionary<string, object>? args)
    {
        var limit = args?.GetValueOrDefault("limit") != null
            ? Convert.ToInt32(args["limit"])
            : 10;

        var loans = await _excelService.LoadLoansAsync();
        var topMismatches = loans
            .OrderByDescending(l => Math.Abs(l.DifferenceAmount))
            .Take(limit)
            .ToList();

        return new McpToolResponse
        {
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Top {topMismatches.Count} loans with largest mismatches"
                },
                new McpContent
                {
                    Type = "resource",
                    MimeType = "application/json",
                    Data = topMismatches
                }
            }
        };
    }

    private McpToolResponse CreateErrorResponse(string message)
    {
        return new McpToolResponse
        {
            IsError = true,
            Content = new List<McpContent>
            {
                new McpContent
                {
                    Type = "text",
                    Text = $"Error: {message}"
                }
            }
        };
    }
}