using Microsoft.ML.Data;

// One row of 54datasets3.csv
public class CashFlowRow
{
    // Kept as string: TextLoader can't parse DateTime
    [LoadColumn(0)]
    public string Date { get; set; } = string.Empty;

    [LoadColumn(1)]
    public float Company { get; set; }

    // Daily net cash flow, the forecast target (SSA needs float)
    [LoadColumn(2)]
    public float NetCF { get; set; }

    // 1 = holiday/weekend, 0 = business day
    [LoadColumn(3)]
    public float Holiday { get; set; }

    [LoadColumn(4)]
    public float DayWeek { get; set; }

    [LoadColumn(5)]
    public float DayMonth { get; set; }
}
