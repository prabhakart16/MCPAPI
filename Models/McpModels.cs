using System.Text.Json.Serialization;

namespace LoanReconciliationMCP.Models;

// MCP Tool Request/Response Models
public class McpToolRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("arguments")]
    public Dictionary<string, object>? Arguments { get; set; }
}

public class McpToolResponse
{
    [JsonPropertyName("content")]
    public List<McpContent> Content { get; set; } = new();

    [JsonPropertyName("isError")]
    public bool IsError { get; set; }
}

public class McpContent
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "text";

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("data")]
    public object? Data { get; set; }

    [JsonPropertyName("mimeType")]
    public string? MimeType { get; set; }
}

// MCP Prompt Models
public class McpPrompt
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("arguments")]
    public List<McpPromptArgument>? Arguments { get; set; }
}

public class McpPromptArgument
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("required")]
    public bool Required { get; set; }
}

// MCP Resource Models
public class McpResource
{
    [JsonPropertyName("uri")]
    public string Uri { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("mimeType")]
    public string? MimeType { get; set; }
}

// MCP Server Info
public class McpServerInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "Loan Reconciliation MCP Server";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("protocolVersion")]
    public string ProtocolVersion { get; set; } = "2024-11-05";

    [JsonPropertyName("capabilities")]
    public McpCapabilities Capabilities { get; set; } = new();
}

public class McpCapabilities
{
    [JsonPropertyName("tools")]
    public Dictionary<string, object>? Tools { get; set; }

    [JsonPropertyName("prompts")]
    public Dictionary<string, object>? Prompts { get; set; }

    [JsonPropertyName("resources")]
    public Dictionary<string, object>? Resources { get; set; }
}

// Query-specific models
public class LoanQueryArguments
{
    [JsonPropertyName("query")]
    public string? Query { get; set; }

    [JsonPropertyName("loanId")]
    public string? LoanId { get; set; }

    [JsonPropertyName("threshold")]
    public decimal? Threshold { get; set; }

    [JsonPropertyName("limit")]
    public int? Limit { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}