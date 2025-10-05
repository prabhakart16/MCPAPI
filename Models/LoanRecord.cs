namespace LoanReconciliationMCP.Models;

public class LoanRecord
{
    public string LoanID { get; set; } = string.Empty;
    public string BorrowerName { get; set; } = string.Empty;
    public decimal Servicer_LoanAmount { get; set; }
    public decimal FNMA_LoanAmount { get; set; }
    public decimal DifferenceAmount { get; set; }
    public string ReconciledStatus { get; set; } = string.Empty;

    // Computed property for easy reconciliation checks
    public bool HasMismatch => Math.Abs(Servicer_LoanAmount - FNMA_LoanAmount) > 0.01m;

    // Calculate difference if not already set
    public void CalculateDifference()
    {
        DifferenceAmount = Servicer_LoanAmount - FNMA_LoanAmount;
    }
}

public class McpRequest
{
    public string Query { get; set; } = string.Empty;
    public Dictionary<string, object>? Parameters { get; set; }
}

public class McpResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public object? Data { get; set; }
    public int RecordCount { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class QueryResult
{
    public List<LoanRecord> Records { get; set; } = new();
    public string QueryInterpretation { get; set; } = string.Empty;
    public Dictionary<string, object>? Aggregations { get; set; }
}