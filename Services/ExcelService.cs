using LoanReconciliationMCP.Models;
using OfficeOpenXml;

namespace LoanReconciliationMCP.Services;

public interface IExcelService
{
    Task<List<LoanRecord>> LoadLoansAsync();
    Task RefreshDataAsync();
}

public class ExcelService : IExcelService
{
    private readonly string _filePath;
    private List<LoanRecord>? _cachedLoans;
    private DateTime _lastLoadTime;
    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private readonly ILogger<ExcelService> _logger;

    public ExcelService(IConfiguration configuration, ILogger<ExcelService> logger)
    {
        _filePath = configuration["ExcelFilePath"] ?? "Data/loans.xlsx";
        _logger = logger;
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
    }

    public async Task<List<LoanRecord>> LoadLoansAsync()
    {
        // Return cached data if loaded within last 5 minutes
        if (_cachedLoans != null && (DateTime.UtcNow - _lastLoadTime).TotalMinutes < 5)
        {
            return _cachedLoans;
        }

        await _cacheLock.WaitAsync();
        try
        {
            // Double-check after acquiring lock
            if (_cachedLoans != null && (DateTime.UtcNow - _lastLoadTime).TotalMinutes < 5)
            {
                return _cachedLoans;
            }

            _cachedLoans = await LoadFromFileAsync();
            _lastLoadTime = DateTime.UtcNow;
            _logger.LogInformation("Loaded {Count} loan records from Excel", _cachedLoans.Count);
            return _cachedLoans;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public async Task RefreshDataAsync()
    {
        await _cacheLock.WaitAsync();
        try
        {
            _cachedLoans = await LoadFromFileAsync();
            _lastLoadTime = DateTime.UtcNow;
            _logger.LogInformation("Refreshed {Count} loan records", _cachedLoans.Count);
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    private async Task<List<LoanRecord>> LoadFromFileAsync()
    {
        return await Task.Run(() =>
        {
            var loans = new List<LoanRecord>();

            if (!File.Exists(_filePath))
            {
                throw new FileNotFoundException($"Excel file not found at: {_filePath}");
            }

            using var package = new ExcelPackage(new FileInfo(_filePath));
            var worksheet = package.Workbook.Worksheets[0];
            int rowCount = worksheet.Dimension.Rows;

            // Start from row 2 (assuming row 1 is header)
            for (int row = 2; row <= rowCount; row++)
            {
                try
                {
                    var loan = new LoanRecord
                    {
                        LoanID = worksheet.Cells[row, 1].GetValue<string>() ?? string.Empty,
                        BorrowerName = worksheet.Cells[row, 2].GetValue<string>() ?? string.Empty,
                        Servicer_LoanAmount = worksheet.Cells[row, 3].GetValue<decimal>(),
                        FNMA_LoanAmount = worksheet.Cells[row, 4].GetValue<decimal>(),
                        DifferenceAmount = worksheet.Cells[row, 5].GetValue<decimal>(),
                        ReconciledStatus = worksheet.Cells[row, 6].GetValue<string>() ?? string.Empty
                    };

                    // Recalculate difference to ensure accuracy
                    loan.CalculateDifference();
                    loans.Add(loan);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Error parsing row {Row}: {Error}", row, ex.Message);
                }
            }

            return loans;
        });
    }
}