using LoanReconciliationMCP.Models;
using System.Text.Json;

namespace LoanReconciliationMCP.MCP;

public interface ILoanMcpServer
{
    McpServerInfo GetServerInfo();
    List<McpToolDefinition> ListTools();
    Task<McpToolResponse> CallToolAsync(McpToolRequest request);
    List<McpPrompt> ListPrompts();
    Task<string> GetPromptAsync(string promptName, Dictionary<string, object>? arguments);
    List<McpResource> ListResources();
}

public class LoanMcpServer : ILoanMcpServer
{
    private readonly IMcpToolExecutor _toolExecutor;
    private readonly ILogger<LoanMcpServer> _logger;

    public LoanMcpServer(IMcpToolExecutor toolExecutor, ILogger<LoanMcpServer> logger)
    {
        _toolExecutor = toolExecutor;
        _logger = logger;
    }

    public McpServerInfo GetServerInfo()
    {
        return new McpServerInfo
        {
            Name = "Loan Reconciliation MCP Server",
            Version = "1.0.0",
            ProtocolVersion = "2024-11-05",
            Capabilities = new McpCapabilities
            {
                Tools = new Dictionary<string, object>
                {
                    ["listChanged"] = false
                },
                Prompts = new Dictionary<string, object>
                {
                    ["listChanged"] = false
                },
                Resources = new Dictionary<string, object>
                {
                    ["subscribe"] = false,
                    ["listChanged"] = false
                }
            }
        };
    }

    public List<McpToolDefinition> ListTools()
    {
        _logger.LogInformation("Listing available MCP tools");
        return _toolExecutor.GetToolDefinitions();
    }

    public async Task<McpToolResponse> CallToolAsync(McpToolRequest request)
    {
        _logger.LogInformation("Calling MCP tool: {ToolName}", request.Name);
        return await _toolExecutor.ExecuteToolAsync(request);
    }

    public List<McpPrompt> ListPrompts()
    {
        return new List<McpPrompt>
        {
            new McpPrompt
            {
                Name = "reconciliation_analysis",
                Description = "Analyze loan reconciliation data and provide insights",
                Arguments = new List<McpPromptArgument>
                {
                    new McpPromptArgument
                    {
                        Name = "focusArea",
                        Description = "Area to focus on: 'mismatches', 'statistics', or 'specific_loan'",
                        Required = false
                    },
                    new McpPromptArgument
                    {
                        Name = "loanId",
                        Description = "Specific loan ID to analyze (required if focusArea is 'specific_loan')",
                        Required = false
                    }
                }
            },
            new McpPrompt
            {
                Name = "reconciliation_report",
                Description = "Generate a comprehensive reconciliation report",
                Arguments = new List<McpPromptArgument>
                {
                    new McpPromptArgument
                    {
                        Name = "includeDetails",
                        Description = "Include detailed loan information (true/false)",
                        Required = false
                    }
                }
            },
            new McpPrompt
            {
                Name = "mismatch_investigation",
                Description = "Guide investigation of specific loan mismatches",
                Arguments = new List<McpPromptArgument>
                {
                    new McpPromptArgument
                    {
                        Name = "threshold",
                        Description = "Minimum difference amount to investigate",
                        Required = false
                    }
                }
            }
        };
    }

    public async Task<string> GetPromptAsync(string promptName, Dictionary<string, object>? arguments)
    {
        _logger.LogInformation("Getting prompt: {PromptName}", promptName);

        return promptName switch
        {
            "reconciliation_analysis" => await GetReconciliationAnalysisPrompt(arguments),
            "reconciliation_report" => await GetReconciliationReportPrompt(arguments),
            "mismatch_investigation" => await GetMismatchInvestigationPrompt(arguments),
            _ => throw new ArgumentException($"Unknown prompt: {promptName}")
        };
    }

    private async Task<string> GetReconciliationAnalysisPrompt(Dictionary<string, object>? arguments)
    {
        var focusArea = arguments?.GetValueOrDefault("focusArea")?.ToString() ?? "mismatches";
        var loanId = arguments?.GetValueOrDefault("loanId")?.ToString();

        var prompt = $@"You are analyzing loan reconciliation data from a financial dataset.

Focus Area: {focusArea}
{(loanId != null ? $"Loan ID: {loanId}" : "")}

Available Tools:
- query_loans: Search loans using natural language
- get_mismatches: Find all loans with discrepancies
- get_statistics: Get overall dataset statistics
- get_loan_by_id: Retrieve specific loan details

Please analyze the data and provide:
1. Key findings and insights
2. Any patterns or trends in the mismatches
3. Recommendations for resolution
4. Risk assessment for unreconciled loans

Start by calling the appropriate tool(s) to gather the necessary data.";

        return await Task.FromResult(prompt);
    }

    private async Task<string> GetReconciliationReportPrompt(Dictionary<string, object>? arguments)
    {
        var includeDetails = arguments?.GetValueOrDefault("includeDetails")?.ToString()?.ToLower() == "true";

        var prompt = $@"Generate a comprehensive loan reconciliation report.

Report Requirements:
- Executive Summary of reconciliation status
- Total loans processed and reconciliation rate
- Breakdown of mismatches by severity
- Financial impact analysis (total difference amounts)
{(includeDetails ? "- Detailed list of all mismatched loans with analysis" : "")}
- Recommendations for next steps

Use the following tools to gather data:
1. get_statistics - for overall metrics
2. get_mismatches - for discrepancy details
3. get_top_mismatches - for priority items

Format the report in a clear, professional manner suitable for management review.";

        return await Task.FromResult(prompt);
    }

    private async Task<string> GetMismatchInvestigationPrompt(Dictionary<string, object>? arguments)
    {
        var threshold = arguments?.GetValueOrDefault("threshold")?.ToString() ?? "1000";

        var prompt = $@"Investigate loan mismatches exceeding ${threshold}.

Investigation Steps:
1. Identify all loans with differences above the threshold
2. For each significant mismatch:
   - Analyze the borrower information
   - Calculate the percentage difference
   - Assess the reconciliation status
3. Categorize mismatches by severity
4. Provide root cause analysis suggestions
5. Recommend resolution priorities

Use these tools:
- get_mismatches (threshold: {threshold})
- query_loans (for additional context)

Provide a structured investigation report with actionable items.";

        return await Task.FromResult(prompt);
    }

    public List<McpResource> ListResources()
    {
        return new List<McpResource>
        {
            new McpResource
            {
                Uri = "loan://dataset/all",
                Name = "All Loan Records",
                Description = "Complete dataset of all loan records from Excel",
                MimeType = "application/json"
            },
            new McpResource
            {
                Uri = "loan://dataset/mismatches",
                Name = "Loan Mismatches",
                Description = "Loans with discrepancies between Servicer and FNMA amounts",
                MimeType = "application/json"
            },
            new McpResource
            {
                Uri = "loan://dataset/statistics",
                Name = "Dataset Statistics",
                Description = "Aggregated statistics and metrics for the loan dataset",
                MimeType = "application/json"
            },
            new McpResource
            {
                Uri = "loan://dataset/reconciled",
                Name = "Reconciled Loans",
                Description = "Loans that have been successfully reconciled",
                MimeType = "application/json"
            },
            new McpResource
            {
                Uri = "loan://dataset/unreconciled",
                Name = "Unreconciled Loans",
                Description = "Loans pending reconciliation",
                MimeType = "application/json"
            }
        };
    }
}