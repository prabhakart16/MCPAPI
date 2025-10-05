using LoanReconciliationMCP.Models;
using System.Text.RegularExpressions;

namespace LoanReconciliationMCP.Services;

public interface IQueryService
{
    Task<QueryResult> ProcessNaturalLanguageQueryAsync(string query, Dictionary<string, object>? parameters = null);
}

public class QueryService : IQueryService
{
    private readonly IExcelService _excelService;
    private readonly ILogger<QueryService> _logger;

    public QueryService(IExcelService excelService, ILogger<QueryService> logger)
    {
        _excelService = excelService;
        _logger = logger;
    }

    public async Task<QueryResult> ProcessNaturalLanguageQueryAsync(string query, Dictionary<string, object>? parameters = null)
    {
        var loans = await _excelService.LoadLoansAsync();
        var normalizedQuery = query.ToLowerInvariant();

        var result = new QueryResult
        {
            QueryInterpretation = DetermineQueryIntent(normalizedQuery)
        };

        // Pattern matching for common queries
        if (IsReconciliationQuery(normalizedQuery))
        {
            result.Records = loans.Where(l => l.HasMismatch).ToList();
            result.Aggregations = new Dictionary<string, object>
            {
                ["TotalMismatches"] = result.Records.Count,
                ["TotalDifference"] = result.Records.Sum(l => Math.Abs(l.DifferenceAmount)),
                ["AverageDifference"] = result.Records.Any() ? result.Records.Average(l => Math.Abs(l.DifferenceAmount)) : 0
            };
        }
        else if (IsDifferenceGreaterThanQuery(normalizedQuery, out decimal threshold))
        {
            result.Records = loans.Where(l => Math.Abs(l.DifferenceAmount) > threshold).ToList();
            result.Aggregations = new Dictionary<string, object>
            {
                ["Threshold"] = threshold,
                ["MatchingRecords"] = result.Records.Count
            };
        }
        else if (IsUnreconciledQuery(normalizedQuery))
        {
            result.Records = loans.Where(l =>
                l.ReconciledStatus.Equals("unreconciled", StringComparison.OrdinalIgnoreCase) ||
                l.ReconciledStatus.Equals("pending", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        else if (IsReconciledQuery(normalizedQuery))
        {
            result.Records = loans.Where(l =>
                l.ReconciledStatus.Equals("reconciled", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        else if (IsLoanIDQuery(normalizedQuery, out string? loanId))
        {
            result.Records = loans.Where(l =>
                l.LoanID.Contains(loanId!, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        else if (IsBorrowerQuery(normalizedQuery, out string? borrowerName))
        {
            result.Records = loans.Where(l =>
                l.BorrowerName.Contains(borrowerName!, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        else if (IsAmountRangeQuery(normalizedQuery, out decimal minAmount, out decimal maxAmount))
        {
            result.Records = loans.Where(l =>
                l.Servicer_LoanAmount >= minAmount && l.Servicer_LoanAmount <= maxAmount).ToList();
        }
        else if (IsTopQuery(normalizedQuery, out int topCount))
        {
            result.Records = loans
                .OrderByDescending(l => Math.Abs(l.DifferenceAmount))
                .Take(topCount)
                .ToList();
        }
        else
        {
            // Default: return all records
            result.Records = loans;
            result.QueryInterpretation = "Returning all loan records (no specific filter applied)";
        }

        _logger.LogInformation("Processed query: {Query}, returned {Count} records", query, result.Records.Count);
        return result;
    }

    private string DetermineQueryIntent(string query)
    {
        if (IsReconciliationQuery(query))
            return "Finding loans with mismatches between Servicer and FNMA amounts";
        if (IsDifferenceGreaterThanQuery(query, out decimal threshold))
            return $"Finding loans with difference greater than {threshold}";
        if (IsUnreconciledQuery(query))
            return "Finding unreconciled loans";
        if (IsReconciledQuery(query))
            return "Finding reconciled loans";
        if (IsLoanIDQuery(query, out _))
            return "Searching by Loan ID";
        if (IsBorrowerQuery(query, out _))
            return "Searching by Borrower Name";
        if (IsAmountRangeQuery(query, out decimal min, out decimal max))
            return $"Finding loans with amounts between {min} and {max}";
        if (IsTopQuery(query, out int count))
            return $"Finding top {count} loans by difference amount";

        return "General query - returning all records";
    }

    private bool IsReconciliationQuery(string query)
    {
        var keywords = new[] { "reconcile", "mismatch", "difference", "discrepancy", "not match", "don't match" };
        return keywords.Any(k => query.Contains(k));
    }

    private bool IsDifferenceGreaterThanQuery(string query, out decimal threshold)
    {
        threshold = 0;
        var match = Regex.Match(query, @"difference[^\d]*>\s*(\d+(?:\.\d+)?)|>\s*(\d+(?:\.\d+)?)");
        if (match.Success)
        {
            var value = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
            return decimal.TryParse(value, out threshold);
        }
        return false;
    }

    private bool IsUnreconciledQuery(string query)
    {
        return query.Contains("unreconciled") || query.Contains("not reconciled") || query.Contains("pending");
    }

    private bool IsReconciledQuery(string query)
    {
        return query.Contains("reconciled") && !query.Contains("unreconciled") && !query.Contains("not reconciled");
    }

    private bool IsLoanIDQuery(string query, out string? loanId)
    {
        loanId = null;
        var match = Regex.Match(query, @"loan\s*id\s*[:\-]?\s*[""']?([a-z0-9\-]+)[""']?", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            loanId = match.Groups[1].Value;
            return true;
        }
        return false;
    }

    private bool IsBorrowerQuery(string query, out string? borrowerName)
    {
        borrowerName = null;
        var match = Regex.Match(query, @"borrower\s*[:\-]?\s*[""']?([a-z\s]+)[""']?", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            borrowerName = match.Groups[1].Value.Trim();
            return true;
        }
        return false;
    }

    private bool IsAmountRangeQuery(string query, out decimal minAmount, out decimal maxAmount)
    {
        minAmount = 0;
        maxAmount = decimal.MaxValue;
        var match = Regex.Match(query, @"between\s*(\d+(?:\.\d+)?)\s*and\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return decimal.TryParse(match.Groups[1].Value, out minAmount) &&
                   decimal.TryParse(match.Groups[2].Value, out maxAmount);
        }
        return false;
    }

    private bool IsTopQuery(string query, out int topCount)
    {
        topCount = 0;
        var match = Regex.Match(query, @"top\s*(\d+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return int.TryParse(match.Groups[1].Value, out topCount);
        }
        return false;
    }
}