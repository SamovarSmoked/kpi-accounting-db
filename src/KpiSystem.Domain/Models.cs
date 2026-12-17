namespace KpiSystem.Domain;

public sealed record Product(
    int Id,
    string Sku,
    string Name,
    decimal UnitCost,
    decimal SalePrice);

public sealed record Shift(
    int Id,
    int ShiftOrder,
    string Name,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    bool IsActive);

public sealed record Employee(
    int Id,
    string FullName,
    string BadgeCode,
    int? DefaultShiftId,
    string RoleTitle,
    bool IsActive = true);

public sealed record Operation(
    int Id,
    string Code,
    string Name,
    int SequenceOrder,
    decimal NormPerHour,
    decimal KpiWeight,
    bool IsPacking = false,
    bool IsFinalSale = false,
    int Version = 1,
    bool IsActive = true);

public sealed record Pallet(
    int Id,
    string QrCode,
    int ProductId,
    decimal PlannedQty,
    string Status);

public sealed record OperationStats(
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount,
    DateTimeOffset LastScanAt);

public sealed record ShiftBoardRow(
    int EmployeeId,
    int OperationId,
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount,
    DateTimeOffset LastScanAt);

public sealed record KpiResult(
    decimal ExecutionRate,
    decimal QualityFactor,
    decimal Score);

public sealed record SaleEntry(
    long Id,
    long ScanEventId,
    int PalletId,
    int ProductId,
    int ShiftId,
    decimal SoldQty,
    decimal UnitCost,
    decimal UnitPrice,
    decimal Revenue,
    decimal Profit,
    DateTimeOffset SoldAt);

public sealed record SalesSummary(
    int SoldPallets,
    decimal TotalUnitsSold,
    decimal TotalRevenue,
    decimal TotalProfit);

public sealed record ScanOutcome(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    OperationStats? UpdatedStats,
    KpiResult? Kpi,
    SaleEntry? Sale);
